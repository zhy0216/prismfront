using Godot;

namespace Prismfront;

public partial class Front
{
    private LineEdit _rankedAddress = null!, _nickname = null!, _email = null!, _otp = null!, _registrationName = null!;
    private RankedProfile? _emailProfile, _menuGuest, _cloudProfile;
    private Page _rankedReturn = Page.Modes;
    private string _challenge = "", _registration = "", _accountLabel = "";
    private long _resendAt;
    private string _profiles = "";
    private float _queuedAt;
    private const int ProfileX = 428, LadderX = 1122;
    private static readonly MatchRules RankedRules = new();

    private void SetupRanked(string directory)
    {
        _profiles = directory;
        _rankedResume = RankedResume.Load(directory);
        SetupRoomFields();
        var profile = SavedProfile ?? RankedProfile.Guest();
        _rankedAddress = TextField(new(195, 315, 466, 55), "服务器地址", 255);
        _nickname = TextField(new(195, 450, 466, 55), "输入昵称", RankedProtocol.MaxName);
        SelectProfile(profile);
        _rankedAddress.TextSubmitted += _ =>
        {
            if (_addressBeforeSettings != null) SaveLoginSettings();
            else _nickname.GrabFocus();
        };
        _nickname.TextSubmitted += _ => ConnectRanked();
        _nickname.TextChanged += _ => _notice = "";
        _rankedAddress.TextChanged += _ => _notice = "";
        _email = TextField(new(195, 315, 466, 55), "邮箱地址", 254);
        _otp = TextField(new(195, 431, 248, 55), "6 位验证码", 6);
        _registrationName = TextField(new(195, 351, 466, 55), "输入玩家昵称", RankedProtocol.MaxName);
        _registrationName.TextSubmitted += _ => RegisterAccount();
        _registrationName.TextChanged += _ => _notice = "";
        _otp.Secret = true;
        _otp.SecretCharacter = "*";
        _email.VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.EmailAddress;
        _otp.VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Number;
        _email.TextSubmitted += _ => RequestCode();
        _otp.TextSubmitted += _ => VerifyCode();
        _email.TextChanged += _ =>
        {
            _challenge = _notice = _otp.Text = "";
            _resendAt = 0;
        };
        UpdateAccountLabel();
        if (_cloudProfile == null) UseStoryAccount();
    }

    private RankedProfile? SavedProfile =>
        RankedProfile.Last(_profiles) is { } last && last.Saved(_profiles) ? last : null;

    private void UseCloudAccount(RankedProfile? profile)
    {
        if (profile?.HasSession(_profiles) != true) profile = null;
        if (_cloudProfile == profile) return;
        _cloudProfile = profile;
        UseDeckAccount(profile);
        UseStoryAccount();
    }

    private static RankedClient NewSyncClient(Action<string> failed)
    {
        var client = new RankedClient("连接已断开，将自动重试");
        client.Received += packet => failed(RankedProtocol.Text(packet["status"]) ?? "同步失败，将自动重试");
        return client;
    }

    private void UpdateAccountLabel()
    {
        var last = SavedProfile;
        UseCloudAccount(last);
        _accountLabel = last == null ? "游客模式    ·    邮箱登录 / 注册" :
            last.HasSession(_profiles) ? $"账号    ·    {last.Name}" : $"游客    ·    {last.Name}    ·    绑定邮箱";
    }

    private void EnterLobby(Page page)
    {
        if (page == Page.Custom) _roomPage = 0;
        else _rankedReturn = _page;
        Go(page);
        // Only reuse saved credentials or the guest explicitly chosen at startup.
        // Never auto-register a nickname left in the fields after a failed attempt.
        var profile = _menuGuest ?? SavedProfile;
        if (profile == null) return;
        SelectProfile(profile);
        _menuGuest = null;
        ConnectRanked();
    }

    private bool ShowLobbyFields => _emailProfile == null && _deckDialog == DeckDialog.None &&
        _session.Ranked is not ({ Connecting: true } or { Connected: true });

    private void SelectProfile(RankedProfile profile)
    {
        _rankedAddress.Text = profile.Address;
        _nickname.Text = profile.Name;
    }

