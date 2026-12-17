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
    private JsonObject? _skillPrompt, _cardPrompt;
    private JsonNode? Prompt => _skillPrompt ?? _cardPrompt ?? View["pendingInput"];
    private bool Choosing => _selected != 0 || _towerSkill != null || _skillPrompt != null;
    private bool InstantSpellSelected => _selected > 0 && _cardPrompt == null && Face(_selected).Spell;
    private bool OverBattlefield => ScreenRect.HasPoint(_pointer) &&
        (_pointer.Y is >= 120 and < 600 || Nexus(false).HasPoint(_pointer));
    private bool MyPrompt => (int?)Prompt?["player"] == Seat;
    private bool Deploying => (string?)View["phase"] == "deploy" && Legal["deploy"]!["heroes"]!.AsArray().Count > 0;
    private bool CanPass => _towerSkill == null && _skillPrompt == null && _cardPrompt == null && (bool?)Legal["pass"]?["legal"] == true;
    private bool Active => !Busy && _pending.Count == 0 && !Watching && _session.CanSubmit && View["winner"] == null &&
        !BattleModal && _plannedSpell == null;
    private int _selected;
    private string _action = "";
    private bool Target(int id) => Active && MyPrompt && !SelectingSlot &&
        Prompt!["options"]!.AsArray().Any(v => v?.ToString() == id.ToString());
    private void Respond(JsonNode chosen)
    {
        if (_skillPrompt != null) ChooseSkillTarget(chosen);
        else if (_cardPrompt != null) ConfirmSpell(chosen);
        else Send(new() { ["t"] = "respond", ["chosen"] = chosen.DeepClone() });
    }

    private void ClearBoard()
    {
        _pending.Clear();
        _current = _previous = null;
        _rankedInfo = null;
        _plannedSpell = null;
        _previewOn = false;
        _battlePanel = BattlePanel.None;
        _history.Clear();
        _hoveredCard = 0;
        ResetPlanning();
        _selected = 0;
        _recording = null;
        _practice = null;
        _action = "";
        ResetDeployment();
        _cues.Clear();
        _sounds.Clear();
        _audio.StopEffects();
        _duration = 0;
    }

    private void Receive(JsonObject view, JsonObject legal, int seat, JsonArray events)
    {
        _roomSeat = null;
        if (_page != Page.Match) Go(Page.Match);
        _pending.Enqueue(new(view, legal, seat, events, _clock));
        if (!Busy) Advance(0);
        if (_plannedSpell != null) SubmitPlannedChoice(view, seat);
    }

    private void Advance(float dt)
    {
        if (_handover) return;
        _elapsed += dt;
        PlayDueSounds();
        if (Busy) return;
        if (!_pending.TryDequeue(out var next))
        {
            if (!_paused && _recording != null && !BattleModal && _clock >= _nextFrame) NextStep();
            return;
        }
        _previous = _current;
        _current = next;
        _popover = null;
        _rankedInfo = _mode == "ranked" ? View["ranked"]?.Deserialize<RankedMatchInfo>(JsonSerializerOptions.Web) : null;
        ResetPlanning();
        _handover = _mode == "hotseat" && _previous != null && _previous.Seat != Seat && View["winner"] == null;
        if (_handover || View["winner"] != null)
        {
            _battlePanel = BattlePanel.None;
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
        RecordActions(next.Events);
    }

    private void Send(JsonObject intent, PlannedSpell? planned = null)
    {
        if (!Active) return;
        _plannedSpell = planned;
        intent["seq"] = (int)View["seq"]!;
        _session.Submit(intent);
    }

    private void Play(int id, int slot, PlannedSpell? planned = null)
    {
        if (!Active || (bool?)Option(id)?["legal"] != true) return;
        _selected = 0;
        _cardPrompt = null;
        Send(new() { ["t"] = "play_card", ["card"] = id, ["slot"] = slot }, planned);
    }

    private string CardBlockReason(int id, string? lockReason = null) => (string?)Option(id)?["reason"] switch
    {
        "color_locked" => $"{lockReason}，暂时无法打出此牌",
        "not_enough_crystals" => $"魔力不足，还差 {Face(id).Cost - (int)View["players"]![Seat]!["crystals"]!} 点",
        "no_target" when GameMatch.Definitions[Face(id).Id].Play.Target == null => "战线已满，无法召唤",
        "no_target" => "当前没有符合条件的目标",
        "slot_occupied" => "战线已满",
        _ => Deploying ? "请先完成英雄部署" : "当前无法打出这张牌"
    };

    private void SelectCard(int id, bool enabled, string? lockReason)
    {
        if (!Active || View["pendingInput"] != null) return;
        if (!enabled)
        {
            _audio.Play(Sound.Invalid);
            Notify(CardBlockReason(id, lockReason));
            return;
        }
        PrepareCard(_selected == id ? 0 : id);
        if (InstantSpellSelected) Play(id, 0);
        _hits.Clear();
    }

    private void PrepareCard(int id)
    {
        _notice = "";
        _towerSkill = null;
        _skillPrompt = null;
        _selected = id;
        _cardPrompt = id == 0 ? null : SpellPrompt(id);
    }

    private bool Accepts(int slot)
    {
        if (!Active || _selected <= 0 || Face(_selected).Spell) return false;
        if (Moving) return CanShift(_selected, slot);
        if (Recalling) return TowerIntent("recall", _selected, slot) != null;
        return View["slots"]![Seat]![slot] == null && (bool?)Option(_selected)?["legal"] == true;
    }

    private void Place(int slot)
    {
        if (!Accepts(slot)) return;
        if (Recalling) Send(TowerIntent("recall", _selected, slot)!.DeepClone().AsObject());
        else if (Moving)
            Send(new() { ["t"] = "shift", ["unit"] = _selected, ["slot"] = slot });
        else Play(_selected, slot);
    }

    private void PrimaryAction()
    {
        if (Busy) return;
        if (Watching)
        {
            // Reset a finished replay. A skill preview has exactly one
            // transition, so replay it immediately on the same button press.
            if (LastReplayFrame) NextStep();
            if (PreviewingSkill) { NextStep(); return; }
            _paused = !_paused;
            return;
        }
        if (!Active) return;
        if (CanConfirmDeployment)
        {
            var picks = new JsonArray();
            foreach (int hero in DeploymentOrder.Take(_draft.Count))
                picks.Add(new JsonObject { ["hero"] = hero, ["slot"] = Location(_draft, hero) });
            Send(new() { ["t"] = "deploy", ["picks"] = picks });
        }
        else if (CanPass && !Choosing) Send(new() { ["t"] = "pass" });
    }

    // Full-screen layout of the 1600 x 900 "暮光战术" stage. All hit tests and
    // flight paths use the same two rows, including the half-gaps for deployment.
    private const float AxisY = 345, LaneHeight = 181, LaneStep = (1356f + 19) / 9, LaneWidth = LaneStep - 19;
    private Rect2 Lane(bool mine, int slot) => LaneBox(mine, slot, DeploymentStage);
    private static Rect2 LaneBox(bool mine, int slot, bool deployment)
    {
        float x = Mathf.Round(122 + LaneStep * slot);
        // Separate the two rows during deployment so the floating heroes and
        // the confirm button never cover a destination, including lane five.
        if (deployment) return new(x + 11, mine ? 520 : 131, 112, 148);
        return new(x, mine ? 377 : 131, Mathf.Round(LaneWidth), LaneHeight);
    }
    private static Rect2 Nexus(bool mine) => new(50, mine ? 669 : 30, 260, 58);
    private static Rect2 SkillBox(Rect2 card) => new(card.Position.X, card.End.Y + 5, card.Size.X, 35);

    private void Battle()
    {
        if (_handover)
        {
            Hud("请将设备交给", 800, 310, 25, Muted);
            Hud($"玩家 {Seat + 1}", 800, 403, 64, Cyan);
            CommandButton(new(645, 545, 310, 68), "查看我的手牌", () =>
            {
                _handover = false;
                _previewOrigin = _pointer;
            }, true, size: 24);
            if (_confirm) EndDialog();
            return;
        }

        if (DeploymentStage) PreviewDeployment();
        bool opening = DeploymentStage && (int)View["round"]! == 1;
        Axis();
        Reserve(true);
        if (opening) OpponentLineup();
        else Reserve(false);
        for (int i = 0; i < 9; i++)
        {
            if (!opening) Slot(false, i);
            Slot(true, i);
        }
        // Register the hand and skill buttons before predicting the hovered action.
        Rack();
        UpdateForecast();
        ForecastLayer();
        StatusRow(false);
        StatusRow(true);
        Controls();
        EffectsLayer();
        // Moving units and the outer edge of a spell can overlap the top
        // row. Keep the action description and online timer readable.
        BattleHeader();

        if (_drag && _selected > 0 && _previewSlot < 0 && _landing == null &&
            HoveredChoice() == null && HoveredSpellTarget() == null && !(InstantSpellSelected && OverBattlefield))
        {
            var center = _pointer + new Vector2(0, -44);
            if (DeploymentStage)
            {
                var lifted = Center(center, Lane(true, 0).Size);
                DrawStyleBox(_cardGlow, lifted);
                UnitCard(Face(_selected), lifted, lit: true);
            }
            else
            {
                var ghost = Center(center, new(106, 106));
                DrawCardArt(Face(_selected).Illustration, ghost, Alpha(Colors.White, .86f));
                Plate(ghost, default, Cyan, 2);
            }
        }
        if (_spellWarning != null) SpellWarningDialog(_spellWarning);
        else if (_battlePanel == BattlePanel.Decks) DeckTracker();
        else if (_battlePanel == BattlePanel.History) HistoryDialog();
        else if (_confirm || (!Watching && View["winner"] != null && !Busy)) EndDialog();
    }

    private string PhaseLabel()
    {
        if (PreviewingSkill) return "技能预览";
        if (Busy && _combat) return ResolvingCombat ? "战斗结算" : "回合开始";
        if (Busy && _cues.Any(c => c.Kind == "skill_used")) return "技能结算";
        if (Busy && _cues.Any(c => c.Kind == "card_played")) return "法术结算";
        if (Watching) return LessonEnded ? "战例结束" : "战例回放";
        if (View["winner"] != null) return "战局结束";
        if (DeploymentStage) return Deploying ? "秘密部署" : "等待对手部署";
        if (InstantSpellSelected) return OverBattlefield ? "松开施放" : "拖到战场";
        if (MyPrompt && (string?)Prompt!["kind"] == "choose_one") return SelectingDirection ? "选择方向" : "选择效果";
        if (MyPrompt || Choosing) return "选择目标";
        if (CanPass && QuickReady) return "抢先 · 继续行动";
        if (CanPass && _quick) return "快速施法 · 继续行动";
        return CanPass ? "我方行动" : "等待对手";
    }

    private string Hint()
    {
        if (LessonCaption is { } caption) return caption;
        if (Busy && _combat)
        {
            if (!ResolvingCombat) return "补充手牌与魔力";
            return _cues.Any(c => c.Label == "快攻" && _elapsed < c.End) ? "快攻先出手" : "双方出击";
        }
        if (Watching)
        {
            if (View["winner"] is { } result) return result.ToString() == "draw" ? "平局" : $"玩家 {(int)result + 1} 获胜";
            if (View["pendingInput"] is { } request)
                return (string?)request["kind"] == "discover" ? "等待玩家发现卡牌" : "等待玩家选择目标";
            return _action.Length > 0 ? _action : _recording!.Scenario;
        }
        if (DeploymentStage) return DeploymentHint();
        if (MyPrompt) return PromptHint();
        if (Moving) return "选择己方格，已有友军则互换";
        if (PickingMover) return "选择可调遣的友军";
        if (Recalling) return _selected == 0 ? "选择泉水中的一名英雄" : "选择空格或顶替己方英雄";
        if (_towerSkill == "purify") return "解除友军负面效果或驱散敌军增益";
        if (_towerSkill == "bounce") return "选择要弹开的友军";
        if (!CanPass) return _action.Length > 0 ? _action : "等待对手完成行动";
        if (_selected > 0) return "选择己方空格";
        if ((int?)View["consecutivePasses"] > 0) return "对手已让过";
        int? next = (int?)View["firstPasser"];
        return next == null ? "先让过，获下轮先手" : next == Seat ? "下轮先手    我方" : "下轮先手    对手";
    }

    private void Slot(bool mine, int lane)
    {
        Rect2 box = Lane(mine, lane);
        int id = (int?)View["slots"]![mine ? Seat : 1 - Seat]![lane] ?? 0;
        if (DeploymentStage && mine && (id == 0 || _draft.ContainsKey(lane) || CanStage(StagingHero, lane)))
        {
            DeploymentSlot(lane, box, id);
            return;
        }
        bool hover = box.HasPoint(_pointer) && !BattleModal;
        if (id == 0)
        {
            bool blink = mine && Active && SelectingSlot && _skillPrompt!["options"]!.AsArray().Any(v => (int)v! == lane);
            bool accepts = blink || mine && Accepts(lane);
            EmptySlot(box, accepts, hover);
            // Press, motion and release may arrive before the next draw.
            if (mine) _hits.Add(new(box, () =>
            {
                if (blink) Respond(lane);
                else if (Accepts(lane)) Place(lane);
                else if (Choosing) Back();
            }, Slot: lane));
            return;
        }
        var card = Face(id);
        var tower = TowerTarget(id);
        bool target = Target(id) || tower != null;
        bool destination = mine && Accepts(lane);
        bool movable = mine && Active && !MyPrompt && CanShift(id);
        bool picked = id == _selected || id == (int?)Prompt?["firstTarget"];
        if (!Animating(id))
        {
            box = Motion(id, box);
            UnitCard(card, box, DisplayUnit(id), hover);
            if (target || picked || destination || movable && PickingMover) Highlight(box, !picked && hover);
        }
        _hits.Add(new(box, () =>
        {
            if (tower != null) Send(tower.DeepClone().AsObject());
            else if (target || AimingSpell) Respond(id);
            else if (destination) Place(lane);
            else if (movable && PickingMover) _selected = id;
            else if (Choosing) Back();
            else _detail = card;
        }, card, movable ? id : 0, Slot: mine ? lane : -1, Unit: id));
        if (mine && card.Hero && !Moving && !Recalling && !Animating(id) && !ResolvingCombat &&
            (string?)View["phase"] == "actions") SkillButton(id, box);
    }

    private void StatusFlags(Rect2 b, JsonNode entity)
    {
        var flags = entity["flags"]!;
        int direction = (int?)entity["tags"]?["direction"] ?? 0;
        float k = b.Size.X / LaneWidth;
        int index = 0;
        void Flag(string state, Color color, Color fill)
        {
            float x = b.End.X - (44 + 45 * (index / 4)) * k;
            float y = b.Position.Y + (6 + 24 * (index % 4)) * k;
            var box = new Rect2(x, y, 44 * k, 23 * k);
            Plate(box, fill, color);
            Hud(state, box.GetCenter().X, box.GetCenter().Y, Math.Max(1, Mathf.RoundToInt(14 * k)), color);
            index++;
        }
        if ((bool?)flags["divine_shield"] == true) Flag("圣盾", new("ffdf94"), new("402c13ee"));
        if ((bool?)flags["stunned"] == true) Flag(CardKeywords.Stun, new("aeeaff"), new("142e47"));
        if ((bool?)flags["silenced"] == true) Flag("沉默", Muted, Ink);
        if ((bool?)flags["taunt"] == true) Flag("嘲讽", Steel, Ink);
        if ((bool?)flags["feeble"] == true) Flag(CardKeywords.Feeble, Coral, Ink);
        if ((bool?)flags["quickstrike"] == true) Flag("快攻", Gold, Ink);
        if ((string?)entity["cardId"] == "PF1_HERO_TEMPEST") Flag($"雷{(int?)entity["charges"] ?? 0}", Aqua, Ink);
        if ((string?)entity["cardId"] == "PF1_HERO_SUN" && (int?)entity["passiveUses"] is int casts)
            Flag($"焰{casts}", Coral, Ink);
        if ((int?)entity["passiveCooldown"] > 0 && (string?)entity["cardId"] == "PF1_HERO_FROST")
            Flag("已回魔", Muted, Ink);
        if (direction != 0) Flag(direction == 1 ? "右斜" : "左斜", Aqua, Ink);
    }
}
