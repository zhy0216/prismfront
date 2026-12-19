using Godot;

namespace Prismfront;

public partial class Front
{
    private IEnumerable<int> ExerciseRanked()
    {
        Click(352, 788);
        yield return 0;
        Check(_page == Page.Ranked && _nickname.Visible, "account shortcut");
        Back();
        yield return 0;
        Check(_page == Page.Home, "account shortcut returns home");
        Click(352, 400);
        yield return 0;
        Click(352, 571);
        while (Age < .7f) yield return 0;
        Check(_page == Page.Ranked && _nickname.Visible && _rankedAddress.Visible, "ranked sign in");
        _nickname.Text = "星河";
        yield return 0;
        Capture("ranked-login");
        string initialAddress = _rankedAddress.Text;
        _rankedAddress.Text = "ws://cards.example";
        Click(428, 603);
        yield return 0;
        Check(!_email.Visible && _notice.Contains("wss://"), "no cleartext email login outside loopback");
        _rankedAddress.Text = "wss://cards.example";
        Click(428, 603);
        yield return 0;
        Check(_email.Visible && !_nickname.Visible, "email form from login");
        _email.Text = "someone@example.com";
        Back();
        yield return 0;
        Check(!_email.Visible && _email.Text == "" && _nickname.Visible, "clear private fields after leaving");
        _rankedAddress.Text = initialAddress;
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
            Check(client.Board!.Queued && !CanReconnect && RankedResume.Load(_profiles) == null,
                "queueing does not create a resume shortcut");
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
                ClickBox(MenuButton);
                yield return 0;
                Check(_confirm, "ranked match exit confirmation");
                Capture("ranked-leave");
                Click(800, 546);
                while (other.CanSubmit || Age < .9f) yield return 0;
                Check(_page == Page.Home && CanReconnect && !client.Connected, "leave a resumable ranked game");
                Capture("home-reconnect");
                _rankedResume = RankedResume.Load(_profiles);
                Check(_rankedResume?.Profile == new RankedProfile(_rankedAddress.Text, "星河"),
                    "restart uses the match identity even when another player logged in last");
                _nickname.Text = "另一个昵称";
                Click(352, 400);
                client = _session.Ranked!;
                while (_page != Page.Match || !other.CanSubmit || Busy || Age < .5f) yield return 0;
                yield return 0;
                Check(_rankedInfo?.Me.Name == "星河" && _rankedInfo.Opponent.Name == "云帆" && Deploying,
                    "resume the same game directly from home");
                Click(1196, 59);
                yield return 0;
                Check(_battlePanel == BattlePanel.Decks && View["actionSecondsLeft"] != null &&
                    _hits.Count(hit => hit.Card?.Collectible == true) == 42, "ranked tracker is complete on reconnect");
                Capture("ranked-tracker");
                Back();
                yield return 0;
                ClickBox(MenuButton);
                yield return 0;
                Click(1025, 546);
                while (View["winner"] == null || Busy || client.Board == null) yield return 0;
                yield return 0;
                Check(_rankedInfo!.Change == -16 && client.Board!.Me.Losses == 1, "rating and loss in results");
                Check(!CanReconnect && RankedResume.Load(_profiles) == null, "result clears the resume shortcut");
                Capture("ranked-result");
                Click(639, 574);
                while (client.Pending || Age < .7f) yield return 0;
                yield return 0;
                Check(_page == Page.Ranked && client.Board!.Me.Rating == 984, "return with updated score");
                Capture("ranked-updated");
                if (Arg("mailbox") is { Length: > 0 } mailbox)
                    foreach (int step in ExerciseEmail(mailbox)) yield return step;
                Click(530, 760);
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
        Check(_page == Page.Modes && !_rankedAddress.Visible && _session.Ranked == null, "leave lobby");
        Back();
        yield return 0;
        Check(_page == Page.Home && !CanReconnect, "return to start");
        var profile = new RankedProfile(_rankedAddress.Text, _nickname.Text);
        string key = profile.Key(_profiles);
        SaveRankedResume(new(profile, DateTimeOffset.UtcNow.AddSeconds(60)));
        yield return 0;
        Click(352, 525);
        yield return 0;
        Check(!CanReconnect && RankedResume.Load(_profiles) == null && profile.Key(_profiles) == key,
            "disconnect clears the shortcut and preserves the login key");
        Click(352, 400);
        yield return 0;
        Check(_page == Page.Modes, "disconnect restores the mode picker");
        Back();
        yield return 0;
        SaveRankedResume(new(profile, DateTimeOffset.UtcNow.AddSeconds(-1)));
        Check(RankedResume.Load(_profiles) == null, "expired games cannot be resumed on restart");
        yield return 0;
        Check(!CanReconnect, "expired game removed from home");
        if (Arg("ranked-port") != "")
        {
            SaveRankedResume(new(profile, DateTimeOffset.UtcNow.AddSeconds(60)));
            yield return 0;
            Click(352, 400);
            while (_session.Ranked!.Connecting) yield return 0;
            yield return 0;
            Check(_page == Page.Ranked && _session.Ranked.Board != null && !CanReconnect && _notice.Contains("结束"),
                "a stale shortcut falls back to the lobby without queueing");
            Back();
            yield return 0;
            Back();
            yield return 0;
        }
    }

