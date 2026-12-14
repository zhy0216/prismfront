using Godot;

namespace Prismfront;

public partial class Front
{
    private IEnumerable<int> ExerciseRanked()
    {
        Click(473, 450);
        while (Age < .7f) yield return 0;
        Check(_page == Page.Ranked && _nickname.Visible && _rankedAddress.Visible, "ranked sign in");
        _nickname.Text = "星河";
        yield return 0;
        Capture("ranked-login");
        Click(1122, 622);
        yield return 0;
        Check(_deckDialog == DeckDialog.Pick && !_nickname.Visible && !_rankedAddress.Visible, "ranked deck list");
        Click(516, 178);
        yield return 0;
        Check(CurrentDeck.Name == "纯红" && _nickname.Visible && _nickname.Text == "星河", "choose before login");
        Click(1450, 74);
        yield return 0;
        Check(_page == Page.Online && _address.Visible && !_nickname.Visible, "LAN room still available");
        Click(920, 375);
        yield return 0;
        Check(_deckDialog == DeckDialog.Pick && !_address.Visible, "LAN host deck list");
        Click(460, 250);
        yield return 0;
        Check(_deckIndex == 0 && _address.Visible, "host can select a deck before opening the room");
        Back();
        yield return 0;
        _nickname.Text = "bad name";
        Click(427, 681);
        yield return 0;
        Check(_notice == RankedProtocol.NameHint, "nickname feedback");
        _nickname.Text = "星河";
        if (Arg("ranked-port") is { Length: > 0 } port)
        {
            _rankedAddress.Text = $"127.0.0.1:{port}";
            Click(427, 681);
            var client = _session.Ranked!;
            while (client.Connecting || Age < .6f) yield return 0;
            yield return 0;
            Check(client.Board?.Me.Name == _nickname.Text && !_nickname.Visible, "connected lobby " + _notice);
            Capture("ranked-lobby");
            int selected = _deckIndex;
            Click(428, 598);
            yield return 0;
            Check(_deckDialog == DeckDialog.Pick, "choose from the lobby deck list");
            Back();
            yield return 0;
            Click(633, 598);
            yield return 0;
            Check(selected != _deckIndex, "choose ranked deck");
            Click(221, 598);
            yield return 0;
            Click(427, 681);
            while (client.Pending) yield return 0;
            yield return 0;
            Check(client.Board!.Queued, "entered queue");
            Capture("ranked-matching");
            Click(633, 598);
            Click(428, 598);
            Check(selected == _deckIndex && _deckDialog == DeckDialog.None, "queued deck locked");
            Click(427, 681);
            while (client.Pending) yield return 0;
            yield return 0;
            Check(!client.Board!.Queued, "cancel queue");
            var other = new MatchSession();
            AddChild(other);
            try
            {
                other.ConnectRanked(new(_rankedAddress.Text, "云帆"), _profiles);
                while (other.Ranked!.Connecting) yield return 0;
                other.Ranked.Queue(_decks[1].Cards);
                while (other.Ranked.Pending) yield return 0;
                Click(427, 681);
                while (_page != Page.Match || Age < 1 || Busy) yield return 0;
                Check(_rankedInfo?.Opponent.Name == "云帆" && _rankedInfo.Me.Rating == 1000 && Deploying,
                    "opponent visible and ready for deployment");
                Capture("ranked-deploy");
                Click(MenuButton.GetCenter().X, MenuButton.GetCenter().Y);
                yield return 0;
                Check(_confirm, "ranked match exit confirmation");
                Click(946, 546);
                while (View["winner"] == null || Busy || client.Board == null) yield return 0;
                yield return 0;
                Check(_rankedInfo!.Change == -16 && client.Board!.Me.Losses == 1, "rating and loss in results");
                Capture("ranked-result");
                Click(639, 574);
                while (client.Pending || Age < .7f) yield return 0;
                yield return 0;
                Check(_page == Page.Ranked && client.Board!.Me.Rating == 984, "return with updated score");
                Capture("ranked-updated");
                Click(427, 760);
                yield return 0;
                Check(_nickname.Visible && _session.Ranked == null, "explicit disconnect");
            }
            finally
            {
                other.Close();
                other.QueueFree();
            }
        }
        Back();
        yield return 0;
        Check(_page == Page.Home && !_rankedAddress.Visible, "leave lobby");
    }
}
