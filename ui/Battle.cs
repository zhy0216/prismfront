using Godot;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private record PositionFrame(JsonObject View, JsonObject Legal, int Seat, JsonArray Events, long Received)
    {
        public BattleClock? Clock { get; } = View["battleClock"]?.Deserialize<BattleClock>(JsonSerializerOptions.Web);
        public int LaneCount { get; } = View["slots"]![0]!.AsArray().Count;
        public bool OnlyPass { get; } = (bool?)Legal["pass"]?["legal"] == true &&
            Legal["actions"] is JsonArray { Count: > 0 } actions &&
            !actions.Any(a => (bool?)a!["legal"] == true && (string?)a["t"] != "pass");
    }
    private long? _clockPausedAt;
    private readonly Queue<PositionFrame> _pending = [];
    private PositionFrame? _current, _previous;
    private RankedMatchInfo? _rankedInfo;
    private CustomMatchInfo? _customInfo;

    private string? PlayerLabel(bool mine)
    {
        if (_mode == "pve" && !mine) return $"AI   ·   {DifficultyName(_botDifficulty)}";
        if (_customInfo != null) return mine ? _customInfo.Me : _customInfo.Opponent;
        if (_rankedInfo == null) return null;
        var player = mine ? _rankedInfo.Me : _rankedInfo.Opponent;
        return $"{player.Name}   ·   {player.Rating}";
    }

    private JsonObject View => _current!.View;
    private JsonObject Legal => _current!.Legal;
    private int Seat => _current!.Seat;
    private JsonNode Entity(int id) => View["entities"]![id.ToString()]!;
    private Card Face(int id) => _library.ForUnit(Entity(id));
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
    private bool Choosing => _selected != 0 && !PickingPosition || _towerSkill != null || _skillPrompt != null;
    private bool InstantSpellSelected => _selected > 0 && _cardPrompt == null && Face(_selected).Spell;
    private bool OverBattlefield => ScreenRect.HasPoint(_pointer) &&
        (_pointer.Y is >= 120 and < 600 || Nexus(false).HasPoint(_pointer));
    private bool MyPrompt => (int?)Prompt?["player"] == Seat;
    private bool Deploying => (string?)View["phase"] == "deploy" && Legal["deploy"]!["heroes"]!.AsArray().Count > 0;
    private bool CanPass => _towerSkill == null && _skillPrompt == null && _cardPrompt == null && (bool?)Legal["pass"]?["legal"] == true;
    private bool Active => !Busy && _pending.Count == 0 && !Watching && _session.CanSubmit && View["winner"] == null &&
        !BattleModal && _plannedSpell == null;
    private bool AutoPassing => _autoPass && _mode == "pve" && _current is { OnlyPass: true } && Active &&
        !Choosing && Prompt == null && (string?)View["phase"] == "actions" && (int?)View["priority"] == Seat &&
        (int?)View["consecutivePasses"] == 0;
    private int _selected;
    private string _action = "";
    private bool Target(int id) => Active && MyPrompt && (string?)Prompt!["kind"] == "select_target" &&
        Prompt["options"]!.AsArray().Any(v => (int?)v == id);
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
        _clockPausedAt = null;
        _rankedInfo = null;
        _customInfo = null;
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
        if (StoryBattle)
        {
            if (_session.Story!.ActionCount > _storyHistory.Count) _storyHistory.Push(_history.Count);
            if ((int?)view["winner"] == 0) CompleteLevel();
        }
        long now = System.Environment.TickCount64;
        _clockPausedAt = _session.CanSubmit ? null : now;
        _pending.Enqueue(new(view, legal, seat, events, now));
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
        _customInfo = _mode == "ranked" ? View["room"]?.Deserialize<CustomMatchInfo>(JsonSerializerOptions.Web) : null;
        ResetPlanning();
        // Picking is public. Both setup and the opening hand need a private handover,
        // even when the final picker is also the first player to prepare.
        bool dealt = _previous?.View["draft"] != null && View["draft"] == null;
        bool preparing = View["draft"]?["setup"] != null;
        bool enteringSetup = preparing && _previous?.View["draft"]?["setup"] == null;
        _handover = _mode == "hotseat" && _previous != null && (enteringSetup || dealt || _previous.Seat != Seat)
            && (View["draft"] == null || preparing) && View["winner"] == null;
        if (enteringSetup || dealt) _detail = null;
        if (preparing) LoadDraftSetup();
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
        int caster = (int?)_previous?.View["pendingInput"]?["source"] ?? 0;
        var timeline = BattleTimeline.Plan(next.Events, caster, id => _library.Get(id).Spell);
        Schedule(next.Events, timeline, caster);
        RecordActions(next.Events, timeline.Replacement);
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
        "color_locked" => $"{lockReason}，{DebutHint(Face(id)) ?? "暂时无法打出此牌"}",
        "not_enough_crystals" => $"魔力不足，还差 {Face(id).Cost - (int)View["players"]![Seat]!["crystals"]!} 点",
        "no_target" when GameMatch.Definitions[Face(id).Id].Play.Target == null => "战线已满，无法召唤",
        "no_target" => "当前没有符合条件的目标",
        "slot_occupied" => "该格已有单位",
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
        if (!(Active || PickingPosition && !BattleModal) || _selected <= 0 || Face(_selected).Spell) return false;
        if (Moving) return CanShift(_selected, slot);
        if (Recalling) return TowerIntent("recall", _selected, slot) != null;
        var option = Option(_selected);
        return (bool?)option?["legal"] == true && option["slots"]!.AsArray().Any(i => (int)i! == slot);
    }

    private bool Devouring => GameMatch.Definitions[Face(_selected).Id].Play.Devours &&
        (bool?)Entity(_selected)["flags"]?["silenced"] != true;

    private bool CanFerry => Zone(Seat, "board").Any(id =>
        (string?)Entity(id)["cardId"] == "PF1_HERO_FERRY" && Entity(id)["heroCopy"] == null &&
        (bool?)Entity(id)["flags"]?["silenced"] != true && (int?)Entity(id)["passiveUses"] is not > 0);

    private string PlacementHint()
    {
        var row = View["slots"]![Seat]!;
        var slots = Option(_selected)!["slots"]!.AsArray();
        if (slots.All(i => row[(int)i!] == null)) return "选择己方空格";
        bool vacancy = slots.Any(i => row[(int)i!] == null);
        if (Devouring) return vacancy ? "选空格或直接吞噬己方单位" : "选择要吞噬的己方单位";
        if (_previewSlot >= 0 && row[_previewSlot] is { } target && Face((int)target).Hero)
            return "顶替英雄 · 原英雄回泉，下轮可部署";
        if (CanFerry && slots.Any(i => row[(int)i!] is { } old && GameMatch.Definitions[Face((int)old).Id].Cost != null))
            return "换防就绪 · 顶替普通小兵使其回手";
        return vacancy ? "选空格、弹开英雄或破坏小兵" : "顶替友军 · 英雄回泉，小兵阵亡";
    }

    private void Place(int slot)
    {
        if (!Accepts(slot)) return;
        if (PickingPosition) _lessonSlot = slot;
        else if (Recalling) Send(TowerIntent("recall", _selected, slot)!.DeepClone().AsObject());
        else if (Moving)
            Send(new() { ["t"] = "shift", ["unit"] = _selected, ["slot"] = slot });
        else Play(_selected, slot);
    }

    private void PrimaryAction()
    {
        if (Busy) return;
        if (PositionLesson) { CheckPosition(); return; }
        if (Watching)
        {
            // Restart with the cast and keep playing any delayed effects.
            if (LastReplayFrame) NextStep();
            if (PreviewingSkill) { _paused = false; NextStep(); return; }
            _paused = !_paused;
            return;
        }
        if (!Active) return;
        if (Legal["draftSetup"] != null) ConfirmDraftSetup();
        else if (CanConfirmDeployment)
        {
            var picks = new JsonArray();
            foreach (int hero in DeploymentOrder.Take(_draft.Count))
                picks.Add(new JsonObject { ["hero"] = hero, ["slot"] = Location(_draft, hero) });
            Send(new() { ["t"] = "deploy", ["picks"] = picks });
        }
        else if (CanPass && !Choosing) Send(new() { ["t"] = "pass" });
    }

    // Keep the original card proportions and row centers for targeting and animation.
    // Short rows spread out a little. Long rows leave room for both highlights.
    private const float AxisY = 345, LaneWidth = 134, LaneHeight = 181, LaneSpan = 1356, MinLaneGap = 12;
    private int LaneCount => _current?.LaneCount ?? MatchSettings.Standard.Slots;
    private float LaneStep => Math.Min(182, (LaneSpan + MinLaneGap) / LaneCount);
    private float LaneX(float slot) => ScreenRect.GetCenter().X + (slot - (LaneCount - 1) * .5f) * LaneStep;
    private Rect2 Lane(bool mine, int slot)
    {
        float width = Math.Min(LaneWidth, LaneStep - MinLaneGap);
        float height = Mathf.Round(LaneHeight * width / LaneWidth);
        float left = Mathf.Round(LaneX(slot) - width / 2);
        return new(left, (mine ? 377 : 131) + (LaneHeight - height) / 2, Mathf.Round(width), height);
    }
    private static Rect2 Nexus(bool mine) => Center(new(ScreenRect.GetCenter().X, mine ? 862 : 59), new(252, 56));

    private void Battle()
    {
        _hoveredStatus = null;
        if (_handover)
        {
            Hud("请将设备交给", 800, 310, 25, Muted);
            Hud($"玩家 {Seat + 1}", 800, 403, 64, Cyan);
            CommandButton(new(645, 545, 310, 68), View["draft"] != null ? "开始备战" : "查看我的手牌", () =>
            {
                _handover = false;
                _previewOrigin = _pointer;
            }, true, size: 24);
            if (_confirm) EndDialog();
            return;
        }

        if (View["draft"] != null)
        {
            DrawHeroDraft();
            if (_confirm || !Watching && View["winner"] != null) EndDialog();
            return;
        }

        bool deployment = DeploymentStage;
        if (deployment) PreviewDeployment();
        else Axis();
        BattleLine(false);
        if (!deployment) BattleLine(true);
        // Aimed spells already have a source. Predict before painting their
        // support badge. Idle hover previews need the hand hit boxes first.
        if (_cardPrompt != null) UpdateForecast();
        Rack();
        if (_cardPrompt == null) UpdateForecast();
        ForecastLayer();
        StarMarkers();
        StatusRow(false);
        StatusRow(true);
        if (deployment)
        {
            // Keep the targets, floating heroes and commands above the dimmed board.
            DrawRect(ScreenRect, Alpha(Colors.Black, .28f));
            Axis();
            BattleLine(true);
        }
        Controls();
        EffectsLayer();
        // Keep both totals legible through the flashes at the end of a direct hit.
        BaseHealth(false);
        BaseHealth(true);
        BattleHeader();

        if (_drag && _selected > 0 && _previewSlot < 0 && _landing == null &&
            HoveredChoice() == null && HoveredSpellTarget() == null && !(InstantSpellSelected && OverBattlefield))
        {
            var center = _pointer + new Vector2(0, -44);
            if (DeploymentStage)
            {
                var lifted = Center(center, Lane(true, 0).Size);
                DrawStyleBox(_cardGlow, lifted);
                UnitCard(DeploymentFace(_selected), lifted, Entity(_selected), lit: true);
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
        else if (_battlePanel == BattlePanel.StoryHint) DrawStoryHint();
        else if (_confirm || (!Watching && View["winner"] != null && !Busy))
        {
            if (StoryBattle) StoryResult();
            else EndDialog();
        }
    }

    private void BattleLine(bool mine)
    {
        Reserve(mine);
        for (int i = 0; i < LaneCount; i++) Slot(mine, i);
    }

    private string PhaseLabel()
    {
        if (PreviewingSkill) return "技能预览";
        if (RevealingDeployment) return "揭示部署";
        if (ResolvingPreRound) return "回合前";
        if (ResolvingAfterCombat) return "战斗后";
        if (Busy && _combat) return ResolvingCombat ? "战斗结算" : "回合开始";
        if (Busy && _cues.Any(c => c.Kind == "skill_used")) return "技能结算";
        if (Busy && _cues.Any(c => c.Kind == "card_played")) return "法术结算";
        if (PositionLesson) return PickingPosition ? "站位练习" : LastReplayFrame ? "练习结果" : "准备战斗";
        if (Watching) return LessonEnded ? "战例结束" : "战例回放";
        if (View["winner"] != null) return "战局结束";
        if (DeploymentStage) return Deploying ? "秘密部署" : "等待对手部署";
        if (InstantSpellSelected) return OverBattlefield ? "松开施放" : "拖到战场";
        if (MyPrompt && (string?)Prompt!["kind"] == "choose_one") return SelectingDirection ? "选择方向" : "选择效果";
        if (MyPrompt && SelectingSlot) return "选择空格";
        if (MyPrompt && (string?)Prompt!["kind"] == "select_amount") return "选择点数";
        if (MyPrompt || Choosing) return "选择目标";
        if (StoryBattle && CanPass) return Level.Title;
        if (CanPass && QuickReady) return "抢先 · 继续行动";
        if (CanPass && _quick) return "快速施法 · 继续行动";
        return CanPass ? "我方行动" : "等待对手";
    }

    private string Hint()
    {
        if (LessonCaption is { } caption) return caption;
        if (RevealingDeployment) return "英雄入场后结算回合前效果";
        if (ResolvingPreRound) return "结算后由先手方行动";
        if (ResolvingAfterCombat) return "结算存活单位的战斗后效果";
        if (Busy && _combat)
        {
            if (!ResolvingCombat) return "补充手牌与魔力";
            return _cues.Any(c => c.Label == "快攻" && _elapsed < c.End) ? "快攻先出手" : "双方出击";
        }
        if (Watching)
        {
            if (View["winner"] is { } result)
            {
                if (result.ToString() == "draw") return "平局";
                string outcome = $"玩家 {(int)result + 1} 获胜";
                return (string?)View["endReason"] == "clock_timeout" ? $"玩家 {2 - (int)result} 时间耗尽 · {outcome}" : outcome;
            }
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
        if (_selected > 0) return PlacementHint();
        return (int?)View["consecutivePasses"] > 0
            ? "你也让过，下轮对手先动"
            : "若对手也让过，下轮你先动";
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
            bool pickSlot = mine && Active && MyPrompt && SelectingSlot && Prompt!["options"]!.AsArray().Any(v => (int)v! == lane);
            bool accepts = pickSlot || mine && Accepts(lane);
            EmptySlot(box, accepts, hover);
            // Press, motion and release may arrive before the next draw.
            if (mine) _hits.Add(new(box, () =>
            {
                if (pickSlot) Respond(lane);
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
        bool animating = Animating(id);
        if (!animating) box = Motion(id, box);
        var hit = new Hit(box, () =>
        {
            if (tower != null) Send(tower.DeepClone().AsObject());
            else if (target || AimingSpell) Respond(id);
            else if (destination) Place(lane);
            else if (movable && PickingMover) _selected = id;
            else if (Choosing) Back();
            else _detail = card;
        }, card, movable ? id : 0, Slot: mine ? lane : -1, Unit: id);
        _hits.Add(hit);
        if (animating) return;
        UnitCard(card, box, DisplayUnit(id), hover, board: hit);
        if (target || picked || destination || movable && PickingMover) Highlight(box, !picked && hover);
    }
}
