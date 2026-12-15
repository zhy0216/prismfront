using Godot;

namespace Prismfront;

public partial class Front
{
    private IEnumerable<int> ExerciseTowerSkills()
    {
        void Hover(Rect2 box) => _GuiInput(new InputEventMouseMotion { Position = box.GetCenter() });
        IEnumerable<int> Pick(int index)
        {
            ClickBox(TowerButton);
            yield return 0;
            Check(_towerOpen && !CanPass, "tower menu captures input");
            ClickBox(TowerRow(index));
            yield return 0;
        }

        Start("hotseat");
        _session.ArrangeUiTest(game =>
        {
            TwilightPosition(game);
            int ally = game.Slots[0][3]!.Value;
            game.Entities[ally].BaseFlags.Add(UnitFlag.Stunned);
            game.Effects.RefreshStats();
        });
        while (Age < .7f) yield return 0;
        int before = (int)View["seq"]!;
        int hero = (int)View["slots"]![Seat]![3]!;
        int other = (int)View["slots"]![Seat]![8]!;
        ClickBox(TowerButton);
        Hover(TowerRow(0));
        yield return 0;
        Check(_towerOpen && Legal["towerSkills"]!.AsArray().Count == 6, "all tower skills visible");
        Capture("tower-skills");
        Hover(TowerRow(5));
        yield return 0;
        Check(ShowPrediction && _forecast!.Resources[Seat] is { Drawn: 1, Crystals: 4 }
            && (int)View["seq"]! == before, "preview the draw without spending crystals");
        Capture("tower-draw");
        ClickBox(TowerRow(3));
        _Input(new InputEventKey { Keycode = Key.Space, Pressed = true });
        yield return 0;
        Check(_towerOpen && (int)View["seq"]! == before, "no hero to recall and no passing while choosing");
        ClickBox(Lane(true, 3));
        yield return 0;
        Check(!Choosing && _detail == null, "outside click dismisses menu without selecting a card");

        foreach (int step in Pick(4)) yield return step;
        Advance(1);
        yield return 0;
        Check(QuickReady && CanPass && _quick && Seat == 0 && _history[^1].Icon == Glyph.Initiative,
            "initiative keeps the acting seat and grants quick");
        Capture("tower-initiative");
        foreach (int step in Pick(0)) yield return step;
        ClickBox(Lane(true, 8));
        Hover(Lane(true, 3));
        yield return 0;
        Check(_forecast?.Landing == 3 && ForecastSlot(hero) == Lane(true, 8) && ShowPrediction &&
            _forecast.BeforeCombat.Count(e => (string?)e["name"] == "unit_moved") == 2, "preview both halves of a swap");
        Capture("tower-swap");
        ClickBox(Lane(true, 3));
        Advance(1);
        yield return 0;
        Check(!QuickReady && CanPass && _quick && Seat == 0 && (int)View["slots"]![0]![3]! == other &&
            (int)View["slots"]![0]![8]! == hero && _history[^1].Detail.Contains("换位"), "confirm occupied shift");
        ClickBox(TowerButton);
        yield return 0;
        Check((int)Legal["towerSkills"]![0]!["cost"]! == 2 && (int)Legal["towerSkills"]![1]!["cost"]! == 1,
            "tower cost rises independently");
        Capture("tower-costs");
        ClickBox(TowerRow(1));
        Hover(Lane(false, 7));
        yield return 0;
        Check(ShowPrediction && _previewLabels[(int)View["slots"]![1]![7]!].Any(x => x.Text == "驱散"),
            "purify previews dispelling an enemy shield");
        Hover(Lane(true, 8));
        yield return 0;
        Check(ShowPrediction && _previewLabels[hero].Any(x => x.Text == "净化"), "preview cleansing a stunned ally");
        Capture("tower-purify");
        ClickBox(Lane(true, 8));
        yield return 0;
        Check(_handover && Entity(hero)["flags"]!["stunned"] == null && _history[^1].Icon == Glyph.Purify,
            "cleanse resolves on the authority");
        Go(Page.Home);

        Start("hotseat");
        _session.ArrangeUiTest(game =>
        {
            TwilightPosition(game);
            game.Players[0].Crystals = 8;
            game.Bounce(game.Players[0].BaseId, game.Entities[game.Slots[0][4]!.Value]);
            game.Effects.RefreshStats();
        });
        while (Age < .7f) yield return 0;
        hero = (int)View["slots"]![Seat]![8]!;
        foreach (int step in Pick(2)) yield return step;
        Hover(Lane(true, 8));
        yield return 0;
        Check(TowerTarget((int)View["slots"]![1]![7]!) == null && ShowPrediction &&
            _previewLabels[hero].Any(x => x.Text == "下轮归队"), "tower bounce targets allies only");
        ClickBox(Lane(true, 8));
        yield return 0;
        Check(_handover && _history[^1].Icon == Glyph.Bounce, "bounce recorded once");
        Click(800, 575);
        Advance(1);
        yield return 0;
        PrimaryAction();
        yield return 0;
        Click(800, 575);
        Advance(1);
        yield return 0;
        Check(Seat == 0 && Zone(0, "fountain").Last() == hero, "both resting heroes available");
        foreach (int step in Pick(3)) yield return step;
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
        foreach (int step in Pick(3)) yield return step;
        ClickBox(portrait, Lane(true, 3).GetCenter());
        yield return 0;
        Check(_handover && (int)View["slots"]![0]![3]! == hero && _history[^1].Icon == Glyph.Recall &&
            (int)View["players"]![0]!["crystals"]! == 1, "drag to recall and replace a hero");
        Go(Page.Home);

        Start("hotseat");
        _session.ArrangeUiTest(TwilightPosition);
        while (Age < .7f) yield return 0;
        int handSize = Zone(0, "hand").Length;
        foreach (int step in Pick(4)) yield return step;
        Advance(1);
        yield return 0;
        foreach (int step in Pick(5)) yield return step;
        Advance(1);
        yield return 0;
        Check(!Choosing && CanPass && Seat == 0 && !QuickReady && _quick && Zone(0, "hand").Length == handSize + 1 &&
            (int)Legal["towerSkills"]![5]!["cost"]! == 3 && _history[^1].Icon == Glyph.TowerDraw,
            "one click draws a card, consumes quick and raises only the draw price");
        Go(Page.Home);
        yield return 0;
    }
}