    private RankedProfile EnteredProfile => new(_rankedAddress.Text.Trim(), _nickname.Text.Trim());

    private bool ValidEmailServer(RankedProfile profile)
    {
        try { profile.EmailEndpoint(); }
        catch (InvalidDataException error) { Notify(error.Message, 6); return false; }
        return true;
    }

    private void BeginEmail()
    {
        var profile = EnteredProfile;
        if (ValidEmailServer(profile)) ShowEmail(profile);
    }

    private void PositionLoginFields(int center)
    {
        foreach (var field in new[] { _email, _otp, _registrationName, _rankedAddress })
            field.Position = new(center - _email.Size.X / 2, field.Position.Y);
    }

    private void ShowEmail(RankedProfile profile)
    {
        _session.Close();
        _hits.Clear();
        _pressed = null;
        _notice = "";
        _emailProfile = profile;
        if (MenuLoginVisible) PositionLoginFields(800);
        _registrationName.Visible = _nickname.Visible = _rankedAddress.Visible = false;
        _email.Visible = _otp.Visible = true;
        _email.GrabFocus();
    }

    private void ClearEmail()
    {
        _registration = _challenge = _notice = _registrationName.Text = _otp.Text = _email.Text = "";
        _resendAt = 0;
    }

    private void EndEmail()
    {
        _session.Close();
        if (MenuLoginVisible) PositionLoginFields(ProfileX);
        _emailProfile = null;
        ClearEmail();
        _registrationName.Visible = _otp.Visible = _email.Visible = false;
        _pressed = null;
        _hits.Clear();
    }

    private int ResendSeconds => (int)Math.Max(0, (_resendAt - System.Environment.TickCount64 + 999) / 1000);

    private void RequestCode()
    {
        if (_emailProfile == null || _session.Ranked?.Connecting == true || ResendSeconds > 0) return;
        if (!ValidEmailServer(_emailProfile)) return;
        string email = _email.Text.Trim();
        if (email.Length == 0) { Notify("请填写邮箱地址"); return; }
        _notice = "";
        _session.NewRankedClient().SendCode(_emailProfile, email, challenge =>
        {
            _challenge = challenge;
            _resendAt = System.Environment.TickCount64 + 60000;
            _otp.Text = "";
            _otp.Editable = true;
            _otp.GrabFocus();
        });
    }

    private void VerifyCode()
    {
        if (_emailProfile == null || _session.Ranked?.Connecting == true || _challenge == "") return;
        if (_otp.Text.Length != 6 || !_otp.Text.All(char.IsAsciiDigit)) { Notify("请输入 6 位数字验证码"); return; }
        _notice = "";
        _session.NewRankedClient().VerifyCode(_emailProfile, _profiles, _challenge, _otp.Text, SignedIn, ChooseName);
        _otp.Text = "";
    }

    private void ChooseName(string ticket, string? error)
    {
        if (_registration == "") _registrationName.Text = _emailProfile!.Name;
        _registration = ticket;
        _challenge = "";
        _hits.Clear();
        _pressed = null;
        _email.Visible = _otp.Visible = false;
        _registrationName.Visible = _registrationName.Editable = true;
        _registrationName.GrabFocus();
        _registrationName.SelectAll();
        if (error != null) Notify(error, 90);
    }

    private void BackToEmail()
    {
        _registration = _registrationName.Text = "";
        ShowEmail(_emailProfile!);
    }

    private void RegisterAccount()
    {
        if (_emailProfile == null || _session.Ranked?.Connecting == true || _registration == "") return;
        var profile = _emailProfile with { Name = _registrationName.Text.Trim() };
        if (!RankedProtocol.ValidName(profile.Name))
        {
            Notify(profile.Name == "" ? "请填写玩家昵称" : RankedProtocol.NameHint, 6);
            _registrationName.GrabFocus();
            return;
        }
        _notice = "";
        try
        {
            _session.NewRankedClient().Register(profile, _profiles, _registration, SignedIn, ChooseName);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Notify("无法读取本机凭据，请检查文件权限");
        }
    }

