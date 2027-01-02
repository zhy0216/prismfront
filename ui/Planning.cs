using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private bool Moving => _selected > 0 && Entity(_selected)?["slot"] != null;
    private Forecast? _forecast;
    private readonly Dictionary<int, List<(string Text, Color Hue, StatusMark? Mark)>> _previewLabels = [];
    private readonly Dictionary<int, List<string>> _healthReasons = [];
    private readonly Dictionary<int, (int Id, string? Destination)> _summonReplacements = [];
    private int _previewSlot = -1;
    private (int Mover, int Slot, string? Choice, int Skill, int? First, JsonObject? Tower)? _prediction;
    private bool _previewOn, _hoverPreview, _completePrediction;
    private bool CanPreview => (string?)View["phase"] == "actions" && (!Watching || PickingPosition || Legal["useSkill"] != null && !LastReplayFrame);
    private bool ShowPrediction => _forecast != null && (_previewOn || _hoverPreview);

    private void TogglePreview()
    {
        if (CanPreview) _previewOn = !_previewOn;
    }

    private IEnumerable<(Rect2 Box, string Key, string Label)> BranchChoices()
    {
        if (SelectingDirection)
        {
            yield return (new(1302, 682, 248, 52), "left", "向左传导");
            yield return (new(1302, 746, 248, 52), "right", "向右传导");
            yield break;
        }
        var prompt = Prompt!;
        var source = Face((int)prompt["source"]!);
        var script = GameMatch.Cards.GetProperty(source.Id).GetProperty("script");
        var branches = (_skillPrompt == null ? script : script.GetProperty("active")).GetProperty("chooseOne");
        int index = 0;
        foreach (var option in prompt["options"]!.AsArray())
        {
            string key = (string)option!;
            var branch = branches.EnumerateArray().Single(b => b.GetProperty("id").ValueEquals(key));
            var box = new Rect2(1302, 682 + 64 * index, 248, 52);
            index++;
            yield return (box, key, branch.GetProperty("text").GetProperty("zh").GetString()!);
        }
    }

    private IEnumerable<(Rect2 Box, int Amount)> AmountChoices()
    {
        var amounts = Prompt!["options"]!.AsArray();
        float width = 258f / amounts.Count;
        for (int i = 0; i < amounts.Count; i++)
            yield return (new(1302 + i * width, 735, width - 10, 70), (int)amounts[i]!);
    }

    private void ResetPlanning()
    {
        _spellWarning = null;
        _cardPrompt = _skillPrompt = null;
        _towerSkill = null;
        _forecast = null;
        _previewSlot = -1;
        _prediction = null;
    }

    private bool CanShift(int unit, int? slot = null) =>
        _skillPrompt == null && _towerSkill is null or "shift" && Legal["shift"] is JsonArray moves && moves.Any(m => (int)m!["unit"]! == unit &&
            (slot == null || (int)m["slot"]! == slot));

    private string PromptHint()
    {
        var prompt = Prompt!;
        var source = Face((int)prompt["source"]!);
        bool second = prompt["firstTarget"] != null;
        if (source.Id == "PF1_HERO_CHARIOT") return "沿连续空格长驱，选择终点";
        if (source.Id == "PF1_HERO_ORACLE") return "选择敌军，标记它所在的格子";
        if (SelectingSlot) return source.Spell ? "选择召唤的己方空格" :
            source.CopiesSelf ? "为分身选择己方空格" : "选择折跃的己方空格";
        if (SelectingDirection) return "选择雷暴传导方向";
        if (source.Id == "PF1_HERO_GREEN") return second ? "选择要收编的敌方小兵" : "选择要牺牲的友方小兵";
        if (source.Id == "PF1_B15") return "选择要移除的己方镜海使者或分身";
        if (source.Id == "PF1_B06") return "选择移至最左空格的友军";
        if (source.Id == "PF1_R39") return "选择已受伤的敌军";
        if ((string?)prompt["kind"] == "select_amount") return "选择要接过的伤势";
        if ((bool?)prompt["optional"] == true) return "选择受伤的友方英雄或跳过";
        if (source.Id == "PF1_HERO_STAG") return "选择一株灵芽变为树卫";
        if (source.Id == "PF1_HERO_LIONESS") return "选择正面无守军的敌方英雄";
        if (source.Id == "PF1_R69") return "选择正面有敌方英雄的友方英雄";
        if (source.Id is "PF1_B01" or "PF1_B27" or "PF1_R49") return second ? "选择另一名友军换位" : "选择第一名友军";
        if (source.Id == "PF1_R82") return second ? "选择另一位友方英雄换位" : "选择第一位友方英雄";
        if (source.Id == "PF1_G79") return second ? "选择另一名友方小兵换位" : "选择第一名友方小兵";
        if (source.Id == "PF1_B73") return second ? "选择另一名敌军换位" : "选择第一名敌军";
        if (source.Id == "PF1_G11") return second ? "选择与之战斗的敌军" : "选择发起战斗的小兵";
        if (source.Id == "PF1_R50") return second ? "选择承受盾击的敌军" : "选择获得护甲的友方英雄";
        if (source.Id == "PF1_R44") return "选择要吞噬的另一名友军";
        if (source.Id == "PF1_R47") return "选择要牺牲的友军";
        if (source.Id == "PF1_R54") return second ? "选择与之战斗的敌军" : "选择发起战斗的英雄";
        if ((string?)prompt["kind"] == "choose_one") return "选择效果";
        var targets = prompt["options"]!.AsArray().Select(o => Entity((int)o!)).ToArray();
        bool allies = targets.Any(e => (int)e["owner"]! == Seat);
        bool enemies = targets.Any(e => (int)e["owner"]! != Seat);
        if (targets.Any(e => e["slot"] == null)) return "选择单位或基地";
        if (allies && enemies) return "选择一名单位";
        if (source.Id == "PF1_HERO_SPRING") return "选择受伤友军";
        if (source.Id == "PF1_HERO_RED") return "选择正面有敌军的另一名友军";
        var definition = GameMatch.Definitions[source.Id];
        var play = source.Hero ? definition.Active!.Play : definition.Play;
        if (play.Target is Selector.Filter { Kind: { } kind })
            return $"选择一名{(allies ? "友方" : "敌方")}{(kind == "hero" ? "英雄" : "小兵")}";
        return allies ? "选择一名友军" : "选择一名敌军";
    }

    private JsonNode? HoveredChoice()
    {
        if (!MyPrompt) return null;
        if ((string?)Prompt!["kind"] == "select_amount")
        {
            foreach (var choice in AmountChoices())
                if (choice.Box.HasPoint(_pointer)) return choice.Amount;
            return null;
        }
        if ((string?)Prompt!["kind"] == "choose_one")
        {
            foreach (var branch in BranchChoices())
                if (branch.Box.HasPoint(_pointer)) return branch.Key;
            return null;
        }
        foreach (var option in Prompt["options"]!.AsArray())
        {
            if (SelectingSlot)
            {
                if (Lane(true, (int)option!).HasPoint(_pointer)) return option;
                continue;
            }
            var entity = Entity((int)option!);
            bool mine = (int)entity["owner"]! == Seat;
            var rect = entity["slot"] is { } pos ? Lane(mine, (int)pos) : Nexus(mine);
            if (rect.HasPoint(_pointer)) return option;
        }
        return null;
    }

    // Recalculate only on a new snapshot or a change of hovered destination.
    private void UpdateForecast()
    {
        _previewSlot = -1;
        _hoverPreview = false;
        if (Busy || !CanPreview || BattleModal)
        {
            _forecast = null;
            _prediction = null;
            return;
        }
        int mover = 0, skill = (int?)_skillPrompt?["source"] ?? 0;
        JsonNode? choice = null;
        JsonObject? tower = null;
        if (_towerSkill is "purify" or "bounce")
        {
            if (At(_pointer) is { Unit: > 0 } hit) tower = TowerTarget(hit.Unit);
            _hoverPreview = tower != null;
        }
        else if (MyPrompt)
        {
            choice = HoveredChoice();
            if (skill != 0 && choice != null) choice = SkillChoice(choice);
            _hoverPreview = choice != null;
            if (_cardPrompt != null && _hoverPreview) mover = _selected;
        }
        else if (_selected != 0)
        {
            if (PickingPosition && _lessonSlot >= 0)
            {
                _previewSlot = _lessonSlot;
                mover = _selected;
            }
            for (int i = 0; _previewSlot < 0 && i < LaneCount; i++)
                if (Lane(true, i).HasPoint(_pointer) && Accepts(i))
                {
                    _previewSlot = i;
                    if (Recalling) tower = TowerIntent("recall", _selected, i);
                    else mover = _selected;
                }
            if (InstantSpellSelected && OverBattlefield) mover = _selected;
            _hoverPreview = PickingPosition ? _previewSlot >= 0 && Lane(true, _previewSlot).HasPoint(_pointer)
                : mover != 0 || tower != null;
        }
        else if (CanPass && !Watching)
        {
            var hit = At(_pointer);
            if (hit is { Source: > 0, Card.Spell: true }) mover = hit.Source;
            if (hit is { Skill.IsActive: true, Click: not null } && SkillOption(hit.Unit) is { } option &&
                (bool?)option["legal"] == true && option["options"] == null) skill = hit.Unit;
            if (TowerButton.HasPoint(_pointer)) tower = TowerIntent((string)TowerOption["skill"]!);
            _hoverPreview = PassButton.HasPoint(_pointer) || skill != 0 || tower != null;
        }
        var first = _cardPrompt?["firstTarget"];
        var key = (mover, _previewSlot, choice?.ToString(), skill, (int?)first, tower);
        if (_prediction != key)
        {
            _prediction = key;
            _forecast = GameMatch.Predict(View, mover, _previewSlot, choice, skill, first, tower);
            _completePrediction = _forecast != null;
            // A follow-up choice may still be pending. Do not show the outgoing minion attacking.
            if (_forecast == null && (mover != 0 || skill != 0) &&
                (_previewSlot < 0 || View["slots"]![Seat]![_previewSlot] == null))
                _forecast = GameMatch.Predict(View);
            _previewLabels.Clear();
            _healthReasons.Clear();
            _summonReplacements.Clear();
            if (_forecast != null)
            {
                // Match a departure to the next arrival in that lane. A token
                // replacing a bounced minion must not announce its death.
                Dictionary<Rect2, (int Id, string? Destination)>? vacated = null;
                foreach (var effect in _forecast.BeforeCombat)
                {
                    CollectEffect(effect);
                    if ((int?)effect["target"] is not int id) continue;
                    if ((string?)effect["name"] is "unit_died" or "hero_died" or "unit_bounced" && ForecastSlot(id) is Rect2 from)
                        (vacated ??= [])[from] = (id, (string?)effect["destination"]);
                    if ((string?)effect["name"] == "unit_summoned" && ForecastSlot(id) is Rect2 to &&
                        vacated != null && vacated.Remove(to, out var old))
                        _summonReplacements[id] = old;
                }
                CollectHealthReasons(_forecast);
            }
        }
        // The rules trial knows whether the card still needs a target or branch.
        if (mover > 0 && !MyPrompt && Face(mover).Spell) _hoverPreview = _completePrediction;
    }

    private void CollectHealthReasons(Forecast forecast)
    {
        foreach (var effect in forecast.CombatEffects)
        {
            if ((int?)effect["target"] is not int id || !forecast.SurvivorHealth.ContainsKey(id)) continue;
            string reason;
            switch ((string?)effect["name"])
            {
                case "damaged": reason = $"受伤 −{effect["amount"]}"; break;
                case "armor_absorbed": reason = $"护甲抵挡 {effect["amount"]}"; break;
                case "shield_broken": reason = "圣盾抵挡"; break;
                case "healed":
                case "buffed":
                    int gain = (int?)effect["amount"] ?? Enchantment.FromSnapshot(effect["ench"]!).Bonus.Stats.Health;
                    if (gain <= 0) continue;
                    int source = (int)effect["source"]!;
                    string? card = forecast.Summons.GetValueOrDefault(source)?.Card ?? (string?)Entity(source)?["cardId"];
                    string name = card == null ? "恢复" : _library.Heroes.GetValueOrDefault(card)?.Passive?.Name
                        ?? _library.Get(card).Name;
                    reason = $"{name} +{gain}";
                    break;
                default: continue;
            }
            if (!_healthReasons.TryGetValue(id, out var reasons)) _healthReasons[id] = reasons = [];
            reasons.Add(reason);
        }
    }

    private string? SurvivorHint()
    {
        if (!ShowPrediction || !_completePrediction || _forecast == null) return null;
        int id = _previewSlot >= 0 ? _selected : At(_pointer)?.Unit ?? 0;
        if (!_forecast.SurvivorHealth.TryGetValue(id, out int hp)) return null;
        string summary = $"{Face(id).Name}   战后 {hp} 血";
        return _healthReasons.TryGetValue(id, out var reasons)
            ? summary + "   ·   " + string.Join("   ·   ", reasons) : summary;
    }

    private static string LandingLabel(string card, int delta)
    {
        if (GameMatch.Definitions[card].Play.Actions.Any(a => a is EffectAction.MoveToFirstEmpty)) return "跃迁";
        return delta < 0 ? $"左移 {-delta} 格" : $"右移 {delta} 格";
    }

    private IEnumerable<(int Id, Rect2 Box)> PreviewCards()
    {
        foreach (int id in _forecast!.PreviewUnits.Keys)
            if ((id != _selected || _previewSlot < 0) && ForecastSlot(id) is Rect2 box)
                yield return (id, box);
    }

    private (string Label, Color Tint) ReplacementLabel(int id)
    {
        var previous = Face(id);
        string name = previous.Name;
        if (Recalling) return ($"顶替{name}", Gold);
        if (Moving) return ($"与{name}换位", Gold);
        if (Devouring) return ($"吞噬{name}", Coral);
        if (previous.Hero) return ($"{name}回泉", Cyan);
        bool ferried = _forecast?.BeforeCombat.Any(e =>
            (string?)e["name"] == "unit_bounced" && (int?)e["target"] == id) == true;
        return ferried ? ($"换防·{name}回手", Cyan) : ($"破坏{name}", Coral);
    }

    private void ForecastLayer()
    {
        JsonNode PreviewUnit(int id) => _forecast?.PreviewUnits.GetValueOrDefault(id) ?? Entity(id);
        if (ShowPrediction)
        {
            // Clear every origin first, even when a spell is still being aimed
            // locally. Portraits and casualty markers use the same destinations.
            foreach (int id in _forecast!.PreviewUnits.Keys)
                if (Entity(id)?["slot"] is { } old)
                    DrawRect(Lane((int)Entity(id)["owner"]! == Seat, (int)old), Alpha(Shadow, .78f));
            foreach (var (id, box) in PreviewCards())
            {
                var unit = _forecast.PreviewUnits[id];
                UnitCard(_library.ForUnit(unit), box, unit, true);
                Plate(box, Alpha(Ally, .09f), Cyan, 2);
            }
        }
        if (_previewSlot >= 0)
        {
            int landing = _forecast?.Landing ?? _previewSlot;
            var slot = Lane(true, landing);
            if (landing != _previewSlot)
            {
                var from = Lane(true, _previewSlot).GetCenter();
                DrawDashedLine(from, slot.GetCenter(), Cyan, 3, 10);
                Hud(LandingLabel(Face(_selected).Id, landing - _previewSlot), from.X, from.Y + 27, 19, Cyan);
            }
            var occupant = View["slots"]![Seat]![_previewSlot];
            UnitCard(Face(_selected), Moving || Recalling || occupant != null ? slot : slot.Grow(-3), PreviewUnit(_selected), true);
            Plate(slot, Alpha(Ally, .12f), Cyan, 2);
            if (occupant != null)
            {
                var (label, hue) = ReplacementLabel((int)occupant);
                float offset = ShowPrediction && _forecast!.SurvivorHealth.ContainsKey(_selected) ? 33 : 22;
                Hud(label, slot.GetCenter().X, slot.End.Y + offset, 17, hue, slot.Size.X);
            }
        }
        if (!ShowPrediction || _forecast == null) return;
        foreach (int id in _forecast.GroupTargets)
            if (ForecastSlot(id) is Rect2 affected) Highlight(affected, false);
        foreach (var (id, spawn) in _forecast.Summons)
        {
            if (ForecastSlot(id) is not Rect2 box) continue;
            UnitCard(_library.Get(spawn.Card), box, faded: true, summon: spawn);
            Plate(box, Alpha(Ally, .08f), Cyan, 2);
            var label = box.Position + new Vector2(67, 17);
            if (_summonReplacements.TryGetValue(id, out var old))
            {
                var previous = _forecast.Summons.TryGetValue(old.Id, out var token) ? _library.Get(token.Card) : Face(old.Id);
                string result = old.Destination == null ? "阵亡" : BounceLabel(old.Destination);
                var hue = old.Destination == null ? Coral : Cyan;
                Plate(Center(label, new(128, 26)), Ink, hue);
                Hud(previous.Name + result, label.X, label.Y, 16, hue, 122);
                label.Y += 28;
            }
            Plate(Center(label, new(74, 26)), Ink, Cyan);
            Hud(_library.Get(spawn.Card).Name, label.X, label.Y, 16, Cyan);
        }
        foreach (var effect in _forecast.BeforeCombat)
        {
            if ((string?)effect["name"] != "unit_moved" || (int?)effect["target"] is not int id ||
                id == _selected || Entity(id) == null) continue;
            var p = Lane((int)Entity(id)["owner"]! == Seat, (int)effect["fromSlot"]!).GetCenter();
            var target = Lane((int)Entity(id)["owner"]! == Seat, (int)effect["toSlot"]!).GetCenter();
            Trail(p, target, Math.Sign(p.X - target.X) * 48, Aqua, _clock % 1);
        }
        // Keep the forecast above the skill buttons. With several effects on
        // a fallen hero, put the cross beside the stack to keep the text legible.
        (Rect2 Labels, Vector2 Cross) ForecastMarks(int id, Rect2 card)
        {
            var unit = PreviewUnit(id);
            bool fallen = _forecast.Fallen.Contains(id);
            bool skills = (string?)unit?["cardId"] is string key && unit["heroCopy"] == null &&
                _library.Heroes.TryGetValue(key, out var hero) && hero.SkillCount > 0;
            bool beside = skills && fallen && _previewLabels.TryGetValue(id, out var stack) && stack.Count > 1;
            float k = card.Size.X / LaneWidth;
            float bottom = skills ? SkillTop - (fallen && !beside ? 45 : 6) : fallen ? 58 : 96;
            var cross = new Vector2(beside ? 23 : LaneWidth / 2, skills ? SkillTop - 23 : LaneHeight / 2 - 9);
            float top = _forecast.BeforeCombat.Any(e => (string?)e["name"] == "star_fell" && (int?)e["target"] == id)
                ? 17 / k : 2;
            var region = new Rect2(card.Position + new Vector2(beside ? 48 : 23, top) * k,
                new Vector2(beside ? 82 : 88, Math.Max(14, bottom - top)) * k);
            return (region, card.Position + cross * k);
        }
        foreach (var (id, labels) in _previewLabels)
        {
            if (ForecastSlot(id) is not Rect2 slot) continue;
            var region = ForecastMarks(id, slot).Labels;
            float spacing = Math.Min(31, region.Size.Y / labels.Count);
            var p = new Vector2(region.GetCenter().X, region.End.Y - spacing / 2);
            foreach (var (value, hue, mark) in labels)
            {
                Plate(Center(p, new(region.Size.X, spacing - 2)), Alpha(Ink, .93f), mark?.Tint ?? hue);
                EffectCaption(value, p, Math.Clamp((int)spacing - 5, 11, 17), region.Size.X - 6, hue, mark);
                p.Y -= spacing;
            }
        }
        // Diagonal attacks cross the numbers of neighboring lanes. Finish all
        // lines first, then put direct damage and overflow back on top.
        _attackLabels.Clear();
        foreach (var line in _forecast.Attacks) AttackArrow(line);
        foreach (var (p, line) in _attackLabels)
        {
            if (line.Direction != 0 || !line.Open)
                DrawCircle(p, 13, Alpha(Shadow, .88f), antialiased: true);
            else Glow(p, 46, 44, Shadow);
            Figure(line.Open ? line.Amount : line.Overflow, p.X, p.Y - 1, 20, line.Open ? Colors.White : Gold);
        }
        // Anchor the outcome to the stat strip, away from portraits, skill
        // buttons and status marks. Include hits healed back to full health.
        foreach (var (id, hp) in _forecast.SurvivorHealth)
        {
            if (!_healthReasons.ContainsKey(id) && !_forecast.PreviewUnits.ContainsKey(id) &&
                !_previewLabels.ContainsKey(id)) continue;
            if (ForecastSlot(id) is not Rect2 box) continue;
            var p = new Vector2(box.GetCenter().X, box.End.Y + 6);
            var hue = hp == 1 ? Coral : Cyan;
            Panel(Center(p, new(92, 22)), new("081b27f7"), Alpha(hue, .85f), 5);
            Hud($"战后 {hp} 血", p.X, p.Y, 16, hue, 84);
        }
        foreach (int id in _forecast.Fallen)
        {
            if (_forecast.BeforeCombat.Any(e => (int?)e["sacrifice"] == id)) continue;
            if (ForecastSlot(id) is not Rect2 card) continue;
            var p = ForecastMarks(id, card).Cross;
            float scale = card.Size.X / LaneWidth;
            Glow(p, 65 * scale, 65 * scale, new("330505b5"));
            foreach (int size in new[] { 12, 9 })
                foreach (int sign in new[] { -1, 1 })
                {
                    Vector2 d = new Vector2(sign, 1) * (size == 12 ? 15 : 14) * scale;
                    DrawLine(p - d, p + d, size == 12 ? new("ffcdc1") : new("ff5248"), size * scale, true);
                }
        }
    }

    private readonly List<(Vector2 Position, AttackLine Hit)> _attackLabels = [];

    private void AttackArrow(AttackLine line)
    {
        bool mine = line.Seat == Seat;
        Color hue = mine ? Ally : Foe;
        int up = mine ? 1 : -1;
        float x = Lane(mine, line.Slot).GetCenter().X;
        bool paired = _forecast!.Attacks.Any(a => a.Seat != line.Seat && a.Slot == line.Slot);
        var p = new Vector2(x + (paired ? 37 * up : 35), AxisY);
        var badge = p + Vector2.Right * 18;
        if (line.Direction == 0)
        {
            DrawSetTransform(p, mine ? 0 : Mathf.Pi);
            Icon(Glyph.Arrow, Vector2.Zero, 33, Shadow);
            Icon(Glyph.Arrow, Vector2.Zero, 28, hue);
            DrawSetTransformMatrix(Transform2D.Identity);
        }
        else
        {
            var from = new Vector2(x + 25 * line.Direction, AxisY + 24 * up);
            var to = new Vector2(x + (LaneStep - 25) * line.Direction, AxisY - 24 * up);
            Vector2 d = (to - from).Normalized(), n = d.Orthogonal();
            DrawLine(from, to, Shadow, 8, true);
            DrawLine(from, to, hue, 4, true);
            DrawPolyline([to - d * 11 + n * 8, to, to - d * 11 - n * 8], hue, 4, true);
            badge = from.Lerp(to, .29f);
        }
        if (line.Open || line.Overflow > 0) _attackLabels.Add((badge, line));
    }

    private Rect2? ForecastSlot(int id)
    {
        if (_summonReplacements.Values.Any(old => old.Id == id)) return null;
        if (_forecast!.Summons.TryGetValue(id, out var spawn)) return Lane(spawn.Seat == Seat, spawn.Slot);
        if (_forecast.PreviewUnits.TryGetValue(id, out var preview))
        {
            int? destination = (int?)preview["slot"];
            // A movement skill can initiate a duel that kills the mover.
            destination ??= (int?)_forecast.BeforeCombat.LastOrDefault(e =>
                (int?)e["target"] == id && e["toSlot"] != null)?["toSlot"];
            if (destination != null) return Lane((int)preview["owner"]! == Seat, destination.Value);
        }
        var unit = Entity(id);
        if (unit == null) return null;
        int? pos = id == _selected && _previewSlot >= 0 ? _forecast.Landing : (int?)unit["slot"];
        if (Moving && _previewSlot >= 0 && (int?)View["slots"]![Seat]![_previewSlot] == id)
            pos = (int?)Entity(_selected)["slot"];
        return pos == null ? null : Lane((int)unit["owner"]! == Seat, pos.Value);
    }

    private static string BounceLabel(string destination) => destination switch
    {
        "fountain" => "下轮归队",
        "hand" => "弹开·回手",
        "graveyard" => "消散",
        "removed" => "移除",
        _ => CardKeywords.Bounce
    };

    private static string DestroyLabel(JsonObject effect) => (string?)effect["reason"] switch
    {
        "replace" => "破坏",
        "devour" => "吞噬",
        "sacrifice" => "牺牲",
        _ => CardKeywords.Slay
    };

    private void CollectEffect(JsonObject effect)
    {
        if ((int?)effect["target"] is not int id) return;
        string? kind = (string?)effect["name"];
        var grant = kind == "buffed" ? Enchantment.FromSnapshot(effect["ench"]!) : null;
        string value = kind switch
        {
            "damaged" when (bool?)effect["piercing"] == true => $"{CardKeywords.Piercing}−{effect["amount"]}",
            "damaged" => $"−{effect["amount"]}",
            "armor_absorbed" => $"甲−{effect["amount"]}",
            "healed" => $"+{effect["amount"]}",
            "buffed" => BuffLabel(grant!),
            "skill_refreshed" or "skill_cooled" => CooldownLabel(effect),
            "unit_recruited" => "收编",
            "unit_removed" => Face(id).IsCopy ? "移除分身" : "移除本体",
            "charges_changed" => $"雷能 {effect["amount"]}",
            "stunned" => CardKeywords.Stun,
            "silenced" => "沉默",
            "purified" => (int)Entity(id)["owner"]! == Seat ? "净化" : "驱散",
            "destroyed" => DestroyLabel(effect),
            "unit_bounced" when Recalling || _previewSlot >= 0 && View["slots"]![Seat]![_previewSlot]?.GetValue<int>() == id => "",
            "unit_bounced" => BounceLabel((string)effect["destination"]!),
            "shield_broken" => "破盾",
            _ => ""
        };
        if (value == "") return;
        var hue = kind switch
        {
            "armor_absorbed" => Steel,
            "unit_bounced" or "purified" or "unit_recruited" or "charges_changed" => Cyan,
            "healed" or "buffed" or "skill_refreshed" or "skill_cooled" when value != CardKeywords.Feeble => Aqua,
            _ => Coral
        };
        if (!_previewLabels.TryGetValue(id, out var labels)) _previewLabels[id] = labels = [];
        labels.Add((value, hue, EffectMark(kind, grant)));
    }

    private static string BuffLabel(Enchantment enchantment)
    {
        var flags = enchantment.Bonus.Flags;
        var stats = enchantment.Bonus.Stats;
        if (enchantment.Retaliation > 0) return $"+{stats.Armor}甲 反伤{enchantment.Retaliation}";
        if (flags.Contains(UnitFlag.Feeble)) return CardKeywords.Feeble;
        if (flags.Contains(UnitFlag.Taunt)) return stats.Armor > 0 ? $"嘲讽 +{stats.Armor}甲" : "嘲讽";
        if (flags.Contains(UnitFlag.DivineShield)) return "圣盾";
        if (flags.Contains(UnitFlag.Quickstrike)) return "快攻";
        if (enchantment.SetsDirection) return stats.Direction < 0 ? "左斜攻" : "右斜攻";
        if (stats.Armor > 0)
            return stats.Attack != 0 ? $"+{stats.Attack}攻 +{stats.Armor}甲" : $"+{stats.Armor} 护甲";
        if (stats.Attack == 0) return $"+{stats.Health} 上限";
        return stats.Health != 0 ? $"+{stats.Attack}/+{stats.Health}" : $"+{stats.Attack} 攻击";
    }
}
