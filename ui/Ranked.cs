using Godot;

namespace Prismfront;

public partial class Front
{
    private LineEdit _rankedAddress = null!, _nickname = null!, _email = null!, _otp = null!;
    private RankedProfile? _emailProfile;
    private Page _rankedReturn = Page.Modes;
    private string _challenge = "", _accountLabel = "";
    private long _resendAt;
    private string _profiles = "";
    private float _queuedAt;
    private const int ProfileX = 428, LadderX = 1122;

    private void SetupRanked(string directory)
    {
        _profiles = directory;
        _rankedResume = RankedResume.Load(directory);
        var profile = RankedProfile.Last(directory) ?? RankedProfile.Guest();
        _rankedAddress = TextField(new(195, 315, 466, 55), "服务器地址", 255);
        _nickname = TextField(new(195, 450, 466, 55), "输入昵称", RankedProtocol.MaxName);
        _rankedAddress.Text = profile.Address;
        _nickname.Text = profile.Name;
        _rankedAddress.TextSubmitted += _ => _nickname.GrabFocus();
        _nickname.TextSubmitted += _ =>
        {
            if (_lobbyBeforeSettings != null) SaveLoginSettings();
            else ConnectRanked();
        };
        _nickname.TextChanged += _ => _notice = "";
        _rankedAddress.TextChanged += _ => _notice = "";
        _email = TextField(new(195, 315, 466, 55), "邮箱地址", 254);
        _otp = TextField(new(195, 431, 248, 55), "6 位验证码", 6);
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
    }

    private void UpdateAccountLabel()
    {
        var last = RankedProfile.Last(_profiles);
        UseDeckAccount(last);
        _accountLabel = last == null ? "游客模式    ·    邮箱登录 / 注册" :
            last.HasSession(_profiles) ? $"账号    ·    {last.Name}" : $"游客    ·    {last.Name}    ·    绑定邮箱";
    }

    private void EnterRanked()
    {
        _rankedReturn = _page;
        Go(Page.Ranked);
        // Reuse a successful login, never auto-register a name on a failed attempt.
        if (RankedProfile.Last(_profiles) is { } last && last.Saved(_profiles))
        {
            _rankedAddress.Text = last.Address;
            _nickname.Text = last.Name;
            ConnectRanked();
        }
    }

    private RankedProfile EnteredProfile => new(_rankedAddress.Text.Trim(), _nickname.Text.Trim());

    private bool ValidEmailProfile(RankedProfile profile)
    {
        if (!RankedProtocol.ValidName(profile.Name)) { Notify(RankedProtocol.NameHint); return false; }
        try { profile.EmailEndpoint(); }
        catch (InvalidDataException error) { Notify(error.Message, 6); return false; }
        return true;
    }

    private void BeginEmail()
    {
        var profile = EnteredProfile;
        if (ValidEmailProfile(profile)) ShowEmail(profile);
    }

    private void PositionLoginFields(int center)
    {
        foreach (var field in new[] { _email, _otp, _nickname, _rankedAddress })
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
        _nickname.Visible = _rankedAddress.Visible = false;
        _email.Visible = _otp.Visible = true;
        _email.GrabFocus();
    }

    private void ClearEmail()
    {
        _challenge = _notice = _otp.Text = _email.Text = "";
        _resendAt = 0;
    }

    private void EndEmail()
    {
        _session.Close();
        if (MenuLoginVisible) PositionLoginFields(ProfileX);
        _emailProfile = null;
        ClearEmail();
        _otp.Visible = _email.Visible = false;
        _pressed = null;
        _hits.Clear();
    }

    private int ResendSeconds => (int)Math.Max(0, (_resendAt - System.Environment.TickCount64 + 999) / 1000);

    private void RequestCode()
    {
        if (_emailProfile == null || _session.Ranked?.Connecting == true || ResendSeconds > 0) return;
        if (!ValidEmailProfile(_emailProfile)) return;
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
        try
        {
            _session.NewRankedClient().VerifyCode(_emailProfile, _profiles, _challenge, _otp.Text, (account, created) =>
            {
                EndEmail();
                _rankedAddress.Text = account.Address;
                _nickname.Text = account.Name;
                UpdateAccountLabel();
                if (_page != Page.Home) ConnectRanked();
                Notify(created ? $"已为 {account.Name} 绑定邮箱" : $"已登录 {account.Name}", 5);
            });
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Notify("无法读取本机凭据，请检查文件权限");
        }
        _otp.Text = "";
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
        _session.Ranked!.SignedIn += UseDeckAccount;
        _session.Ranked.MatchExpired += () =>
        {
            SaveRankedResume(null);
            ReturnToLobby();
            Notify("对局已结束，请查看最新战绩", 6);
        };
        _session.Ranked.LoggedOut += guest =>
        {
            _session.Close();
            _nickname.Text = guest.Name;
            UpdateAccountLabel();
            Notify("已退出此设备上的邮箱账号", 5);
        };
    }