    private void SignedIn(RankedProfile account, bool created)
    {
        EndEmail();
        _menuGuest = null;
        SelectProfile(account);
        UpdateAccountLabel();
        if (_page != Page.Home) ConnectRanked();
        Notify(created ? $"已为 {account.Name} 绑定邮箱" : $"已登录 {account.Name}", 5);
    }

    private void ConnectRanked()
    {
        if (_session.Ranked is { Connecting: true } or { Connected: true }) return;
        _mode = "ranked";
        _notice = "";
        _hits.Clear();
        var profile = EnteredProfile;
        var resumeFor = _rankedResume?.Profile == profile ? _rankedResume.Until - DateTimeOffset.UtcNow : TimeSpan.Zero;
        _session.ConnectRanked(profile, _profiles, resumeFor);
        var client = _session.Ranked!;
        _rankedAddress.Visible = _nickname.Visible = ShowLobbyFields;
        client.SignedIn += account =>
        {
            UseCloudAccount(account);
            if (_page == Page.Custom && client.Board?.RoomsEnabled == true) client.ListRooms();
        };
        client.RoomMembershipChanged += () =>
        {
            if (_page != Page.Custom) return;
            _pressed = null;
            _hits.Clear();
            if (client.Rooms == null)
            {
                HideRoomFields();
                _notice = "";
            }
            if (client.Room == null && _deckDialog == DeckDialog.Pick) CancelDeckDialog();
        };
        client.MatchExpired += () =>
        {
            bool custom = _rankedResume?.Custom == true;
            SaveRankedResume(null);
            ClearBoard();
            Go(custom ? Page.Custom : Page.Ranked);
            if (custom && client.Board?.RoomsEnabled == true) client.ListRooms();
            Notify(custom ? "自定义对局已结束" : "对局已结束，请查看最新战绩", 6);
        };
        client.LoggedOut += guest =>
        {
            _session.Close();
            _nickname.Text = guest.Name;
            UpdateAccountLabel();
            Notify("已退出此设备上的邮箱账号", 5);
        };
    }

    private void ReturnToLobby()
    {
        bool custom = _customInfo != null;
        ClearBoard();
        Go(custom ? Page.Custom : Page.Ranked);
        if (!custom) _session.Ranked?.Refresh();
    }

