using Godot;

namespace Prismfront;

public partial class Front
{
    private IEnumerable<int> ExerciseTowerSkills()
    {
        void Hover(Rect2 box) => _GuiInput(new InputEventMouseMotion { Position = box.GetCenter() });
        IEnumerable<int> Open(string skill, Action<GameMatch>? arrange = null)
        {
            Go(Page.Home);
            _mode = "hotseat";
            _session.Start(_mode, Presets[_deckIndex], _seed, towerSkill: skill);
            _session.ArrangeUiTest(game =>
            {
                TwilightPosition(game);
                arrange?.Invoke(game);
                game.Effects.RefreshStats();
            });
            while (Age < .7f) yield return 0;
            Check(Legal["towerSkills"]!.AsArray().Count == 1 && (string)TowerOption["skill"]! == skill,
                "only the deck's tower skill is available");
        }

        foreach (int step in Open("initiative")) yield return step;
        ClickBox(TowerButton);
        Advance(1);
        yield return 0;
        Check(QuickReady && CanPass && _quick && Seat == 0 && _history[^1].Icon == Glyph.Initiative &&
            (int)TowerOption["cost"]! == 2 && (string?)TowerOption["reason"] == "tower_skill_used" &&
            At(TowerButton.GetCenter()) == null, "initiative grants quick and disables the tower for this round");
        Capture("tower-initiative");
        ClickBox(PassButton);
        yield return 0;
        Click(800, 575);
        yield return 0;
        Check(Seat == 1 && CanPass && Hint().Contains("下轮对手先动") && _history[^1].Detail == "等待对手行动",
            "a pass invites a response and does not lock in the next round");
        ClickBox(TowerButton);
        Advance(1);
        yield return 0;
        Check(Seat == 1 && !_handover && CanPass && _quick && Hint().Contains("下轮你先动"),
            "a quick response leaves the choice to play or pass with the caster");
        Capture("quick-pass");
        ClickBox(PassButton);
        yield return 0;
        Check(_handover && Seat == 0 && Hint().Contains("下轮对手先动") && _history[^1].Detail == "等待对手行动",
            "the caster's pass now invites the original passer to respond");

        foreach (int step in Open("shift")) yield return step;
        int hero = (int)View["slots"]![Seat]![3]!;
        int other = (int)View["slots"]![Seat]![0]!;
        ClickBox(TowerButton);
        yield return 0;
        _Input(new InputEventKey { Keycode = Key.Space, Pressed = true });
        Check(PickingMover && !CanPass, "cannot pass while picking a mover");
        ClickBox(Lane(true, 0));
        Hover(Lane(true, 3));
        yield return 0;
        Check(_forecast?.Landing == 3 && ForecastSlot(hero) == Lane(true, 0) && ShowPrediction &&
            _forecast.BeforeCombat.Count(e => (string?)e["name"] == "unit_moved") == 2, "preview both halves of a swap");
        Capture("tower-swap");
        ClickBox(Lane(true, 3));
        yield return 0;
        Check(_handover && (int)View["slots"]![0]![3]! == other &&
            (int)View["slots"]![0]![0]! == hero && _history[^1].Detail.Contains("换位"), "confirm occupied shift");

        foreach (int step in Open("purify", game =>
            game.Entities[game.Slots[0][3]!.Value].BaseFlags.Add(UnitFlag.Stunned))) yield return step;
        hero = (int)View["slots"]![Seat]![3]!;
        Check(At(Lane(true, 0).GetCenter())?.Source == 0 && !CanShift(other), "a purify deck cannot drag to shift");
        ClickBox(TowerButton);
        Hover(Lane(false, 5));
        yield return 0;
        Check(ShowPrediction && _previewLabels[(int)View["slots"]![1]![5]!].Any(x => x.Text == "驱散"),
            "purify previews dispelling an enemy shield");
        Hover(Lane(true, 3));
        yield return 0;
        Check(ShowPrediction && _previewLabels[hero].Any(x => x.Text == "净化"), "preview cleansing a stunned ally");
        Capture("tower-purify");
        ClickBox(Lane(true, 3));
        yield return 0;
        Check(_handover && Entity(hero)["flags"]!["stunned"] == null && _history[^1].Icon == Glyph.Purify,
            "cleanse resolves on the authority");

        foreach (int step in Open("bounce")) yield return step;
        hero = (int)View["slots"]![Seat]![0]!;
        ClickBox(TowerButton);
        Hover(Lane(true, 0));
        yield return 0;
        Check(TowerTarget((int)View["slots"]![1]![5]!) == null && ShowPrediction && (int)TowerOption["cost"]! == 1 &&
            _forecast!.Resources[0].Crystals == 5 && _previewLabels[hero].Any(x => x.Text == "下轮归队"),
            "one-mana tower bounce targets allies only");
        Capture("tower-bounce");
        ClickBox(Lane(true, 0));
        yield return 0;
        Check(_handover && _history[^1].Icon == Glyph.Bounce && _history[^1].Title.Contains("1 魔力") &&
            (int)View["players"]![0]!["crystals"]! == 5, "bounce recorded once");

        foreach (int step in Open("recall")) yield return step;
        ClickBox(TowerButton);
        yield return 0;
        Check(!Choosing && CanPass && (string?)TowerOption["reason"] == "no_target", "no hero to recall");
        foreach (int step in Open("recall", game =>
        {
            foreach (int lane in new[] { 4, 0 })
                game.Bounce(game.Players[0].BaseId, game.Entities[game.Slots[0][lane]!.Value]);
        })) yield return step;
        hero = Zone(0, "fountain").Last();
        ClickBox(TowerButton);
        yield return 0;
        var portrait = PortraitBox(true, 1, 2);
        ClickBox(portrait);
        Hover(Lane(true, 3));
        yield return 0;
        Check(_selected == hero && !Accepts(1) && Accepts(0) && Accepts(3) && _forecast?.Landing == 3 &&
            _forecast.Resources[0].Crystals == 1, "recall the second hero over another hero, never a minion");
        Capture("tower-recall");
        _Input(new InputEventKey { Keycode = Key.Escape, Pressed = true });
        yield return 0;
        Check(!Choosing && (int)View["players"]![Seat]!["crystals"]! == 6, "cancel recall for free");
        ClickBox(TowerButton);
        yield return 0;
        ClickBox(portrait, Lane(true, 3).GetCenter());
        yield return 0;
        Check(_handover && (int)View["slots"]![0]![3]! == hero && _history[^1].Icon == Glyph.Recall &&
            (int)View["players"]![0]!["crystals"]! == 1, "drag to recall and replace a hero");

        foreach (int step in Open("draw")) yield return step;
        int before = (int)View["seq"]!;
        int handSize = Zone(0, "hand").Length;
        Hover(TowerButton);
        yield return 0;
        Check(ShowPrediction && _forecast!.Resources[Seat] is { Drawn: 1, Crystals: 4 }
            && (int)View["seq"]! == before, "preview the draw without spending crystals");
        Capture("tower-draw");
        ClickBox(TowerButton);
        yield return 0;
        Check(_handover && (int)View["zoneCounts"]!["p0:hand"]! == handSize + 1 &&
            _history[^1].Icon == Glyph.TowerDraw, "one click draws a card and ends the action");
        Go(Page.Home);
        yield return 0;
    }
}
