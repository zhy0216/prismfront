using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private IEnumerable<int> ExerciseMenuLogin()
    {
        var guest = EnteredProfile;
        OfferMenuLogin();
        while (Age < 1.1f) yield return 0;
        Check(MenuLoginVisible && _email.Visible && _otp.Visible && !_otp.Editable &&
            _emailProfile?.Address == RankedProfile.PublicServer && _session.Ranked == null, "offer email login offline");
        Capture("home-login");
        Click(352, 400);
        yield return 0;
        Check(MenuLoginVisible && At(new(352, 400)) == null, "menu is blocked until the player chooses");
        Click(932, 458);
        yield return 0;
        Check(_notice.Contains("邮箱") && _session.Ranked == null, "empty email feedback on menu");
        _email.Text = "private@example.org";
        Click(990, 710);
        yield return 0;
        Check(!_nickname.Visible && _rankedAddress.Visible && !_email.Visible, "menu server settings");
        Capture("home-login-settings");
        _rankedAddress.Text = "ws://cards.example";
        Click(915, 613);
        yield return 0;
        Check(_rankedAddress.Visible && _notice.Contains("wss://"), "reject insecure email endpoint");
        Back();
        yield return 0;
        Check(_email.Visible && _email.Text != "" && EnteredProfile == guest, "cancel login settings");
        string profiles = _profiles;
        _profiles = Path.Combine(profiles, "startup-guest");
        string port = Arg("ranked-port");
        string local = "127.0.0.1:" + (port == "" ? "1" : port);
        Click(990, 710);
        yield return 0;
        _rankedAddress.Text = local;
        Click(915, 613);
        yield return 0;
        Back();
        yield return 0;
        Check(!MenuLoginVisible && EnteredProfile.Address == local && _session.Ranked == null,
            "skip login without losing the confirmed server");
        OfferMenuLogin(openAccount: true);
        yield return 0;
        Check(_emailProfile?.Address == local, "reopening login retains the selected server");
        Click(675, 592);
        yield return 0;
        Check(!MenuLoginVisible && !_email.Visible && !_otp.Visible && _email.Text == "" &&
            _session.Ranked == null && RankedProfile.Last(_profiles) == null, "guest continues offline");
        Check(EnteredProfile.Address == local && EnteredProfile.Name != "", "the guest keeps the selected server");
        Click(352, 400);
        yield return 0;
        Click(352, 659);
        Check(_page == Page.Custom && _session.Ranked?.Profile == EnteredProfile && !_nickname.Visible &&
            !_rankedAddress.Visible && !_email.Visible, "custom play uses the guest without another login");
        if (port != "")
        {
            while (_session.Ranked!.Connecting) yield return 0;
            yield return 0;
            Check(_session.Ranked.Board?.Me.Name == EnteredProfile.Name && RankedProfile.Last(_profiles) == EnteredProfile,
                "guest can enter a room lobby on the chosen server " + _notice);
        }
        Back();
        yield return 0;
        Back();
        yield return 0;
        OfferMenuLogin();
        Check(MenuLoginVisible == (port == ""), "remember only a successful guest connection");
        if (MenuLoginVisible) Back();
        _profiles = profiles;
        UpdateAccountLabel();
        if (Arg("mailbox") is not { Length: > 0 } mailbox) yield break;

        Click(352, 788);
        yield return 0;
        Click(990, 710);
        yield return 0;
        var account = new RankedProfile($"127.0.0.1:{Arg("ranked-port")}", "星光");
        _rankedAddress.Text = account.Address;
        Click(915, 613);
        yield return 0;
        Check(_emailProfile?.Address == account.Address, "custom menu login server");
        _email.Text = "menu@example.org";
        Click(932, 458);
        while (_session.Ranked?.Connecting == true) yield return 0;
        yield return 0;
        Check(_challenge.Length == 32 && ResendSeconds > 0 && _otp.Editable, "menu code sent " + _notice);
        _otp.Text = File.ReadAllText(mailbox);
        Click(915, 592);
        while (_session.Ranked?.Connecting == true) yield return 0;
        yield return 0;
        Check(_registrationName.Visible && _registrationName.Text == "" && _registrationName.HasFocus() &&
            !_email.Visible && !_otp.Visible && _challenge == "" && _otp.Text == "" && RankedProfile.Last(_profiles) == null,
            "new email requires a name before registration " + _notice);
        Capture("home-register");
        Click(915, 610);
        yield return 0;
        Check(_notice.Contains("请填写玩家昵称"), "no random name for empty input");
        _registrationName.Text = "bad name";
        Click(915, 610);
        yield return 0;
        Check(_notice == RankedProtocol.NameHint, "name format feedback on registration");
        _registrationName.Text = "mOoN";
        Click(915, 610);
        while (_session.Ranked?.Connecting == true) yield return 0;
        yield return 0;
        Check(_registrationName.Visible && _notice.Contains("已被使用") && RankedProfile.Last(_profiles) == null,
            "reject an existing guest name ignoring case " + _notice);
        Capture("home-name-taken");
        _registrationName.Text = account.Name;
        Click(915, 610);
        while (_session.Ranked?.Connecting == true) yield return 0;
        yield return 0;
        Check(!MenuLoginVisible && _page == Page.Home && _session.Ranked == null &&
            _email.Text == "" && _otp.Text == "" && !_registrationName.Visible && _registration == "" &&
            RankedProfile.Last(_profiles) == account &&
            account.HasSession(_profiles) && _accountLabel.Contains(account.Name) && _cloudProfile == account,
            "sign in and sync decks from home " + _notice);
        OfferMenuLogin();
        Check(!MenuLoginVisible, "saved account skips login");
        foreach (int step in ExerciseAccountDeck()) yield return step;
        foreach (int step in ExerciseAccountStory()) yield return step;
        Click(352, 400);
        yield return 0;
        foreach (var (y, page) in new[] { (557, Page.Ranked), (659, Page.Custom) })
        {
            Click(352, y);
            Check(_page == page && _session.Ranked?.Profile == account && !_nickname.Visible &&
                !_rankedAddress.Visible && !_email.Visible, "menu login carries over during the handshake");
            while (_session.Ranked!.Connecting) yield return 0;
            yield return 0;
            Check(_session.Ranked.Board is { EmailBound: true } board && board.Me.Name == account.Name &&
                !_nickname.Visible && !_email.Visible, "enter the lobby with the same account " + _notice);
            Back();
            yield return 0;
        }
        Back();
        yield return 0;
        Click(352, 788);
        while (_session.Ranked?.Connecting == true) yield return 0;
        yield return 0;
        Check(_page == Page.Ranked && _session.Ranked?.Board?.EmailBound == true, "open account in lobby");
        Click(320, 760);
        while (_session.Ranked?.Pending == true) yield return 0;
        yield return 0;
        Check(!account.HasSession(_profiles) && _cloudProfile == null, "logout menu account");
        Check(_storyProgress.Cleared == 0 && ReadStoryProgress().Cleared == 0 && _storySync == null && _nextStorySync == null,
            "guest cannot see or sync the account's story progress");
        Check(_deckIndex == 0 && _decks.Count == Presets.Length && _deckStore.History.Length == 0,
            "guest cannot see the account's custom deck or history");
        Back();
        while (Age < 1.1f) yield return 0;
    }

    private IEnumerable<int> ExerciseAccountDeck()
    {
        const string name = "星光计划";
        var preset = CurrentDeck;
        Click(352, 504);
        yield return 0;
        ClickBox(EditorTowerButton);
        yield return 0;
        ClickBox(DeckTowerRow(5));
        yield return 0;
        Click(1390, 833);
        yield return 0;
        Check(_deckDialog == DeckDialog.Name, "name an account deck");
        _deckName.Text = name;
        Click(940, 570);
        yield return 0;
        Check(_page == Page.Home && !IsPreset && CurrentDeck.Name == name, "save and select an account deck");
        while ((_deckSync != null || _syncRequested) && _deckSyncError == "" && Age < 10) yield return 0;
        Check(_deckSync == null && !_syncRequested && _deckSyncError == "" &&
            _deckStore.Pending() == null && _deckStore.Cursor > 0, "server accepted the deck " + _deckSyncError);
        foreach (int step in OpenEditorDecks()) yield return step;
        while (Age < .5f) yield return 0;
        Check(_deckStore.History.Length == 1 && _deckStore.History[0].Deck == CurrentDeck &&
            CurrentDeck.Name == name && CurrentDeck.TowerSkill == "draw" && CurrentDeck.Cards.SequenceEqual(preset.Cards),
            "account listing loads the saved version and complete card order");
        Capture("deck-account");
        Click(810, 406);
        yield return 0;
        Check(_deckDialog == DeckDialog.None && _sourceDeck == CurrentDeck, "reload the account deck");
        Back();
        yield return 0;
    }

    private IEnumerable<int> ExerciseRanked()
    {
        Click(352, 788);
        yield return 0;
        Check(MenuLoginVisible && _email.Visible, "account shortcut reopens menu login");
        Back();
        yield return 0;
        Check(_page == Page.Home && !_email.Visible, "escape hides menu login");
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
        Click(912, 295);
        yield return 0;
        Check(_draftMode && At(new(920, 375)) == null, "draft room does not require a host deck");
        while (Age < .5f) yield return 0;
        Capture("draft-lan");
        Back();
        yield return 0;
        Check(_draftMode && At(new(1122, 622)) == null, "draft lobby skips deck selection");
        Click(337, 73);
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
            Click(565, 73);
            yield return 0;
            Check(_draftMode && At(new(428, 598)) == null, "switch to draft in the connected lobby");
            Capture("draft-lobby");
            Click(427, 681);
            while (client.Pending) yield return 0;
            yield return 0;
            Click(337, 73);
            Check(client.Board is { Queued: true, Draft: true } && _draftMode, "lock the format while queued");
            Click(427, 681);
            while (client.Pending) yield return 0;
            yield return 0;
            Click(337, 73);
            yield return 0;
            Check(!_draftMode && !client.Board!.Queued && selected == _deckIndex, "switch back after draft cancellation");
            var other = new MatchSession();
            AddChild(other);
            try
            {
                other.ConnectRanked(new(_rankedAddress.Text, "云帆"), Path.Combine(_profiles, "rival"));
                while (other.Ranked!.Connecting) yield return 0;
                foreach (int step in ExerciseCustomRooms(other)) yield return step;
                client = _session.Ranked!;
                other.Ranked.Queue(_decks[1].Cards);
                while (other.Ranked.Pending) yield return 0;
                Click(427, 681);
                while (_page != Page.Match || Age < 1 || Busy) yield return 0;
                Check(_rankedInfo?.Opponent.Name == "云帆" && _rankedInfo.Me.Rating == 1000 && Deploying &&
                    _current?.Clock is { Actor: -1, ActionMs: > 29_000 and <= 30_000, Seat0.Millis: 150_000, Seat1.Millis: 150_000 },
                    "opponent and both clocks visible during ranked deployment");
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
                    _hits.Count(hit => hit.Card?.Collectible == true) ==
                        View["deckLists"]!.AsArray().Sum(deck => deck!["cards"]!.AsObject().Count),
                    "ranked tracker is complete on reconnect");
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
        OfferMenuLogin();
        Check(!MenuLoginVisible, "login never covers the resume button");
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
        if (Arg("ranked-port") == "") yield break;
        foreach (bool custom in new[] { false, true })
        {
            SaveRankedResume(new(profile, DateTimeOffset.UtcNow.AddSeconds(60), custom));
            yield return 0;
            Click(352, 400);
            while (_session.Ranked!.Connecting || _session.Ranked.Pending) yield return 0;
            yield return 0;
            Check(_page == (custom ? Page.Custom : Page.Ranked) && _session.Ranked.Board is { Queued: false } &&
                (_session.Ranked.Rooms != null) == custom && !CanReconnect && _notice.Contains("结束"),
                "a stale shortcut returns to the matching lobby without queueing");
            Back();
            yield return 0;
            Back();
            yield return 0;
        }
    }

    private IEnumerable<int> ExerciseCustomRooms(MatchSession other)
    {
        var rival = other.Ranked!;
        JsonObject? deployment = null;
        void OnRivalView(JsonObject view, JsonObject legal, int seat, JsonArray events)
        {
            if ((string?)view["phase"] == "deploy" && view["winner"] == null)
                deployment = MatchBot.Fallback(view, legal);
        }
        other.Snapshot += OnRivalView;
        int selected = _deckIndex;
        Check(At(new(1210, 74)) == null, "room browser is no longer nested inside ranked play");
        Back();
        yield return 0;
        Click(352, 659);
        var client = _session.Ranked!;
        while (client.Connecting || client.Pending || Age < .5f) yield return 0;
        yield return 0;
        Check(_page == Page.Custom && client.Rooms is { Length: 0 } && _roomFields.All(f => f.Input.Visible),
            "saved login opens the custom lobby directly");
        Capture("rooms-empty");
        Click(1455, 73);
        yield return 0;
        Check(_page == Page.Custom && _nickname.Visible && _roomFields.All(f => !f.Input.Visible),
            "disconnect to change the custom server or nickname");
        Click(427, 681);
        client = _session.Ranked!;
        while (client.Connecting || client.Pending) yield return 0;
        yield return 0;
        Check(client.Rooms is { Length: 0 } && !_nickname.Visible, "manual login opens the room browser");
        _roomFields[0].Input.Text = "0";
        Click(333, 733);
        yield return 0;
        Check(client.Room == null && _notice.Contains("血量"), "health feedback before sending");
        for (int count = 11; count >= 5; count--)
        {
            ClickBox(RoomSlotButton(count));
            yield return 0;
            Check(_roomSlots == count, $"select {count} lanes");
        }
        Click(520, 192);
        Check(_roomSlots == 7, "reset to seven lanes");
        Click(529, 325);
        Check(_roomFields[0].Value == 45, "increment from the default health");
        _roomFields[0].Input.Text = "200";
        _roomFields[1].Input.Text = "212";
        Click(352, 447);
        Click(352, 508);
        Click(529, 569);
        ClickBox(RoomSlotButton(11));
        Click(333, 733);
        while (client.Pending) yield return 0;
        yield return 0;
        Check(client.Room is { Guest: null } && client.Room.Listing.Settings == new MatchSettings(200, 212, 25, 55, 35, 11)
            && _roomFields.All(f => !f.Input.Visible) && !CanReconnect && At(new(800, 773)) == null, "custom room waiting for a rival");
        Capture("room-waiting");
        rival.JoinRoom(client.Room!.Listing.Id);
        while (rival.Pending || client.Room.Guest == null) yield return 0;
        yield return 0;
        Check(_page == Page.Custom && !client.Playing && client.Room.Guest == "云帆", "both seats can choose a deck");
        Capture("room-decks");
        Click(544, 631);
        yield return 0;
        Check(_deckIndex != selected, "cycle after the guest joined");
        Click(800, 773);
        while (client.Pending || !rival.Room!.HostReady) yield return 0;
        yield return 0;
        Check(At(new(405, 631)) == null && At(new(544, 631)) == null && At(new(642, 631)) == null &&
            !CanReconnect, "ready locks the host deck");
        Capture("room-ready");
        Click(800, 773);
        while (client.Pending || rival.Room!.HostReady) yield return 0;
        yield return 0;
        Click(405, 631);
        yield return 0;
        Check(_deckDialog == DeckDialog.Pick, "unready to change decks");
        Click(516, 178);
        yield return 0;
        Click(642, 631);
        rival.SetReady(true, _decks[1].Cards, "draw");
        while (!client.Room.GuestReady || Age < .5f) yield return 0;
        Check(_page == Page.DeckEditor && _sourceDeck == CurrentDeck && !client.Playing,
            "edit without leaving the room while the other player readies");
        Capture("room-edit");
        Back();
        yield return 0;
        Check(_page == Page.Custom && CurrentDeck.Name == "纯红" && !client.Playing, "one ready player must wait");
        Click(800, 773);
        while (_page != Page.Match || Age < .55f || Busy || !other.CanSubmit) yield return 0;
        Check(_customInfo is { Opponent: "云帆" } && _rankedInfo == null && Deploying && LaneCount == 11 &&
            RankedResume.Load(_profiles)?.Custom == true && (int)View["rules"]!["baseHp"]! == 200 &&
            _current?.Clock is { Seat0.Millis: 212_000, Seat1.Millis: 212_000 } &&
            View["deckLists"]![Seat]!["heroes"]!.AsArray().Select(h => (string)h!).SequenceEqual(GameMatch.DeckHeroes(CurrentDeck.Cards)),
            "ready starts the custom match with the latest deck, hp and clock");
        Capture("room-deploy");
        ClickBox(MenuButton);
        yield return 0;
        Click(800, 546);
        while (other.CanSubmit || Age < .9f) yield return 0;
        Check(_page == Page.Home && _rankedResume?.Custom == true && !client.Connected,
            "leave a resumable custom game");
        Capture("home-room-reconnect");
        Click(352, 400);
        client = _session.Ranked!;
        while (_page != Page.Match || !other.CanSubmit || Busy || Age < .5f) yield return 0;
        Check(client.CustomMatch && _customInfo?.Opponent == "云帆" && _rankedInfo == null &&
            (int)View["rules"]!["baseHp"]! == 200, "resume the same unranked room from the menu");
        IEnumerable<int> PlayEdges(int count)
        {
            var heroes = FloatingHeroHits.ToArray();
            Check(Deploying && LaneCount == count && heroes.Length == 2 && !heroes[0].Box.Intersects(heroes[1].Box) &&
                Enumerable.Range(0, count).All(i => At(Lane(true, i).GetCenter())?.Slot == i &&
                    (i == 0 || DeploymentHit(i - 1).End.X == DeploymentHit(i).Position.X)),
                $"distinct deployment slots and heroes on a {count}-lane board");
            ClickBox(heroes[0].Box, Lane(true, count - 1).GetCenter());
            yield return 0;
            ClickBox(Lane(true, 0));
            yield return 0;
            Check(CanConfirmDeployment && _draft[count - 1] == heroes[0].Source && _draft[0] == heroes[1].Source,
                "drag to the last lane and click the first");
            other.Submit(deployment!);
            ClickBox(PassButton);
            while ((string?)View["phase"] != "actions" || Busy || !other.CanSubmit) yield return 0;
            yield return 0;
            Check((int)View["slots"]![Seat]![count - 1]! == heroes[0].Source &&
                (int)View["slots"]![Seat]![0]! == heroes[1].Source, "both edge placements reached the server");
            CheckSkillIcons();
            Capture($"room-board-{count}");
            other.Submit(new() { ["t"] = "concede" });
            while (View["winner"] == null || Busy || client.Rooms == null || rival.Rooms == null) yield return 0;
            yield return 0;
            Check(!CanReconnect && client.Board!.Me.Wins == 0 && rival.Board!.Me.Losses == 0, "no rated win or loss");
            Capture("room-result");
            Click(639, 574);
            while (Age < .5f) yield return 0;
            Check(_page == Page.Custom && _roomFields.All(f => f.Input.Visible), "return to room browser");
        }
        foreach (int step in PlayEdges(11)) yield return step;
        IEnumerable<int> JoinRival(bool draft = false, bool capture = false, int slots = 7)
        {
            rival.CreateRoom(draft, MatchSettings.Standard with { Slots = slots });
            while (client.Rooms!.Length == 0 || rival.Pending) yield return 0;
            yield return 0;
            if (capture) Capture("rooms-open");
            Click(1450, 326);
            while (client.Pending || rival.Room!.Guest == null) yield return 0;
            yield return 0;
        }
        for (int slots = 5; slots <= 10; slots++)
        {
            foreach (int step in JoinRival(capture: slots == 5, slots: slots)) yield return step;
            rival.SetReady(true, _decks[1].Cards);
            while (!client.Room!.HostReady || rival.Pending) yield return 0;
            Click(800, 773);
            while (_page != Page.Match || Age < .55f || Busy || !other.CanSubmit) yield return 0;
            Capture($"room-deploy-{slots}");
            foreach (int step in PlayEdges(slots)) yield return step;
        }
        other.Snapshot -= OnRivalView;
        foreach (int step in JoinRival()) yield return step;
        Click(405, 631);
        yield return 0;
        Check(_deckDialog == DeckDialog.Pick && client.Room?.Listing.Host == "云帆", "guest can also switch decks");
        rival.LeaveRoom();
        while (rival.Pending || client.Room != null) yield return 0;
        yield return 0;
        Check(_deckDialog == DeckDialog.None && client.Rooms?.Length == 0 && _notice.Contains("解散"),
            "disbanding closes the guest's deck chooser");
        foreach (int step in JoinRival()) yield return step;
        Click(642, 631);
        yield return 0;
        ClickBox(EditorTowerButton);
        yield return 0;
        ClickBox(DeckTowerRow(5));
        rival.LeaveRoom();
        while (rival.Pending || client.Room != null || Age < .5f) yield return 0;
        yield return 0;
        Check(_page == Page.DeckEditor && DeckChanged && _composition.TowerSkill == "draw",
            "disbanding while the guest edits preserves unsaved changes");
        Capture("room-closed-edit");
        Back();
        yield return 0;
        Check(_deckDialog == DeckDialog.Confirm, "allow the guest to keep the draft after a disband");
        Click(940, 570);
        yield return 0;
        Check(_page == Page.Custom && client.Rooms?.Length == 0, "return to the list when editing ends");
        foreach (int step in JoinRival(draft: true)) yield return step;
        Check(client.Room!.Listing.Draft && At(new(405, 631)) == null, "no constructed deck selector for a draft room");
        Capture("room-draft");
        Back();
        while (client.Pending || rival.Room!.Guest != null) yield return 0;
        yield return 0;
        rival.LeaveRoom();
        Click(127, 73);
        while (rival.Pending) yield return 0;
        _deckIndex = selected;
        yield return 0;
        Check(_page == Page.Modes && _session.Ranked == null && _roomFields.All(f => !f.Input.Visible),
            "back from the custom lobby returns to the mode picker");
        Click(352, 557);
        client = _session.Ranked!;
        while (client.Connecting || client.Pending) yield return 0;
        yield return 0;
        Check(_page == Page.Ranked && client.Rooms == null && client.Board is { Queued: false },
            "network play still opens the ranked lobby");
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
            if (register)
            {
                Check(_registrationName.Visible && _registrationName.Text == original.Name && !original.HasSession(_profiles),
                    "offer to keep the guest name and score");
                Capture("ranked-register");
                Click(541, 610);
                while (_session.Ranked?.Connecting == true) yield return 0;
                yield return 0;
            }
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
            host.Start("host", "mixed", 123, _address.Text, draft: true);
            Check(host.IsListening, "LAN test host");
            Start("join");
            while (_page != Page.Match || !_session.CanSubmit) yield return 0;
            yield return 0;
            int seat = Seat;
            for (int pick = 0; pick < 6; pick++) host.Tick(long.MaxValue);
            while (!CanSetUpDraft || Age < .5f) yield return 0;
            yield return 0;
            Check(View["actionSecondsLeft"] != null, "LAN setup has an action clock");
            Capture("draft-lan-setup");
            var order = _draftOrder.Reverse().ToArray();
            ClickBox(DraftHeroBox(2), DraftHeroBox(0).GetCenter());
            yield return 0;
            ClickBox(DraftTowerRow(3));
            yield return 0;
            Click(800, 780);
            while (CanSetUpDraft) yield return 0;
            yield return 0;
            ClickBox(DraftTowerRow(0));
            Check(_draftOrder.SequenceEqual(order) && _draftTower == "recall" && !HasDeckLists &&
                !_hits.Any(hit => hit.DeckDrag), "locked LAN choices are read-only while waiting");
            Capture("draft-waiting");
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
            Check(Seat == seat && host.CanSubmit && _mode == "join" && !CanSetUpDraft &&
                _draftOrder.SequenceEqual(order) && _draftTower == "recall", "resume the confirmed LAN setup");
            host.Tick(long.MaxValue);
            while (!Deploying) yield return 0;
            yield return 0;
            Check((string?)TowerOption["skill"] == "recall" && DeploymentOrder.Select(id => Face(id).Id)
                .SequenceEqual(order.Take(2)), "the host timeout honors the guest's locked setup");
            host.Tick(long.MaxValue);
            while ((string?)View["phase"] != "actions" || Busy) yield return 0;
            host.Tick(long.MaxValue);
            while (!CanPass || Busy) yield return 0;
            _GuiInput(new InputEventMouseMotion { Position = Vector2.Zero });
            yield return 0;
            Check(_current?.Clock is { Actor: 1, Seat0.Millis: 95_000, Seat0.Shortened: true,
                Seat1.Millis: 150_000, ActionMs: > 59_000 and <= 60_000, GraceMs: > 4000 }, "LAN clock follows the acting seat");
            Capture("battle-clock");
            _GuiInput(new InputEventMouseMotion { Position = BattleClockBox.GetCenter() });
            for (int i = 0; i < 9; i++) yield return 0;
            Capture("battle-clock-help");
            _GuiInput(new InputEventMouseMotion { Position = Vector2.Zero });
            host.Tick(long.MaxValue);
            while ((int?)View["round"] != 2 || Busy) yield return 0;
            host.Tick(long.MaxValue);
            while ((string?)View["phase"] != "actions" || Busy || ClockAge < _current!.Clock!.Value.DelayMs) yield return 0;
            yield return 0;
            Check(_current?.Clock is { Actor: 0, Seat0.Millis: 125_000, Seat1.Millis: 125_000,
                ActionMs: 10_000, GraceMs: 5000 }, "the next round shows the bonus and the shortened clock");
            Capture("battle-clock-short");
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