    private void MultiplayerLobby()
    {
        var client = _session.Ranked;
        var board = client?.Board;
        bool custom = _page == Page.Custom;
        bool email = _emailProfile != null;
        _rankedAddress.Visible = _nickname.Visible = ShowLobbyFields;
        _email.Visible = _otp.Visible = email && _registration == "" && _deckDialog == DeckDialog.None;
        _registrationName.Visible = _registration != "" && _deckDialog == DeckDialog.None;
        if (custom && client?.Connected == true)
        {
            if (client.Room is { } room) DrawRoom(client, room);
            else DrawRoomLobby(client);
            return;
        }
        Header(custom ? "自定义对战" : "网络对战");
        if (board?.Queued == true)
            Text(board.Draft ? "轮抽匹配中" : "构筑匹配中", 451, 73, 22, Aqua);
        else if (!email && client?.Pending != true)
            FormatButtons(451, 73);
        // ENet needs UDP sockets, which the browser cannot open.
        if (!OperatingSystem.IsBrowser() && !email && !custom)
            Button(new(1342, 48, 194, 51), "局域网房间   ›", () =>
            {
                _session.Close();
                Go(Page.Online);
            }, enabled: board?.Queued != true && client?.Pending != true, size: 20);
        Panel(new(117, 151, 622, 657), Alpha(Ink, .94f), Gold, 22);
        Panel(new(775, 151, 694, 657), Alpha(Ink, .94f), Gold, 22);
        if (board == null)
        {
            bool connecting = client?.Connecting == true;
            _rankedAddress.Editable = _nickname.Editable = !connecting;
            if (_registration != "") RegistrationPanel(ProfileX, connecting);
            else if (email) EmailPanel(connecting);
            else if (connecting)
            {
                Text("正在连接…", ProfileX, 367, 33, Ivory);
                Rule(ProfileX, 412, 305);
                Text(client!.Profile.Name, ProfileX, 465, 25, Aqua, false, 530);
                Text(client.Profile.Address, ProfileX, 511, 18, Mist, false, 530);
                Button(new(338, 608, 180, 54), "取消连接", _session.Close, size: 20);
            }
            else
            {
                Text("对战账号", ProfileX, 211, 33, Ivory);
                Rule(ProfileX, 250, 305);
                Text("服务器地址", ProfileX, 287, 20, Gold);
                Text("玩家昵称", ProfileX, 422, 20, Gold);
                Text("游客可直接进入，绑定邮箱后可跨设备登录", ProfileX, 544, 19, Mist, false);
                Button(new(230, 576, 396, 54), "邮箱登录 / 注册", BeginEmail);
                Button(new(230, 650, 396, 68), "直接进入", ConnectRanked, true, size: 25);
                Text(OperatingSystem.IsBrowser() ? $"官方服   {RankedProfile.PublicServer}"
                    : $"本机默认端口 {RankedProtocol.Port}   ·   公网请填写 wss:// 地址", ProfileX, 757, 18, Mist, false);
            }

            Text(_draftMode ? "英雄轮抽" : "出战牌组", LadderX, 211, 33, Ivory);
            Rule(LadderX, 250, 305);
            if (_draftMode)
            {
                DraftIntro(LadderX, 397, 1);
                Text("随机决定谁先选，第一位选将的玩家先手", LadderX, 648, 20, Ivory, false);
                Text("每位英雄随机带入 10 张专属卡，共 30 张", LadderX, 697, 19, Mist, false);
            }
            else
            {
                RankedDeck(LadderX, 431, 176, 622, !connecting);
                Text("双方各用自己的牌组，随机决定首轮先手", LadderX, 702, 20, Ivory, false);
            }
            Text(custom ? "进入后可创建或加入房间，不计排位分" : "进入后可参加排位匹配、查看积分榜", LadderX, 750, 19, Gold, false);
        }
        else
        {
            RankedProfilePanel(client!, board);
            Leaderboard(client!, board);
        }
        if (_registration != "") return;
        if (_notice != "" && _clock < _noticeUntil) Text(_notice, 800, 852, 20, Coral, false, 1350);
        else if (_emailProfile != null)
            Text($"仅在可信服务器上输入验证码    ·    {_emailProfile.Address}", 800, 852, 18, Mist, false, 1350);
        else if (board != null)
            Text($"已连接   ·   {_rankedAddress.Text}      /      {(_draftMode ? "轮抽选将" : "自选牌组")}   ·   " +
                $"每人 {RankedRules.InitialBankSeconds / 60}:{RankedRules.InitialBankSeconds % 60:00}，每回合 +{RankedRules.RoundBonusSeconds} 秒   ·   " +
                $"每次行动 {RankedRules.ActionSeconds} 秒，前 {RankedRules.ActionGraceSeconds} 秒不扣时",
                800, 852, 18, Mist, false, 1350);
    }

    private void DraftIntro(int x, int y, float scale)
    {
        for (int i = 0; i < Factions.Length; i++)
        {
            var hue = Card.FactionTint(Factions[i]);
            var p = new Vector2(x + (i - 1) * 168 * scale, y);
            var box = Center(p, new Vector2(135, 178) * scale);
            Glow(p, 245 * scale, 236 * scale, Alpha(hue, .18f));
            Panel(box, hue.Darkened(.85f), hue, 12);
            Panel(box.Grow(-5), default, Alpha(hue, .32f), 9);
            Diamond(p - Vector2.Down * 19 * scale, 38 * scale, Ink, hue, 1.18f, .1f);
            Text("?", p.X, p.Y - 19 * scale, (int)(42 * scale), hue);
            Text(FactionNames[i], p.X, p.Y + 54 * scale, 19, hue);
        }
        Text("每轮双方各选 1 位，首选后补上同色英雄", x, y + 128 * scale, 21, Ivory, false);
        Text("三轮选将后决定部署顺序和塔技能", x, y + 128 * scale + 39, 19, Mist, false);
    }

