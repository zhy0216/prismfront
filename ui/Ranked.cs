using Godot;

namespace Prismfront;

public partial class Front
{
    private LineEdit _rankedAddress = null!, _nickname = null!;
    private string _profiles = "";
    private float _queuedAt;
    private const int ProfileX = 428, LadderX = 1122;

    private void SetupRanked(string directory)
    {
        _profiles = directory;
        _rankedResume = RankedResume.Load(directory);
        var profile = RankedProfile.Load(directory);
        _rankedAddress = TextField(new(195, 315, 466, 55), "服务器地址", 255);
        _nickname = TextField(new(195, 450, 466, 55), "输入昵称", RankedProtocol.MaxName);
        _rankedAddress.Text = profile.Address;
        _nickname.Text = profile.Name;
        _rankedAddress.TextSubmitted += _ => _nickname.GrabFocus();
        _nickname.TextSubmitted += _ => ConnectRanked();
        _nickname.TextChanged += _ => _notice = "";
        _rankedAddress.TextChanged += _ => _notice = "";
    }

    private void ConnectRanked()
    {
        if (_session.Ranked is { Connecting: true } or { Connected: true }) return;
        _mode = "ranked";
        _notice = "";
        _hits.Clear();
        var profile = new RankedProfile(_rankedAddress.Text.Trim(), _nickname.Text.Trim());
        var resumeFor = _rankedResume?.Profile == profile ? _rankedResume.Until - DateTimeOffset.UtcNow : TimeSpan.Zero;
        _session.ConnectRanked(profile, _profiles, resumeFor);
        _session.Ranked!.MatchExpired += () =>
        {
            SaveRankedResume(null);
            ReturnToLobby();
            Notify("对局已结束，请查看最新战绩", 6);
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
        _rankedAddress.Visible = _nickname.Visible = board == null && _deckDialog == DeckDialog.None;
        Header("网络对战");
        // ENet needs UDP sockets, which the browser cannot open.
        if (!OperatingSystem.IsBrowser())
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
            Text("排位对战", ProfileX, 211, 33, Ivory);
            Rule(ProfileX, 250, 305);
            Text("服务器地址", ProfileX, 287, 20, Gold);
            Text("玩家昵称", ProfileX, 422, 20, Gold);
            Text("首次登录会将昵称和战绩绑定到本机", ProfileX, 552, 20, Mist, false);
            Text("同一服务器上，使用原昵称即可继续游戏", ProfileX, 588, 18, Mist, false);
            Button(new(230, 650, 396, 68), connecting ? "正在连接…" : "连接服务器",
                ConnectRanked, true, !connecting, 25);
            if (connecting) Button(new(350, 738, 156, 42), "取消", _session.Close, size: 18);
            else Text(OperatingSystem.IsBrowser() ? $"官方服   {RankedProfile.PublicServer}"
                : $"本机默认端口 {RankedProtocol.Port}   ·   公网请填写 wss:// 地址", ProfileX, 757, 18, Mist, false);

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
        else if (board != null)
            Text($"已连接   ·   {_rankedAddress.Text}      /      双方使用自己的牌组   ·   每次行动限时 30 秒",
                800, 852, 18, Mist, false, 1350);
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
        Text(me.Name, ProfileX, 213, 32, Ivory, width: 483);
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
        else Button(new(338, 738, 180, 42), "断开连接", _session.Close, enabled: !client.Pending, size: 18);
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