    private void ReturnToLobby()
    {
        ClearBoard();
        Go(Page.Ranked);
        _session.Ranked?.Refresh();
    }

    private void RankedLobby()
    {
        var client = _session.Ranked;
        var board = client?.Board;
        bool email = _emailProfile != null;
        _rankedAddress.Visible = _nickname.Visible = !email && board == null && _deckDialog == DeckDialog.None;
        _email.Visible = _otp.Visible = email && _deckDialog == DeckDialog.None;
        Header("网络对战");
        // ENet needs UDP sockets, which the browser cannot open.
        if (!OperatingSystem.IsBrowser() && !email)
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
            if (_emailProfile is { } profile) EmailPanel(profile, connecting);
            else
            {
                Text("排位账号", ProfileX, 211, 33, Ivory);
                Rule(ProfileX, 250, 305);
                Text("服务器地址", ProfileX, 287, 20, Gold);
                Text("玩家昵称", ProfileX, 422, 20, Gold);
                Text("游客可直接进入，绑定邮箱后可跨设备登录", ProfileX, 544, 19, Mist, false);
                Button(new(230, 576, 396, 54), "邮箱登录 / 注册", BeginEmail, enabled: !connecting);
                Button(new(230, 650, 396, 68), connecting ? "正在连接…" : "直接进入", ConnectRanked, true, !connecting, 25);
                if (connecting) Button(new(350, 738, 156, 42), "取消", _session.Close, size: 18);
                else Text(OperatingSystem.IsBrowser() ? $"官方服   {RankedProfile.PublicServer}"
                    : $"本机默认端口 {RankedProtocol.Port}   ·   公网请填写 wss:// 地址", ProfileX, 757, 18, Mist, false);
            }

            Text("出战牌组", LadderX, 211, 33, Ivory);
            Rule(LadderX, 250, 305);
            RankedDeck(LadderX, 431, 176, 622, !connecting);
            Text("双方各用自己的牌组，随机决定首轮先手", LadderX, 702, 20, Ivory, false);
            Text("初始积分 1000   ·   完成首场对战即可上榜", LadderX, 750, 19, Gold, false);
        }
        else
        {
            RankedProfilePanel(client!, board);
            Leaderboard(client!, board);
        }
        if (_notice != "" && _clock < _noticeUntil) Text(_notice, 800, 852, 20, Coral, false, 1350);
        else if (_emailProfile != null)
            Text($"仅在可信服务器上输入验证码    ·    {_emailProfile.Address}", 800, 852, 18, Mist, false, 1350);
        else if (board != null)
            Text($"已连接   ·   {_rankedAddress.Text}      /      双方使用自己的牌组   ·   每次行动限时 30 秒",
                800, 852, 18, Mist, false, 1350);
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

    private void EmailPanel(RankedProfile profile, bool busy)
    {
        Text("邮箱登录 / 注册", ProfileX, 211, 33, Ivory);
        Rule(ProfileX, 250, 305);
        EmailFields(ProfileX, busy);
        if (_challenge != "") Text("验证码已发送，5 分钟内有效", ProfileX, 520, 18, Aqua, false);
        Text($"新邮箱将绑定「{profile.Name}」并保留战绩", ProfileX, 564, 20, Ivory, false, 556);
        Text("已有账号会直接登录，游客战绩单独保留", ProfileX, 602, 19, Mist, false);
        Button(new(230, 650, 396, 68), busy ? "请稍候…" : "验证并进入", VerifyCode, true, !busy && _challenge != "", 25);
        Button(new(338, 738, 180, 42), "返回", EndEmail, size: 18);
    }

    private void RankedDeck(int x, int y, int width, int controlsY, bool enabled)
    {
        var heroes = SelectedHeroes();
        for (int i = 0; i < heroes.Length; i++)
        {
            var box = Center(new(x + (i - 1) * (width + 20), y), new(width, width * 1.4f));
            PaintCard(heroes[i], box);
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
        RankedDeck(ProfileX, 470, 123, 598, !queued && !client.Pending);
        Button(new(230, 650, 396, 68), queued ? "取消匹配" : "开始匹配", () =>
        {
            _notice = "";
            if (queued) client.Cancel();
            else
            {
                _queuedAt = _clock;
                client.Queue(CurrentDeck.Cards, CurrentDeck.TowerSkill);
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