    private IEnumerable<int> ExerciseEmail(string mailbox)
    {
        var original = _session.Ranked!.Profile;
        string originalKey = original.Key(_profiles);
        for (int pass = 0; pass < 2; pass++)
        {
            bool register = pass == 0;
            var guest = _session.Ranked!.Profile;
            string key = guest.Key(_profiles);
            Click(320, 760);
            yield return 0;
            Check(_email.Visible && _otp.Visible && !_rankedAddress.Visible && _emailProfile == guest, "offer guest binding");
            _email.Text = register ? "Player@example.com" : "player@example.com";
            Click(550, 453);
            while (_session.Ranked?.Connecting == true) yield return 0;
            yield return 0;
            Check(_challenge.Length == 32 && ResendSeconds > 0, "email sent with cooldown " + _notice);
            string code = File.ReadAllText(mailbox);
            if (register)
            {
                Capture("ranked-email");
                _otp.Text = code == "000000" ? "111111" : "000000";
                Click(427, 681);
                while (_session.Ranked?.Connecting == true) yield return 0;
                yield return 0;
                Check(_notice.Contains("错误") && _otp.Text == "" && original.Key(_profiles) == originalKey, "reject wrong code");
            }
            _otp.Text = code;
            Click(427, 681);
            while (_session.Ranked?.Connecting == true) yield return 0;
            yield return 0;
            Check(_session.Ranked?.Board is { EmailBound: true, Me: { Name: "星河", Losses: 1, Rating: 984 } }
                && _email.Text == "" && !_otp.Visible && original.HasSession(_profiles) && original.Key(_profiles) != originalKey,
                "bound email restores original rating " + _notice);
            if (register)
            {
                Capture("ranked-account");
                Back();
                yield return 0;
                Back();
                yield return 0;
                Check(_page == Page.Home && RankedProfile.Last(_profiles) == original, "remember successful account");
                Click(352, 400);
                yield return 0;
                Click(352, 571);
                while (_session.Ranked?.Connecting == true) yield return 0;
                yield return 0;
                Check(_session.Ranked?.Board is { EmailBound: true, Me.Name: "星河" }, "automatic email session resume");
            }
            Click(320, 760);
            while (_session.Ranked?.Pending == true) yield return 0;
            yield return 0;
            Check(_nickname.Visible && !original.HasSession(_profiles), "logout clears device session");
            if (register) _nickname.Text = "浮云";
            else Check(_nickname.Text == guest.Name && guest.Key(_profiles) == key, "return to the same local guest");
            Click(427, 681);
            while (_session.Ranked?.Connecting == true) yield return 0;
            yield return 0;
            Check(_session.Ranked?.Board is { EmailBound: false, Me: { Name: "浮云", Rating: 1000 } },
                "guest retained separately " + _notice);
        }
    }

    private IEnumerable<int> ExerciseRoomResume()
    {
        var host = new MatchSession { SaveResults = false };
        AddChild(host);
        try
        {
            _address.Text = $"127.0.0.1:{Random.Shared.Next(22000, 48000)}";
            host.Start("host", "mixed", 123, _address.Text);
            Check(host.IsListening, "LAN test host");
            Start("join");
            while (_page != Page.Match || !_session.CanSubmit) yield return 0;
            yield return 0;
            int seat = Seat;
            ClickBox(MenuButton);
            yield return 0;
            Click(800, 546);
            while (host.CanSubmit) yield return 0;
            yield return 0;
            Check(_page == Page.Home && CanReconnect && RankedResume.Load(_profiles) == null,
                "keep a LAN seat in memory only");
            Click(352, 400);
            while (_page != Page.Match || !_session.CanSubmit) yield return 0;
            yield return 0;
            Check(Seat == seat && host.CanSubmit && _mode == "join", "resume LAN game");
            ClickBox(MenuButton);
            yield return 0;
            Click(800, 546);
            yield return 0;
            Click(352, 525);
            yield return 0;
            Check(_page == Page.Home && !CanReconnect && !_session.Joining, "forget a LAN seat");
        }
        finally
        {
            host.Close();
            host.QueueFree();
        }
    }
}