    private void EmailFields(int x, bool busy)
    {
        _email.Editable = !busy;
        _otp.Editable = !busy && _challenge != "";
        Text("邮箱地址", x, 287, 20, Gold);
        Text("一次性验证码", x, 405, 20, Gold);
        int left = ResendSeconds;
        Button(new(x + 31, 431, 202, 55), left > 0 ? $"{left} 秒后重发" : _challenge == "" ? "获取验证码" : "重新发送",
            RequestCode, primary: _challenge == "", enabled: !busy && left == 0, size: 20);
    }

    private void EmailPanel(bool busy)
    {
        Text("邮箱登录 / 注册", ProfileX, 211, 33, Ivory);
        Rule(ProfileX, 250, 305);
        EmailFields(ProfileX, busy);
        if (_challenge != "") Text("验证码已发送，5 分钟内有效", ProfileX, 520, 18, Aqua, false);
        Text("新邮箱验证后设置昵称，已有账号直接登录", ProfileX, 564, 20, Ivory, false, 556);
        Text("使用本机游客昵称可保留积分和战绩", ProfileX, 602, 19, Mist, false);
        Button(new(230, 650, 396, 68), busy ? "请稍候…" : "验证邮箱", VerifyCode, true, !busy && _challenge != "", 25);
        Button(new(338, 738, 180, 42), "返回", EndEmail, size: 18);
    }

    private void RegistrationPanel(int x, bool busy)
    {
        var profile = _emailProfile!;
        bool notice = _notice != "" && _clock < _noticeUntil;
        _registrationName.Editable = !busy;
        Text("设置玩家昵称", x, 211, 33, Ivory);
        Text($"已验证   ·   {_email.Text.Trim()}", x, 263, 19, Aqua, false, 500);
        Text("昵称会出现在对战和积分榜中", x, 320, 20, Gold);
        Text(RankedProtocol.NameHint, x, 443, 18, notice && _notice == RankedProtocol.NameHint ? Coral : Mist, false, 555);
        Text("本服昵称不能重复，英文字母大小写视为相同", x, 478, 18, Mist, false);
        if (notice && _notice != RankedProtocol.NameHint) Text(_notice, x, 536, 19, Coral, false, 555);
        else if (profile.Name != "")
            Text(profile.Name.Equals(_registrationName.Text.Trim(), StringComparison.OrdinalIgnoreCase)
                ? "使用本机游客昵称可保留积分和战绩" : "使用新昵称会创建独立账号，原游客战绩单独保留",
                x, 536, 19, Ivory, false, 555);
        Button(new(x - 233, 579, 214, 62), "返回", BackToEmail, enabled: !busy);
        Button(new(x - 3, 579, 236, 62), busy ? "请稍候…" : "完成注册", RegisterAccount, true, !busy);
        Rule(x, 674, 462);
        Text(profile.Address, x, 714, 18, Mist, false, 510);
    }

    private void RankedDeck(int x, int y, int width, int controlsY, bool enabled, bool edit = false)
    {
        var heroes = SelectedHeroes();
        for (int i = 0; i < heroes.Length; i++)
        {
            var box = Center(new(x + (i - 1) * (width + 20), y), new(width, width * 1.4f));
            PaintCard(heroes[i], box);
        }
        if (edit)
        {
            Button(new(x + 180, controlsY - 22, 112, 44), "编辑牌组", () => EditDeck(CurrentDeck),
                enabled: enabled, size: 19);
            x -= 64;
        }
        Button(new(x - 230, controlsY - 22, 52, 44), "‹", () => CycleDeck(-1), enabled: enabled, size: 30);
        Button(new(x - 163, controlsY - 22, 326, 44), $"{CurrentDeck.Name} · {TowerInfo(CurrentDeck.TowerSkill).Name} · 更换牌组", () => PickDeck(),
            enabled: enabled, size: 21);
        Button(new(x + 178, controlsY - 22, 52, 44), "›", () => CycleDeck(1), enabled: enabled, size: 30);
    }

