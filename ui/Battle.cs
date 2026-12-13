using Godot;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private record PositionFrame(JsonObject View, JsonObject Legal, int Seat, JsonArray Events, float Received);
    private readonly Queue<PositionFrame> _pending = [];
    private PositionFrame? _current, _previous;
    private RankedMatchInfo? _rankedInfo;
    private JsonObject View => _current!.View;
    private JsonObject Legal => _current!.Legal;
    private int Seat => _current!.Seat;
    private JsonNode Entity(int id) => View["entities"]![id.ToString()]!;
    private Card Face(int id) => _library.Get((string)Entity(id)["cardId"]!);
    private int[] Zone(int seat, string name) => View["zones"]![$"p{seat}:{name}"]!.AsArray().Select(v => (int)v!).ToArray();
    private JsonNode? Option(int id) => Legal["playCard"]!.AsArray().FirstOrDefault(m => (int?)m?["card"] == id);
    private int Required => (int)Legal["deploy"]!["required"]!;
    private bool Watching => _mode == "watch";
    private string? LessonCaption => _recording?.Frames[_index].Caption;
    private bool LastReplayFrame => _recording != null && _index == _recording.Frames.Count - 1;
    private bool LessonEnded => LastReplayFrame && LessonCaption != null && !Busy;
    // A skill prompt stays local until the player confirms a legal target or direction.
    private JsonObject? _skillPrompt;
    private JsonNode? Prompt => _skillPrompt ?? View["pendingInput"];
    private bool MyPrompt => (int?)Prompt?["player"] == Seat;
    private bool Deploying => (string?)View["phase"] == "deploy" && Required > 0;
    private bool CanPass => _skillPrompt == null && (bool?)Legal["pass"]?["legal"] == true;
    private bool Active => !Busy && !Watching && _session.CanSubmit && View["winner"] == null && !_confirm && !_handover;
    private int _selected;
    private string _action = "";
    private bool Target(int id) => Active && MyPrompt && Prompt!["options"]!.AsArray().Any(v => v?.ToString() == id.ToString());
    private void Respond(JsonNode chosen)
    {
        if (_skillPrompt != null) CastSkill((int)_skillPrompt["source"]!, chosen);
        else Send(new() { ["t"] = "respond", ["chosen"] = chosen });
    }

    private void ClearBoard()
    {
        _pending.Clear();
        _current = _previous = null;
        _rankedInfo = null;
        ResetPlanning();
        _selected = 0;
        _recording = null;
        _action = "";
        ResetDeployment();
        _cues.Clear();
        _sounds.Clear();
        _audio.StopEffects();
        _duration = 0;
    }

    private void Receive(JsonObject view, JsonObject legal, int seat, JsonArray events)
    {
        if (_page != Page.Match) Go(Page.Match);
        _pending.Enqueue(new(view, legal, seat, events, _clock));
        if (!Busy) Advance(0);
    }

    private void Advance(float dt)
    {
        if (_handover) return;
        _elapsed += dt;
        PlayDueSounds();
        if (Busy) return;
        if (!_pending.TryDequeue(out var next))
        {
            if (!_paused && _recording != null && _detail == null && _clock >= _nextFrame) NextStep();
            return;
        }
        _previous = _current;
        _current = next;
        _rankedInfo = _mode == "ranked" ? View["ranked"]?.Deserialize<RankedMatchInfo>(JsonSerializerOptions.Web) : null;
        ResetPlanning();
        _handover = _mode == "hotseat" && _previous != null && _previous.Seat != Seat && View["winner"] == null;
        if (_handover || View["winner"] != null)
        {
            _detail = null;
            _confirm = false;
        }
        // Keep only this seat's private plan while waiting for the other player.
        bool sameDeployment = !Watching && _previous?.Seat == Seat &&
            (string?)_previous.View["phase"] == "deploy" && (string?)View["phase"] == "deploy" &&
            (int?)_previous.View["round"] == (int?)View["round"];
        ResetDeployment(keepDraft: sameDeployment);
        _selected = 0;
        _pressed = null;
        _drag = false;
        _hits.Clear();
        if (View["winner"] != null || _session.CanSubmit || Watching) _notice = "";
        Schedule(next.Events);
    }

    private void Send(JsonObject intent)
    {
        if (!Active) return;
        intent["seq"] = (int)View["seq"]!;
        _session.Submit(intent);
    }

    private void Play(int id, int slot)
    {
        if ((bool?)Option(id)?["legal"] != true) return;
        _selected = 0;
        Send(new() { ["t"] = "play_card", ["card"] = id, ["slot"] = slot });
    }

    private void SelectCard(int id, bool enabled)
    {
        if (!Active || _skillPrompt != null) return;
        _selectMover = false;
        if (!enabled)
        {
            _audio.Play(Sound.Invalid);
            string? reason = (string?)Option(id)?["reason"];
            Notify(reason switch
            {
                "color_locked" => "需要同色承光者在场",
                "not_enough_crystals" => "本轮光晶不足",
                "no_target" => Face(id).Id == "PF1_G17" ? "战线已满，无法召唤" : "当前没有合法目标",
                "slot_occupied" => "战线已满",
                _ => Deploying ? "请先完成英雄部署" : "当前无法打出这张牌"
            });
            return;
        }
        if (Face(id).Spell) Play(id, 0);
        else _selected = _selected == id ? 0 : id;
    }

    private bool Accepts(int slot)
    {
        if (!Active || View["slots"]![Seat]![slot] != null) return false;
        if (_selected <= 0 || Face(_selected).Spell) return false;
        return Moving ? CanShift(_selected, slot) : (bool?)Option(_selected)?["legal"] == true;
    }

    private void Place(int slot)
    {
        if (!Accepts(slot))
        {
            if (Moving)
            {
                _audio.Play(Sound.Invalid);
                Notify("只能调遣至相邻空位");
            }
            return;
        }
        if (_selected == 0) return;
        if (Moving)
            Send(new() { ["t"] = "shift", ["unit"] = _selected, ["slot"] = slot });
        else Play(_selected, slot);
    }

    private void PrimaryAction()
    {
        if (Busy) return;
        if (Watching)
        {
            if (LastReplayFrame) NextStep();
            _paused = !_paused;
            return;
        }
        if (!Active) return;
        if (Deploying && _draft.Count == Required && !_drag && _selected == 0)
        {
            var picks = new JsonArray();
            foreach (int hero in DeploymentOrder)
                picks.Add(new JsonObject { ["hero"] = hero, ["slot"] = Location(_draft, hero) });
            Send(new() { ["t"] = "deploy", ["picks"] = picks });
        }
        else if (CanPass) Send(new() { ["t"] = "pass" });
    }

    private static Rect2 Lane(bool mine, int slot) => Center(new(200 + 150 * slot, mine ? 429 : 205), new(126, 177));
    private static Rect2 Nexus(bool mine) => new(120, mine ? 541 : 22, 220, 65);

    private void Battle()
    {
        if (_handover)
        {
            Text("请将设备交给", 800, 310, 25, Mist);
            Text($"玩家 {Seat + 1}", 800, 403, 64, Ivory);
            Rule(800, 483, 422);
            Button(new(645, 545, 310, 68), "查看我的手牌", () => _handover = false, true);
            if (_confirm) EndDialog();
            return;
        }

        DrawRect(new(0, 619, 1600, 281), Alpha(Shadow, .74f));
        DrawLine(new(0, 619), new(1600, 619), Alpha(Gold, .65f));
        DrawLine(new(110, 317), new(1490, 317), Alpha(Gold, .65f));
        // Build both hand and board hit boxes before previewing a spell or skill.
        if (DeploymentStage) PreviewDeployment();
        Rack();
        bool opening = DeploymentStage && (int)View["round"]! == 1;
        Reserve(true);
        if (opening) OpponentLineup();
        else Reserve(false);
        for (int i = 0; i < 9; i++)
        {
            int x = 200 + 150 * i;
            Diamond(new(x, 317), 14, Ink, Gold);
            Text((i + 1).ToString(), x, 316, 15, Ivory);
            if (!opening) Slot(false, i);
            Slot(true, i);
        }
        UpdateForecast();
        ForecastLayer();
        StatusRow(false);
        StatusRow(true);
        var round = ResolvingCombat ? _previous?.View["round"] : View["round"];
        Text(LessonEnded ? "战例结束" : $"第 {round} 回合", 800, 38, 28, Ivory);
        Text(PhaseLabel(), 800, 76, 20, Aqua);
        Button(new(1410, 31, 131, 48), Watching ? "退出回放" : "菜单", Back, size: 18);
        Controls();
        EffectsLayer();

        if (_drag && _selected > 0 && _previewSlot < 0 && _landing == null)
            PaintCard(Face(_selected), Center(_pointer, new(131, 191)), Deploying ? null : Entity(_selected), true);
        if (_confirm || (!Watching && View["winner"] != null && !Busy)) EndDialog();
    }

    private string PhaseLabel()
    {
        if (Busy && _combat) return ResolvingCombat ? "战 斗 结 算" : "回 合 开 始";
        if (Busy && _cues.Any(c => c.Kind == "skill_used")) return "技能结算";
        if (Watching) return $"战例回放   ·   {_index + 1} / {_recording!.Frames.Count}";
        if (View["winner"] != null) return "战局结束";
        if (_skillPrompt != null) return "施放技能";
        if (MyPrompt) return "选择效果";
        if (DeploymentStage) return Deploying ? "秘密部署" : "等待对手部署";
        if (CanPass && _quick) return "迅捷   ·   继续行动";
        return CanPass ? "我方行动" : "等待对手";
    }

    private void StatusRow(bool mine)
    {
        int side = mine ? Seat : 1 - Seat;
        var p = View["players"]![side]!;
        int id = (int)p["baseId"]!;
        var nexus = Nexus(mine);
        int hp = DisplayHealth(id);
        int mana = (int)p["crystals"]!;
        int cap = (int)p["crystalCap"]!;
        float y = nexus.GetCenter().Y;
        bool selectable = Target(id);
        Color hue = mine ? Aqua : Coral;
        // Shade the labels locally so the landscape stays visible between lanes.
        Glow(new(444, y), 560, 188, Alpha(Shadow, .92f));
        if (mine)
        {
            Glow(new(900, y), 1480, 200, Alpha(Shadow, .78f));
            Glow(new(1416, y), 396, 148, Alpha(Shadow, .95f));
        }
        if (selectable) Glow(nexus.GetCenter(), 381, 149, Alpha(Gold, .6f));
        Panel(nexus, Alpha(Ink, .91f), selectable ? Ivory : hue, 14, selectable ? 3 : 1.5f);
        if (_rankedInfo != null)
        {
            var player = mine ? _rankedInfo.Me : _rankedInfo.Opponent;
            Text(player.Name, 202, y - 12, 18, Ivory, false, 142);
            Text($"{(mine ? "我方" : "对手")}  ·  {player.Rating}", 202, y + 12, 15, hue, false);
        }
        else
        {
            Diamond(new(148, y), 11, hue.Darkened(.45f), Ivory, 1.65f);
            string label = _mode == "hotseat" || Watching ? $"玩家 {side + 1}" : mine ? "我方基地" : "敌方基地";
            Text(label, 214, y - 2, 21, Ivory);
        }
        Text(hp.ToString(), 300, y - 2, 33, hp < 10 ? Coral : hue);
        if (_forecast != null) LossBadge(y, hp, _forecast.BaseDamage[side]);
        if (selectable)
        {
            if (nexus.HasPoint(_pointer)) Aim(new(300, y), 28);
            _hits.Add(new(nexus, () => Respond(id)));
        }
        int count = (int?)View["zoneCounts"]![$"p{side}:deck"] ?? 0;
        CrystalRow(side, mana, cap, y);
        if (!mine)
        {
            Text($"手牌  {Zone(side, "hand").Length}       牌库  {count}", 1160, y, 20, Mist, false);
            if (p["shifted"] != null && (string?)View["phase"] == "actions")
            {
                bool used = (bool)p["shifted"]!;
                Text(used ? "已调遣" : "未调遣", 977, y, 18, used ? Mist : Gold, false);
            }
            if (View["actionSecondsLeft"] is { } seconds && View["winner"] == null)
                Text(_session.CanSubmit ? $"{Math.Max(0, (int)seconds - (int)(_clock - _current!.Received))} 秒" : "暂停",
                    1330, y, 18, Gold);
        }
        else
        {
            if (LessonCaption == null && !_confirm && _selected == 0 && _detail == null && !Busy && !MyPrompt && !_selectMover &&
                At(_pointer) is { Card: not null } hit && (hit.Skill || _hoverTime > .22f)) Tooltip(hit, y);
            else Text(Hint(), 900, y - 1, 22, Ivory, true, 674);
            Text($"牌库  {count}", 1416, y - 1, 20, Mist, false);
        }
    }

    private string Hint()
    {
        if (LessonCaption is { } caption) return caption;
        if (Busy && _combat) return ResolvingCombat ? "双方同时出击" : "补充手牌与光晶";
        if (Busy && !MyPrompt && _action.Length > 0) return _action;
        if (Watching)
        {
            if (View["winner"] is { } result) return result.ToString() == "draw" ? "平局" : $"玩家 {(int)result + 1} 获胜";
            if (View["pendingInput"] is { } request)
                return (string?)request["kind"] == "discover" ? "等待玩家发现卡牌" : "等待玩家选择目标";
            return _action.Length > 0 ? _action : _recording!.Scenario;
        }
        if (DeploymentStage) return DeploymentHint();
        if (MyPrompt) return PromptHint();
        if (!CanPass) return _action.Length > 0 ? _action : "等待对手完成行动";
        if (Moving) return "调遣至相邻空位   ·   消耗 1 光晶   ·   右键取消";
        if (_selectMover) return "选择一名高亮友军   ·   每轮可调遣一次";
        if (_selected > 0) return Face(_selected).Name + "   ·   " + Face(_selected).Text;
        if (CanPass && _forecast is { } outlook && _pointer.Y is >= 710 and <= 787 && _pointer.X is >= 1320 and <= 1568)
            return $"若现在战斗    ·    敌方基地受伤 {outlook.BaseDamage[1 - Seat]}    ·    我方基地受伤 {outlook.BaseDamage[Seat]}";
        if ((int?)View["consecutivePasses"] > 0) return "对手已让过，再次让过将进入战斗";
        return "点击英雄技能或手牌，拖动友军调遣";
    }

    private void Slot(bool mine, int lane)
    {
        Rect2 box = Lane(mine, lane);
        int id = (int?)View["slots"]![mine ? Seat : 1 - Seat]![lane] ?? 0;
        if (DeploymentStage && mine && id == 0)
        {
            DeploymentSlot(lane, box);
            return;
        }
        bool accepts = mine && id == 0 && Accepts(lane);
        bool target = id != 0 && Target(id);
        bool movable = mine && Active && id != 0 && CanShift(id);
        bool picked = id != 0 && (id == _selected || id == (int?)Prompt?["firstTarget"] || id == (int?)_skillPrompt?["source"]);
        bool hover = box.HasPoint(_pointer);
        float pulse = .5f + .5f * Mathf.Sin(4.2f * _clock + lane * .36f);
        Color edge = target || picked ? Gold : accepts || movable && _selectMover ?
            Alpha(Aqua, hover ? 1 : .55f + .3f * pulse) : Alpha(Gold, .36f);
        Panel(box.Grow(3), Alpha(Ink, accepts && hover ? .3f : .54f), edge, 14, target ? 3 : 1.4f);
        Panel(box.Grow(-3), default, Alpha(edge, .4f), 11);
        if (id == 0)
        {
            if (accepts)
            {
                Glow(box.GetCenter(), 132, 190, Alpha(Aqua, hover ? .42f : .1f + pulse * .07f));
                if (Moving) ShiftMarker(box, lane);
            }
            // Press, motion and release may arrive before the next draw.
            if (mine) _hits.Add(new(box, () => Place(lane), Slot: lane));
            Diamond(box.GetCenter(), 7, Ink, edge, 1.56f);
            return;
        }
        var card = Face(id);
        if (!Animating(id))
        {
            box = Motion(id, box);
            var visible = DisplayUnit(id);
            PaintCard(card, box, visible, target || picked || movable && _selectMover);
            if (target && hover) Aim(box.GetCenter() + Vector2.Up * 27, 46);
            StatusFlags(box, visible);
            if (card.Hero)
                Spark(new(box.GetCenter().X, box.Position.Y + 3), 7 * pulse, Alpha(Ivory, pulse));
        }
        if (movable) _hits.Add(new(box, () =>
        {
            _selected = _selected == id ? 0 : id;
            _selectMover = false;
        }, card, id, Unit: id));
        else _hits.Add(new(box, target ? () => Respond(id) : _skillPrompt == null ? () => _detail = card : null, card, Unit: id));
        if (mine && card.Hero && Active && !MyPrompt && !_selectMover && _selected == 0 &&
            (string?)View["phase"] == "actions") SkillButton(id, box);
    }

    private void StatusFlags(Rect2 b, JsonNode entity)
    {
        var flags = entity["flags"]!;
        int direction = (int?)entity["tags"]?["direction"] ?? 0;
        float y = b.Position.Y + 6;
        void Flag(string state, Color color)
        {
            Panel(new(b.End.X - 51, y, 51, 25), Ink, color, 5);
            Text(state, b.End.X - 26, y + 12, 16, color);
            y += 27;
        }
        if ((bool?)flags["stunned"] == true) Flag("眩晕", Aqua);
        if ((bool?)flags["divine_shield"] == true) Flag("圣盾", Gold);
        if ((bool?)flags["silenced"] == true) Flag("沉默", Mist);
        if ((bool?)flags["taunt"] == true) Flag("嘲讽", Steel);
        if ((bool?)flags["feeble"] == true) Flag("羸弱", Coral);
        if (direction != 0) Flag(direction == 1 ? "右斜" : "左斜", Aqua);
    }
}
