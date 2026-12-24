using Godot;

namespace Prismfront;

public partial class Front
{
    private const int RoomsPerPage = 6, SettingsX = 332, RoomsX = 1086;
    private int _roomPage;
    private int _roomSlots = MatchSettings.Standard.Slots;
    private sealed record RoomField(string Label, RoomLimit Limit, int Default, int Step, LineEdit Input)
    {
        public int Value => int.TryParse(Input.Text, System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out int n) ? n : -1;
    }
    private readonly List<RoomField> _roomFields = [];

    private void SetupRoomFields()
    {
        var defaults = MatchSettings.Standard;
        void Add(string label, RoomLimit limit, int value, int step)
        {
            var input = TextField(new(391, 302 + 61 * _roomFields.Count, 98, 46), "", 5);
            input.VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Number;
            input.Text = value.ToString();
            input.TextChanged += _ => _notice = "";
            input.TextSubmitted += _ => input.ReleaseFocus();
            _roomFields.Add(new(label, limit, value, step, input));
        }
        Add("基地血量", RoomLimits.Health, defaults.BaseHp, 5);
        Add("每人初始时间", RoomLimits.Bank, defaults.InitialBankSeconds, 30);
        Add("每回合加时", RoomLimits.Bonus, defaults.RoundBonusSeconds, 5);
        Add("单次行动上限", RoomLimits.Action, defaults.ActionSeconds, 5);
        Add("准备阶段时限", RoomLimits.Preparation, defaults.PreparationSeconds, 5);
    }

    private void HideRoomFields()
    {
        foreach (var field in _roomFields) field.Input.Visible = false;
    }

    private void CreateCustomRoom(RankedClient client)
    {
        foreach (var field in _roomFields)
        {
            if (field.Limit.Allows(field.Value)) continue;
            Notify($"{field.Label}请填写 {field.Limit.Min} 至 {field.Limit.Max} 的整数", 5);
            field.Input.GrabFocus();
            field.Input.SelectAll();
            return;
        }
        _notice = "";
        client.CreateRoom(_draftMode, new(_roomFields[0].Value, _roomFields[1].Value, _roomFields[2].Value,
            _roomFields[3].Value, _roomFields[4].Value, client.Board!.VariableSlots ? _roomSlots : MatchSettings.Standard.Slots));
    }

    private static Rect2 RoomSlotButton(int slots) => new(226 + (slots - RoomLimits.Slots.Min) * 50, 610, 44, 44);

    private void DrawRoomSettings(RankedClient client)
    {
        bool enabled = !client.Pending;
        Panel(new(57, 143, 550, 667), Alpha(Ink, .95f), Gold, 22);
        Text("房间设置", SettingsX, 191, 30, Ivory);
        Button(new(463, 170, 114, 40), "恢复默认", () =>
        {
            foreach (var field in _roomFields) field.Input.Text = field.Default.ToString();
            _roomSlots = MatchSettings.Standard.Slots;
            _notice = "";
        }, enabled: enabled, size: 17);
        FormatButtons(SettingsX, 255, enabled);
        foreach (var field in _roomFields)
        {
            field.Input.Visible = true;
            field.Input.Editable = enabled;
            float y = field.Input.Position.Y + 23;
            string unit = field == _roomFields[0] ? "点" : "秒";
            Text(field.Label, 199, y - 10, 21, Ivory);
            Text($"{field.Limit.Min} 至 {field.Limit.Max} {unit}", 199, y + 16, 16, Mist, false);
            void Adjust(int delta)
            {
                int from = field.Value < 0 ? field.Default : field.Value;
                field.Input.Text = Math.Clamp(from + delta, field.Limit.Min, field.Limit.Max).ToString();
                _notice = "";
            }
            Button(new(326, y - 23, 51, 46), "−", () => Adjust(-field.Step), enabled: enabled, size: 26);
            Button(new(503, y - 23, 51, 46), "+", () => Adjust(field.Step), enabled: enabled, size: 26);
        }
        Text("每方格数", 155, 631, 21, Ivory);
        if (client.Board!.VariableSlots)
        {
            for (int n = RoomLimits.Slots.Min; n <= RoomLimits.Slots.Max; n++)
            {
                int slots = n;
                Button(RoomSlotButton(slots), slots.ToString(), () => _roomSlots = slots, slots == _roomSlots, enabled, 19);
            }
        }
        else Text($"当前服务器仅支持 {MatchSettings.Standard.Slots} 格", 398, 631, 19, Mist, false);
        Text("开局后，选将、备战和部署分别计时。房间内等待不限时", SettingsX, 683, 17, Mist, false, 504);
        Button(new(109, 712, 446, 66), "创建房间", () => CreateCustomRoom(client), true, enabled, 27);
    }