    private static string RankText(Standing player) => player.Rank == 0 ? "暂未上榜" : $"第 {player.Rank} 名";
    private static string Stats(Standing player) => $"{player.Wins} 胜   {player.Losses} 负   {player.Draws} 平";

    private void RankedProfilePanel(RankedClient client, Ranking board)
    {
        var me = board.Me;
        bool queued = board.Queued;
        Text((board.EmailBound ? "账号" : "游客") + "  ·  " + me.Name, ProfileX, 213, 30, Ivory, width: 530);
        Rule(ProfileX, 255, 308);
        Text($"积分  {me.Rating}     ·     {RankText(me)}", ProfileX, 300, 25, Gold);
        Text(Stats(me), ProfileX, 343, 20, Mist, false);
        if (_draftMode) DraftIntro(ProfileX, 451, .77f);
        else RankedDeck(ProfileX, 470, 123, 598, !queued && !client.Pending);
        Button(new(230, 650, 396, 68), queued ? "取消匹配" : _draftMode ? "开始轮抽匹配" : "开始匹配", () =>
        {
            _notice = "";
            if (queued) client.Cancel();
            else
            {
                _queuedAt = _clock;
                if (_draftMode) client.QueueDraft();
                else client.Queue(CurrentDeck.Cards, CurrentDeck.TowerSkill);
            }
        }, !queued, !client.Pending, 25);
        if (queued)
        {
            int seconds = (int)(_clock - _queuedAt);
            Spark(new(ProfileX - 132, 758), 8 + 3 * Mathf.Sin(_clock * 4), Aqua);
            Text($"正在寻找对手     {seconds / 60:00}:{seconds % 60:00}", ProfileX, 758, 20, Aqua, false);
        }
        else
        {
            Button(new(230, 738, 188, 42), board.EmailBound ? "退出账号" : "绑定邮箱 / 登录",
                board.EmailBound ? client.Logout : BeginEmail, enabled: !client.Pending, size: 18);
            Button(new(438, 738, 188, 42), "断开连接", _session.Close, enabled: !client.Pending, size: 18);
        }
    }

    private void Leaderboard(RankedClient client, Ranking board)
    {
        Text("积分榜", LadderX, 211, 33, Ivory);
        Button(new(1320, 190, 110, 43), "刷新", client.Refresh, enabled: !client.Pending, size: 18);
        Rule(LadderX, 250, 305);
        Text("名次", 855, 290, 19, Gold);
        Text("玩家", 1018, 290, 19, Gold);
        Text("积分", 1186, 290, 19, Gold);
        Text("战绩", 1342, 290, 19, Gold);
        if (board.Top.Length == 0)
        {
            Spark(new(LadderX, 445), 16, Gold);
            Text("还没有人上榜", LadderX, 509, 26, Ivory);
            Text("赢下第一场对决，争夺榜首", LadderX, 552, 19, Mist, false);
        }
        foreach (var row in board.Top.Take(RankedProtocol.TopCount))
        {
            int y = 336 + (row.Rank - 1) * 44;
            bool mine = row.Name == board.Me.Name;
            if (mine) Panel(new(801, y - 20, 642, 40), Alpha(Aqua, .12f), Alpha(Aqua, .48f), 8);
            else if (row.Rank % 2 == 1) Panel(new(801, y - 20, 642, 40), Alpha(Mist, .055f), default, 6);
            if (row.Rank <= 3) Diamond(new(855, y), 17, Gold.Darkened(.67f), Gold);
            Text(row.Rank.ToString(), 855, y, 19, row.Rank <= 3 ? Ivory : Mist);
            Text(row.Name, 1018, y, 20, mine ? Aqua : Ivory, false, 224);
            Text(row.Rating.ToString(), 1186, y, 21, mine ? Aqua : Gold);
            Text(Stats(row), 1342, y, 17, mine ? Aqua : Mist, false, 182);
        }
        Text($"本服前 {RankedProtocol.TopCount} 名   ·   同分按胜场排序", LadderX, 775, 17, Mist, false);
    }
}