    private static string RoomTime(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

    private void DrawRoomLobby(RankedClient client)
    {
        Header("房间大厅");
        Text("自定义对战   ·   不计排位分", 398, 73, 20, Aqua, false);
        Text($"玩家   ·   {client.Board?.Me.Name ?? client.Profile.Name}", 1170, 73, 21, Ivory, false, 360);
        Button(new(1370, 48, 170, 51), "断开连接", _session.Close, enabled: !client.Pending, size: 20);
        if (client.Rooms is not { } rooms)
        {
            Text(client.Board?.RoomsEnabled == false ? "当前服务器不支持自定义对战，请断开连接后更换服务器" : "正在加载房间列表…",
                800, 450, 23, Ivory, false);
            return;
        }
        DrawRoomSettings(client);

        Panel(new(632, 143, 908, 667), Alpha(Ink, .95f), Gold, 22);
        Text($"公开房间   ·   {rooms.Length}", RoomsX, 191, 30, Ivory);
        Button(new(1389, 169, 118, 44), "刷新", client.ListRooms, enabled: !client.Pending, size: 19);
        Rule(RoomsX, 229, 410);

        int pages = Math.Max(1, (rooms.Length + RoomsPerPage - 1) / RoomsPerPage);
        _roomPage = Math.Clamp(_roomPage, 0, pages - 1);
        if (rooms.Length == 0)
        {
            Glow(new(RoomsX, 419), 382, 325, Alpha(Aqua, .15f));
            PrismCrest(new(RoomsX, 416), 142);
            Text("还没有公开房间", RoomsX, 538, 27, Ivory);
            Text("在左侧设置规则，创建房间等待对手加入", RoomsX, 589, 20, Mist, false);
        }
        else
        {
            void Heading(string text, int x) => Text(text, x, 268, 18, Gold);
            Heading("房主", 750);
            Heading("模式", 879);
            Heading("格数", 937);
            Heading("血量", 995);
            Heading("每人时间", 1077);
            Heading("每回合", 1171);
            Heading("行动", 1258);
            Heading("准备", 1342);
            int row = 0;
            foreach (var room in rooms.Skip(_roomPage * RoomsPerPage).Take(RoomsPerPage))
            {
                int y = 327 + row++ * 74;
                var rules = room.Settings;
                var box = new Rect2(654, y - 33, 864, 66);
                bool hover = !room.Full && box.HasPoint(_pointer);
                Color hue = room.Draft ? Gold : Aqua;
                Panel(box, Alpha(hover ? hue : Mist, hover ? .12f : .055f), hover ? Alpha(hue, .4f) : default, 8);
                Text(room.Host, 750, y - 12, 20, Ivory, false, 180);
                Text($"#{room.Id}   ·   {(room.Full ? 2 : 1)} / 2 人", 750, y + 14, 16, Mist, false, 180);
                Text(room.Draft ? "轮抽" : "构筑", 879, y, 20, hue);
                Text(rules.Slots.ToString(), 937, y, 22, Ivory);
                Text(rules.BaseHp.ToString(), 995, y, 22, Ivory);
                Text(RoomTime(rules.InitialBankSeconds), 1077, y, 21, Ivory, false);
                Text($"+{rules.RoundBonusSeconds} 秒", 1171, y, 18, Mist, false);
                Text($"{rules.ActionSeconds} 秒", 1258, y, 18, Ivory, false);
                Text($"{rules.PreparationSeconds} 秒", 1342, y, 18, Ivory, false);
                if (room.Full) Text("备战中", 1451, y, 19, Mist);
                else Button(new(1397, y - 23, 108, 46), "加入", () => client.JoinRoom(room.Id),
                    true, !client.Pending, 21);
            }
            if (pages > 1)
            {
                Button(new(725, 735, 133, 46), "上一页", () => _roomPage--, enabled: _roomPage > 0, size: 19);
                Text($"{_roomPage + 1}  /  {pages}", RoomsX, 758, 21, Ivory, false);
                Button(new(1314, 735, 133, 46), "下一页", () => _roomPage++, enabled: _roomPage + 1 < pages, size: 19);
            }
            else Text("房间列表自动更新", RoomsX, 758, 18, Mist, false);
        }
        RoomHint("构筑房间内可更换或编辑牌组，双方准备后自动开始");
    }

    private void RoomHint(string hint)
    {
        if (_clock < _noticeUntil && _notice != "") Text(_notice, 800, 853, 20, Gold, false, 1350);
        else Text(hint, 800, 853, 19, Mist, false, 1350);
    }

    private void RoomEditorStatus(RankedClient client)
    {
        if (client.Room is not { } room)
        {
            Text(client.Connected ? "房间已解散，仍可保存牌组" : "连接已断开，仍可保存牌组", 404, 73, 19, Gold, false);
            return;
        }
        bool rivalReady = client.Board!.Me.Name == room.Listing.Host ? room.GuestReady : room.HostReady;
        string status = room.Guest == null ? "等待对手加入" : rivalReady ? "对手已准备" : "对手未准备";
        Text($"房间 #{room.Listing.Id}   ·   {status}", 404, 73, 19, Aqua, false, 370);
    }

    private void DrawRoom(RankedClient client, RoomState state)
    {
        var room = state.Listing;
        var rules = room.Settings;
        string me = client.Board!.Me.Name;
        bool host = me == room.Host, ready = state.Ready(me);
        string? opponent = host ? state.Guest : room.Host;
        bool rivalReady = host ? state.GuestReady : state.HostReady;
        Button(new(57, 48, 186, 51), host ? "‹  解散房间" : "‹  离开房间", Back, enabled: !client.Pending, size: 20);
        Text($"{(room.Draft ? "轮抽" : "构筑")}房间   #{room.Id}", 800, 64, 37, Ivory);
        Rule(800, 108, 390);
        Text("自定义对战   ·   不计排位分", 1375, 73, 19, Aqua, false);
        Text($"每方 {rules.Slots} 格     ·     基地 {rules.BaseHp} 血     ·     每人 {RoomTime(rules.InitialBankSeconds)}     ·     每回合 +{rules.RoundBonusSeconds} 秒" +
            $"     ·     行动 {rules.ActionSeconds} 秒     ·     {(room.Draft ? "选将与部署" : "部署")} {rules.PreparationSeconds} 秒",
            800, 154, 22, Gold, false, 1290);

        void SeatPanel(int x, string? name, bool mine, bool locked)
        {
            Color tint = mine ? Aqua : Gold;
            var box = new Rect2(x - 319, 205, 638, 499);
            Panel(box, Alpha(Ink, .94f), locked ? Aqua : Alpha(tint, .8f), 25, 1.5f);
            Panel(box.Grow(-6), default, Alpha(tint, .27f), 22);
            Glow(new(x, 421), 652, 488, Alpha(tint, locked ? .15f : .07f));
            if (name == null)
            {
                PrismCrest(new(x, 380), 154);
                Spark(new(x - 133, 510), 9 + 3 * Mathf.Sin(Age * 4), Aqua);
                Text("等待对手加入", x, 510, 29, Ivory);
                Text("房间已公开，其他玩家可从大厅加入", x, 568, 19, Mist, false);
                return;
            }
            Text(mine == host ? "房主" : "玩家", x - 243, 261, 20, tint);
            Text(name, x, 261, 29, Ivory, false, 338);
            var badge = Center(new(x + 225, 262), new(115, 39));
            Color hue = locked ? Aqua : Mist;
            Panel(badge, Alpha(hue, .1f), Alpha(hue, .64f), 10);
            Text(locked ? "已准备" : "未准备", x + 225, 261, 19, hue);
            Rule(x, 308, 360);
            if (room.Draft && mine)
            {
                DraftIntro(x, 433, .88f);
                Text("准备后轮流选将，自动组牌", x, 644, 20, tint, false);
            }
            else if (mine)
            {
                RankedDeck(x, 458, 155, 631, !ready && !client.Pending, edit: true);
            }
            else
            {
                for (int i = -1; i <= 1; i++) CardBack(Center(new(x + i * 187, 458), new(170, 239)));
                Text(room.Draft ? "开局后与对手轮流选将" : "对手的牌组将在开局后公开", x, 631, 20, Mist, false);
            }
        }

        SeatPanel(405, me, true, ready);
        SeatPanel(1195, opponent, false, rivalReady);
        Glow(new(800, 455), 222, 214, Alpha(Gold, .24f));
        Diamond(new(800, 455), 53, Ink, Gold, 1.25f, .06f);
        Text("VS", 800, 455, 30, Ivory);
        Button(new(583, 741, 434, 73), ready ? "取消准备" : "准 备", () =>
        {
            _hits.Clear();
            _notice = "";
            client.SetReady(!ready, CurrentDeck.Cards, CurrentDeck.TowerSkill);
        }, !ready, !client.Pending && room.Full, 27);
        if (!room.Full) RoomHint("对手加入后即可准备，双方准备后自动开始");
        else if (ready) RoomHint(room.Draft ? "你已准备，正在等待对手" : "你已准备，正在等待对手。取消准备后可调整牌组");
        else if (rivalReady) RoomHint("对手已准备，点击准备即可开始对战");
        else RoomHint(room.Draft ? "双方准备后开始轮抽" : "准备后锁定牌组，双方准备后自动开始");
    }
}
