using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<SavedDeck, Card[]> _deckPortraits = new();

    private Card[] DeckPortraits(SavedDeck deck) => _deckPortraits.GetValue(deck,
        d => d.Heroes.Select(_library.Get).ToArray());

    private Card[] SelectedHeroes() => DeckPortraits(CurrentDeck);

    private const int MenuX = 352;

    private static bool IsMenu(Page page) => page is Page.Home or Page.Modes or Page.Settings;

    private void MainMenu()
    {
        float rise = 26 * (1 - Ease(Age / .9f));
        TitleCrest(new(MenuX, 110 + rise));
        if (_page == Page.Home)
        {
            Home();
            return;
        }

        if (_page == Page.Modes)
        {
            FormatButtons(MenuX, 362);
            ModeButton(455, "人机对战", _draftMode ? "选择难度 · 轮抽选将" : "选择难度 · 自选牌组",
                MenuIcon.Bot, PrepareMatch);
            ModeButton(557, "网络对战", "排位匹配 · 积分榜", MenuIcon.Globe, () => EnterLobby(Page.Ranked));
            ModeButton(659, "自定义对战", "创建或加入房间 · 不计分", MenuIcon.Settings, () => EnterLobby(Page.Custom));
            if (_draftMode)
                ModeButton(761, "同屏对战", "两人共用设备 · 轮流选将", MenuIcon.Shuffle, () => Start("hotseat"));
            MenuLink(MenuX, _draftMode ? 850 : 748, "‹  返回", null, Back);
            return;
        }
        Settings();
        MenuLink(MenuX, 698, "‹  返回", null, Back);
    }

    private void FormatButtons(int x, int y, bool enabled = true)
    {
        void Select(bool draft)
        {
            if (!enabled) return;
            _draftMode = draft;
            _hits.Clear();
        }
        MenuButtonFace(new(x - 222, y - 28, 215, 56), "构筑", MenuIcon.Cards, () => Select(false), !_draftMode);
        MenuButtonFace(new(x + 7, y - 28, 215, 56), "轮抽", MenuIcon.Shuffle, () => Select(true), _draftMode);
    }

    private void Home()
    {
        var start = new Rect2(109, CanReconnect ? 359 : 341, 486, 82);
        if (CanReconnect)
        {
            if (Reconnecting) Text("正在重连…", MenuX, 400, 30, Aqua);
            else BattleButton(start, "重 连 游 戏", Reconnect);
            string game = _rankedResume is { } ranked
                ? $"{(ranked.Custom ? "自定义" : "排位")} · {ranked.Profile.Name}" : "局域网房间";
            Text($"{game}   ·   超时未返回将判负", MenuX, 472, 19, Mist, false, 480);
            Button(new(250, 501, 204, 48), "断开连接", Disconnect, size: 20);
        }
        else BattleButton(start, "开 始 游 戏", () => Go(Page.Modes));

        if (!Reconnecting || MenuLoginVisible)
        {
            int offset = CanReconnect ? 108 : 0;
            if (!CanReconnect)
                MenuButtonFace(new(156, 437, 392, 56), "故事模式", MenuIcon.Book, OpenStory);
            MenuButtonFace(new(156, 501 + offset, 392, 56), "编辑牌组", MenuIcon.Quill, () => EditDeck(CurrentDeck));
            MenuButtonFace(new(156, 565 + offset, 392, 56), "卡牌图鉴", MenuIcon.Cards, () => Go(Page.Gallery));
            if (!CanReconnect)
                MenuButtonFace(new(156, 629, 392, 56), "谜题模式", MenuIcon.Puzzle, OpenPuzzles);
            int y = CanReconnect ? 806 : 725;
            MenuLink(257, y, "玩法指引", MenuIcon.Book, () => Go(Page.Guide));
            Diamond(new(MenuX, y), 4, Ink, Gold, 1.6f);
            MenuLink(447, y, "设置", MenuIcon.Settings, () => Go(Page.Settings));
            if (!CanReconnect)
            {
                var account = Center(new(MenuX, 788), new(474, 54));
                Text(_accountLabel + "   ›", MenuX, 788, 20, MenuHover(account) ? Ivory : Aqua, false, 460);
                _hits.Add(new(account, () => OfferMenuLogin(openAccount: true)));
            }
        }
        if (MenuLoginVisible) DrawMenuLogin();
        else if (_clock < _noticeUntil && _notice != "") Text(_notice, MenuX, 854, 19, Aqua, false, 510);
    }

    private bool MenuLoginVisible => _page == Page.Home && _emailProfile != null;
    private string? _addressBeforeSettings;

    private string _menuServer = RankedProfile.PublicServer;

    private void OfferMenuLogin(bool openAccount = false)
    {
        if (CanReconnect || MenuLoginVisible) return;
        var last = _menuGuest == null ? SavedProfile : null;
        if (last != null && !openAccount) return;
        if (last?.HasSession(_profiles) == true)
        {
            EnterLobby(Page.Ranked);
            return;
        }
        ShowEmail(last ?? new(_menuGuest?.Address ?? _menuServer, ""));
    }

    private void ContinueAsGuest()
    {
        // Stay offline until a network mode is selected. The chosen server
        // and identity are shared by ranked play and custom rooms.
        var profile = _emailProfile!;
        if (profile.Name != "") _menuGuest = profile;
        else if (_menuGuest?.Address != profile.Address) _menuGuest = RankedProfile.Guest(profile.Address);
        EndEmail();
        SelectProfile(_menuGuest);
    }

    private void OpenLoginSettings()
    {
        if (_session.Ranked?.Connecting == true) return;
        _addressBeforeSettings = _rankedAddress.Text;
        _rankedAddress.Text = _emailProfile!.Address;
        _email.Visible = _otp.Visible = false;
        _rankedAddress.Editable = _rankedAddress.Visible = true;
        _rankedAddress.GrabFocus();
        _notice = "";
        _hits.Clear();
    }

    private void SaveLoginSettings()
    {
        var profile = _emailProfile! with { Address = _rankedAddress.Text.Trim() };
        if (!ValidEmailServer(profile)) return;
        if (profile.Address != _emailProfile.Address)
        {
            // A challenge and a saved guest both belong to a single server.
            ClearEmail();
            profile = profile with { Name = "" };
        }
        _emailProfile = profile;
        _menuServer = profile.Address;
        // Esc keeps the manual connection form, including a confirmed server.
        if (SavedProfile == null) _addressBeforeSettings = profile.Address;
        CloseLoginSettings();
    }

    private void CloseLoginSettings()
    {
        _rankedAddress.Text = _addressBeforeSettings!;
        _addressBeforeSettings = null;
        ShowEmail(_emailProfile!);
    }

    private void DrawMenuLogin()
    {
        _hits.Clear();
        var dim = Alpha(Shadow, .8f);
        var sky = Alpha(Shadow, .06f);
        DrawRect(new(0, 0, 640, 900), dim);
        DrawPolygon([new(640, 0), new(1600, 0), new(1600, 900), new(640, 900)], [dim, sky, sky, dim]);
        var box = new Rect2(470, 119, 660, 656);
        Panel(box, Ink, Gold, 24, 2);
        Panel(box.Grow(-7), default, Alpha(Gold, .34f), 20);
        PrismCrest(new(800, 118), 110);
        bool settings = _addressBeforeSettings != null;
        bool busy = _session.Ranked?.Connecting == true;
        bool notice = _notice != "" && _clock < _noticeUntil;
        if (_registration != "")
        {
            RegistrationPanel(800, busy);
            return;
        }
        Text(settings ? "服务器设置" : "邮箱登录 / 注册", 800, 192, 34, Ivory);
        Text(settings ? "仅在可信服务器上输入验证码" : "登录后可跨设备同步故事进度、牌组、积分和战绩", 800, 241, 19, Aqua, false);
        if (settings)
        {
            Text("服务器地址", 800, 287, 20, Gold);
            if (notice) Text(_notice, 800, 415, 19, Coral, false, 574);
            else Text("昵称、积分和战绩按服务器分别保存", 800, 415, 19, Mist, false);
            Button(new(666, 463, 268, 48), "使用官方服", () => _rankedAddress.Text = RankedProfile.PublicServer, size: 19);
            Button(new(567, 583, 214, 60), "取消", CloseLoginSettings);
            Button(new(797, 583, 236, 60), "确认", SaveLoginSettings, true);
            return;
        }
        EmailFields(800, busy);
        if (notice) Text(_notice, 800, 524, 19, Coral, false, 574);
        else if (_challenge != "") Text("验证码已发送，5 分钟内有效", 800, 524, 18, Aqua, false);
        else Text(_emailProfile!.Address == RankedProfile.PublicServer ? "新邮箱验证后设置昵称，已有账号直接登录" :
            "仅在可信服务器上输入验证码", 800, 524, 18, Mist, false);
        Button(new(567, 561, 214, 62), "游客继续", ContinueAsGuest);
        Button(new(797, 561, 236, 62), busy ? "请稍候…" : "验证邮箱", VerifyCode, true, !busy && _challenge != "");
        Rule(800, 657, 462);
        Text(_emailProfile!.Address, 721, 708, 18, Mist, false, 356);
        Button(new(927, 683, 134, 50), "服务器设置", OpenLoginSettings, enabled: !busy, size: 19);
    }

    private void Settings()
    {
        static string Volume(int level) => level == 0 ? "静音" : $"{level * 10}%";
        Text("游戏设置", MenuX, 362, 28, Ivory);
        Text($"音乐   {Volume(_audio.MusicLevel)}", 240, 441, 21, Gold);
        Text($"音效   {Volume(_audio.EffectsLevel)}", 464, 441, 21, Gold);
        AudioControls(MenuX, 500);
        Text("点击图标静音或恢复，点击音量条调节音量", MenuX, 555, 17, Mist, false);
        Button(new(156, 596, 392, 54), Fullscreen ? "退出全屏   ·   F11" : "切换全屏   ·   F11", ToggleFullscreen);
    }

    private void MenuLink(int x, int y, string label, MenuIcon? icon, Action click)
    {
        var box = Center(new(x, y), new(166, 60));
        bool hover = MenuHover(box);
        var color = hover ? Ivory : Gold;
        if (icon != null) DrawMenuIcon(icon.Value, new(x - label.Length * 11 - 7, y), 27, color);
        Text(label, x + (icon == null ? 0 : 19), y, 22, color);
        if (hover) Spark(new(x, y + 29), 6, Gold);
        _hits.Add(new(box, click));
    }

    private int NextPlayableDeck(int index, int delta, bool includeRandom = false)
    {
        int count = _decks.Count + (includeRandom ? 1 : 0);
        do index = (index + count + delta) % count;
        while (index < _decks.Count && !_decks[index].Playable);
        return index;
    }

    private void CycleDeck(int delta)
    {
        _deckIndex = NextPlayableDeck(_deckIndex, delta);
        _notice = "";
    }

    private void Header(string title)
    {
        Button(new(57, 48, 140, 51), "‹  返回", Back);
        Text(title, 800, 64, 37, Ivory);
        Rule(800, 108, 390);
    }

    private void Online()
    {
        Panel(new(399, 149, 802, 547), Alpha(Ink, .95f), Gold, 23);
        Text("局域网对战", 800, 211, 39, Ivory);
        bool waiting = _page == Page.Waiting;
        if (!waiting)
        {
            FormatButtons(800, 295);
            if (_draftMode)
                Text("房主先选，双方轮流选满 3 位英雄后自动组牌", 800, 371, 20, Ivory, false);
            else
            {
                Text("双方使用房主的牌组", 624, 375, 19, Mist, false);
                Button(new(750, 353, 339, 44), $"{CurrentDeck.Name}   ·   更换牌组", () => PickDeck(), size: 20);
            }
            Text("加入时跟随房主模式   ·   可填写 IP:端口   ·   默认端口 27355", 800, 491, 18, Mist, false);
            Button(new(531, 529, 253, 58), "创建房间", () => Start("host"));
            Button(new(816, 529, 253, 58), "加入房间", () => Start("join"), true);
        }
        else
        {
            Text(_mode == "join" ? "加入房间" : _draftMode ? "英雄轮抽" : "构筑对战", 800, 305, 23, Gold);
            Spark(new(800, 411), 15 + 8 * Mathf.Sin(Age * 4), Aqua);
            Text(_notice, 800, 505, 23, Ivory, false, 735);
        }
        Button(new(713, 610, 174, 51), "返回", Back);
    }

    private bool _keywordGuide;

    private void Guide()
    {
        Header("玩法指引");
        Button(new(222, 48, 149, 51), "基本规则", () => _keywordGuide = false, !_keywordGuide, size: 20);
        Button(new(383, 48, 149, 51), "破阵机制", () => _keywordGuide = true, _keywordGuide, size: 20);
        string[] headings = _keywordGuide ? ["护甲与透甲", "嘲讽", CardKeywords.Feeble, CardKeywords.Quickcast, "回合前与战前", CardKeywords.Bounce]
            : ["秘密部署", "英雄技能", "塔技能", "行动顺序", "战斗预判", "攻破基地"];
        string[] lines = _keywordGuide ?
        [
            "蓝盾数字为剩余护甲。每点抵挡1点伤害，用完下轮回满。透甲绕过护甲，圣盾仍能抵挡。",
            "嘲讽只在上场或获得时触发一次，吸引当时的毗邻敌人（正面及斜前方）。换入的敌军和决斗不受影响。",
            "攻击虚弱单位时，超过其剩余护甲和生命的伤害打到基地。法术伤害不溢出。金色数字标出预计溢伤。",
            "结算后仍由你选择出牌、使用技能或让过。塔技能「抢先」还让本轮下次出牌或施放英雄技能获得快速施法。",
            "部署结束后先结算回合前效果，再轮流行动。双方连续让过后结算战前效果，再锁定目标出击。",
            "弹开保留伤势、已用护甲和魔咒，限时效果照常到期。英雄回泉，下轮可部署。普通小兵回手，衍生小兵消散。"
        ] :
        [
            "首轮部署两位英雄，次轮上第三位。未晕眩的在场英雄解锁同色牌。小兵也能顶替英雄，被弹开的英雄下轮归队。",
            "点击英雄名上方亮起的青色图标施放主动技能。金环数字为剩余冷却，首轮就减 1 轮。沉默禁用主动和被动技能至本轮结束。",
            "构筑时或轮抽选将后可选一项塔技能，每轮可用 1 次。点击「让过」上方的技能使用，带调遣时也可直接拖动友军。",
            "双方轮流行动，快速施法后仍由你行动。全体法术点击即施放。首轮 5 魔力，此后每轮加 1、回满并抽 2 张牌。",
            "按 P 或悬停让过、落点、目标看预判。青色为我方，红色为敌方。箭头数字为基地伤害，红叉为阵亡，牌下标出战后生命。",
            "连续让过后进入战斗，先让过者下轮先动。快攻先出手，击倒对方可免受还击。正面无人且没有斜攻目标时直攻基地。"
        ];
        for (int i = 0; i < headings.Length; i++)
        {
            float y = 173 + i * 98;
            Diamond(new(165, y), 29, Ink, Gold, 1.2f);
            Text((i + 1).ToString(), 165, y, 25, Ivory);
            Text(headings[i], 852, y - 24, 26, Gold);
            Text(lines[i], 852, y + 20, 22, Ivory, false, 1240);
        }
        Rule(800, 743, 820);
        Text(_keywordGuide
            ? "攻击、护甲和生命上限的加成默认跨轮保留。标明「本轮」的加成在轮末消失。灵气随条件变化。"
            : "红色培养英雄、攻城破阵     ·     绿色用小兵守线、强化队伍     ·     蓝色靠法术回魔、补牌和清场", 800, 773, 21, Gold);
        Text("任选三位不同英雄，每位从 7 至 8 种专属卡中带 10 张，同名最多 3 张。己方有绿色英雄在场时，绿援额外生效，红援、蓝援同理。", 800, 808, 19, Ivory, false);
        Text("右键查看卡牌或取消选择     ·     空格确认部署或让过     ·     D 记牌器     ·     Esc 返回     ·     F11 全屏", 800, 840, 20, Mist, false);
    }

    private void Detail(Card card)
    {
        _hits.Clear();
        _hits.Add(new(ScreenRect, () => _detail = null));
        DrawRect(ScreenRect, Shadow);
        var image = Center(new(476, 450), new(786, 786));
        Glow(image.GetCenter(), 1180, 1050, Alpha(card.Tint, .25f));
        Panel(image.Grow(7), Ink, Gold, 4, 2);
        DrawCardArt(card.Illustration, image);
        _hits.Add(new(image, () => _detail = null, card));
        if (card.Hero && !card.IsCopy && (_page != Page.Match || !Watching || Legal["useSkill"] != null))
        {
            HeroDetail(_library.Heroes[card.Id]);
            return;
        }
        string affiliation = card.Hero ? _library.Heroes[card.Id].Theme :
            card.HeroId is string owner ? _library.Get(owner).Name + "专属卡" : "无法加入牌组";
        RulesText($"{card.Type}   ·   {affiliation}   ·   {card.Id}", 1139, 238, 20, card.Tint, 500);
        Text(card.Name, 1139, 315, 54, Ivory);
        Text(card.English, 1139, 386, 24, Gold);
        Rule(1139, 441, 391);
        string stats = (card.Collectible ? $"魔力 {card.Cost}    " : "") + (card.Spell ? "" : $"攻击 {card.Attack}    生命 {card.Health}")
            + (card.Armor > 0 ? $"    护甲 {card.Armor}" : "");
        if (_detailPreview != null) stats = StartingStats(_detailPreview);
        RulesText(card.IsCopy ? "攻、甲、血取自施放时的本体，包含加成" : stats.Trim(), 1139, 495, 24, Ivory, 510);
        RulesText(card.Text, 1139, 564, 22, Ivory, 515);
        string note = CardNote(card);
        if (note.Length > 0) RulesText(note, 1139, 616, 18, Mist, 515);
        if (card.Support is { } support) RulesText(support.Rule, 1139, 661, 18, support.Tint, 515);
        Button(new(1039, 704, 200, 56), "关闭", () => _detail = null, true);
    }

    private void HeroDetail(HeroProfile profile)
    {
        var hero = profile.Hero;
        const int x = 1222;
        Text($"{hero.Type}   ·   {profile.Theme}   ·   {hero.Id}", x, 123, 19, hero.Tint, false, 550);
        Text(hero.Name, x, 192, 52, Ivory);
        Text(hero.English, x, 253, 24, Gold);
        Rule(x, 294, 375);
        string stats = _detailPreview == null ? $"攻击 {hero.Attack}      护甲 {hero.Armor}      生命 {hero.Health}"
            : StartingStats(_detailPreview);
        RulesText(stats, x, 339, 23, Ivory, 514);
        void Skill(HeroSkill skill, int y, string title, Color color)
        {
            Panel(new(x - 275, y - 53, 550, 106), Alpha(color, .06f), Alpha(color, .56f), 11);
            RulesText($"{skill.Name}    ·    {title}", x, y - 20, 22, color, 514);
            RulesText(skill.Text, x, y + 20, 21, Ivory, 514);
        }
        if (profile.Passive is { } passive) Skill(passive, profile.Active == null ? 502 : 438, "被动", Gold);
        if (profile.Active is { } active)
            Skill(active, profile.Passive == null ? 502 : 566, $"主动    {active.Cost} 魔力    {active.Timing}", Aqua);
        RulesText(hero.Text, x, profile.SkillCount == 0 ? 502 : 678, 19, Mist, 555);
        Button(new(x - 100, 754, 200, 56), "关闭", () => _detail = null, true);
    }

    private static string CardNote(Card card) => card.Hero ? "未晕眩的在场英雄解锁同色牌。阵亡后通常休整一轮再归队。" : card.Id switch
    {
        "PF1_B03" or "PF1_B21" => "沉默禁用能力至本轮结束，清除状态和魔咒，斜攻改为正面出击。",
        "PF1_B04" or "PF1_B22" or "PF1_B24" or "PF1_B25" => "晕眩的英雄无法解锁同色牌。战斗阶段结束时解除晕眩。",
        "PF1_B02" or "PF1_B08" or "PF1_B10" => "先付费用，再回复魔力。超出本轮上限的部分无法保留。",
        "PF1_B09" => "敌方英雄和小兵各受一次伤害。圣盾可抵挡全部伤害。",
        "PF1_G04" => "强化会保留，离开近邻位置也不会消失。",
        "PF1_G09" => "长老的灵气只强化近邻小兵。",
        "PF1_G10" => "强化后仍由你行动，可以立刻接林间决斗。已有伤势会保留。",
        "PF1_G11" or "PF1_R54" => "快攻可先出手。晕眩或零攻者无法出手，存活者仍可在战斗阶段出击。",
        "PF1_B18" => "指定友军。英雄的主动和被动技能都会刷新，晕眩和沉默不会解除。",
        "PF1_R44" => "顶替时吞噬原英雄或小兵，放到空格可另选友军。吞噬后仍有蓝色英雄才抽牌。",
        "PF1_R45" => "英雄或小兵本轮加4攻。可以立刻接吞噬或以身破城，加攻也会计入。",
        "PF1_R47" => "牺牲一名友军，对敌方基地造成等同其当前攻击力的伤害。可以触发复燃。",
        "PF1_G06" or "PF1_G20" => "受到致命攻击时也会反伤。",
        "PF1_R12" => "打出后继续行动。遭到攻击时，溢伤由我方基地承受。",
        "PF1_G16" => "嘲讽只吸引当时的毗邻敌人。每点护甲抵挡1伤。",
        "PF1_R13" => "只影响施法时在场的敌军。攻击它们时，溢伤会打到敌方基地。",
        "PF1_R14" or "PF1_R15" => "攻击虚弱单位时，超过护甲与剩余生命的伤害转给其基地。",
        "PF1_B13" => "先使目标及其近邻本轮虚弱，再对目标造成1点伤害。",
        "PF1_B12" or "PF1_B14" => "透甲绕过护甲，仍会被圣盾抵挡。",
        "PF1_R07" or "PF1_R16" => "可以选择任意颜色的友方英雄。攻击和护甲加成只持续本轮。",
        "PF1_G13" => "回合前开始时，近邻须已有幼狼。狼母这次召唤的幼狼要等到下轮才算。",
        "PF1_G15" => "护甲消耗后下轮回满。治疗只恢复生命。",
        "PF1_G14" or "PF1_G17" => "幼狼为2攻2血的虚弱小兵，上场当轮即可攻击。满场时停止召唤。",
        "PF1_WOLF" => "受到攻击时，超过剩余护甲与生命的伤害转给我方基地。",
        "PF1_B11" => "带快速施法的牌结算后，行动权仍在你手中。",
        "PF1_B06" => "出牌后可选任意友军，包括学徒自己。己方已满时不移动。",
        "PF1_B15" => "可选己方镜海使者本体或任一分身。被移除的英雄不会归队。透甲只命中敌方单位。",
        "PF1_R17" => "英雄回泉后保留强化，沉默会清除强化。",
        "PF1_G18" => "灵芽可放在任意己方空格。归林就绪时，可立即牺牲它来收编敌方小兵。",
        "PF1_G19" => "战斗阶段外的攻击也能触发。攻击英雄和基地时不抽牌。",
        "PF1_G22" or "PF1_G31" => "嘲讽只在施放时触发一次。嘲讽结束后，护甲加成仍保留。",
        "PF1_G24" => "灵芽战斗后上场，最早在下一轮出击。满场时跳过召唤。",
        "PF1_BUD" => "战斗前召唤的灵芽当轮可出击，战斗后召唤的要等到下轮。",
        "PF1_G25" => "只强化施放时在场的己方小兵，之后召唤的灵芽没有加成。",
        "PF1_B16" => "弹开一名友军并抽1张。弹开残影时，对其原格正面的敌军造成2伤。",
        "PF1_B19" => "英雄下轮可重新部署，小兵回手，衍生小兵消散。",
        "PF1_B17" => "同时受到多次攻击，每次抽1张。快攻击杀后取消的攻击不算。",
        "PF1_B20" => "所有已沉默的敌军都会阵亡，包含敌方英雄。",
        "PF1_B23" => "入场时立即造成4点伤害，无需晕眩。正面无人时不会伤害基地。",
        "PF1_R26" or "PF1_B34" => "出牌时检查援色一次。获得的成长在援助英雄离场后保留。",
        "PF1_R32" => "英雄按当前方向同时攻击，受合围影响。空路跳过，战斗阶段仍可出击。",
        "PF1_R33" => "攻击虚弱单位时，超过护甲和剩余生命的伤害打到其基地。",
        "PF1_B33" => "使者本体和每个分身各打正面2伤，每个空位分别打基地2伤。红援使各自正面的敌军本轮虚弱。",
        "PF1_B30" => "先沉默再造成伤害，可以移除圣盾和魔咒提供的护甲。",
        "PF1_G26" => "只有出牌时的近邻获得1甲，后来移入的友军不会获得。",
        "PF1_G27" => "目标及施放时的近邻各+1甲。红援加攻只持续本轮。",
        "PF1_G28" => "攻击单位后存活才会成长。战斗阶段外的攻击也能触发。",
        "PF1_G29" => "强化小兵。蓝援让它的近邻英雄各加速1轮。",
        "PF1_B28" or "PF1_B29" or "PF1_B55" or "PF1_B56"
            => "主动和被动技能各减1轮冷却。冷却归零后，主动技能仍须付费施放。",
        "PF1_B52" => "选一名友方英雄。主动和被动技能各减少最多2轮冷却。",
        "PF1_G30" => "蓝援只在出牌时嘲讽一次。每次受到攻击都能反伤。",
        "PF1_G32" => "先在最左空格召唤。红援也让刚召唤的幼狼本轮加2攻。",
        "PF1_G33" => "本轮所有己方小兵都获得3甲，包括后来入场的。移动不会重复加甲。",
        "PF1_G34" => "红援只让灵熊本轮加攻。战斗后，近邻各增加1点生命上限。",
        "PF1_G35" or "PF1_B31" => "灵芽为1攻2血，当轮可出击。满场时只结算基础效果。",
        "PF1_B26" => "左边有单位或超出边界时无法拉动，红援伤害仍然生效。",
        "PF1_B27" => "换位的两名友军都算移动。绿援让两者各获得+1/+1。",
        "PF1_B32" => "虚弱和护甲加成都只持续本轮。后来入场的友军不会获得这1甲。",
        "PF1_R37" => "出牌时可让英雄回血，斗士失去等量生命。斗士回满血后失去加攻。",
        "PF1_R39" => "只能选已损失生命的敌军。只损耗护甲不算受伤。",
        "PF1_R40" => "先增加攻击和生命上限，再受到透甲伤害。",
        "PF1_R46" => "右侧没有空位时，英雄本轮仍加1甲，但不会触发移动效果。",
        "PF1_R50" => "本轮先加2甲。法术伤害等于英雄的剩余护甲，盾击不消耗护甲。",
        "PF1_R51" => "近邻英雄每受一次攻击，亲卫就对攻击者造成1伤。绿援让亲卫出牌时获得1甲。",
        "PF1_R52" => "嘲讽一次。本轮每受一次攻击，对攻击者反伤3。即使护甲挡下全部伤害也能触发。",
        "PF1_R53" => "嘲讽只在获得时触发一次。嘲讽结束后，攻击和护甲加成仍保留。",
        "PF1_R69" => "先用暗影步取得快攻。抢先击倒没有快攻的英雄，可免受还击。",
        "PF1_R70" => "可弹开友方英雄或小兵，给暗影步腾出位置。蓝援在弹开后判定。",
        "PF1_ECHO" => "残影可以挡住一次出击。即使沉默，战斗结束仍会消散。",
        "PF1_TREE" => "由灵芽扎根而来，入场时吸引当时的毗邻敌人。",
        "PF1_R67" => "守军左侧没有空位时拉不动，友军仍会获得强化。",
        "PF1_G39" => "只看回合前的伤势。本轮恢复满血后仍保留这1甲。",
        "PF1_G40" => "增加生命上限会保留已有伤害。快速施法让你可以继续行动。",
        "PF1_G53" => "只强化出牌时的近邻小兵。移动后仍保留护甲加成。",
        "PF1_G55" => "治疗一名友方小兵。护甲加成只持续本轮。",
        "PF1_G59" => "红援只强化林鸮自身。战斗后，己方灵芽各增加1点攻击。",
        "PF1_G60" => "看守先落位。每次在最左空格召唤，满场时跳过。",
        "PF1_G61" => "只有一个空位时召唤一株。灵芽当轮就能出击。",
        "PF1_G62" => "扎根时仍有玉枝加成的灵芽变为4攻6血的树卫，多层只继承一层。",
        "PF1_G63" => "满场时须有蓝援才能打出，此时只抽牌。",
        "PF1_B38" => "施法时目标已有伤害才能抽牌。护甲损耗不算受伤。",
        "PF1_B59" => "先付4魔力。敌军站得越密集，能击中的目标越多。",
        _ => ""
    };

    private List<Recording>[] _replays = [];
    private Recording? _recording;
    private int _replaySeat, _index;
    private float _nextFrame;
    private bool _paused;

    private void LoadReplays()
    {
        _replays = [[], []];
        // A card edit can invalidate a lesson's scripted moves. Only offer a
        // lesson when both perspectives can be replayed with the current cards.
        Func<int, Recording>[] lessons = [Recording.Breakthrough, Recording.Alliance];
        foreach (var lesson in lessons)
        {
            try
            {
                var first = lesson(0);
                var second = lesson(1);
                _replays[0].Add(first);
                _replays[1].Add(second);
            }
            catch (InvalidDataException error)
            {
                GD.PushWarning($"当前卡表无法播放教学战例，已跳过。{error.Message}");
            }
        }
        for (int seat = 0; seat < 2; seat++)
            _replays[seat].AddRange(Recording.Load(seat));
    }

    private void WatchFile(string path, int seat)
    {
        var json = File.ReadAllText(ProjectSettings.GlobalizePath(path));
        Watch(Recording.FromMatch(JsonNode.Parse(json)!.AsObject(), seat), seat);
    }

    private void Watch(string name, int seat) =>
        Watch(_replays[seat].FirstOrDefault(r => r.Name == name) ?? _replays[seat][0], seat);

    private void Watch(Recording recording, int seat)
    {
        ClearBoard();
        _mode = "watch";
        _recording = recording;
        _previewOn = recording.Frames[0].Caption != null;
        _index = -1;
        _paused = false;
        _replaySeat = seat;
        NextStep();
    }

    private void NextStep()
    {
        if (_recording == null || Busy) return;
        if (++_index == _recording.Frames.Count)
        {
            _audio.StopEffects();
            _index = 0;
            _current = null;
        }
        var frame = _recording.Frames[_index];
        Receive(frame.View, frame.Legal, _replaySeat, frame.Events);
        _nextFrame = _clock + (frame.Caption != null ? 3f : 1.6f);
        if (LastReplayFrame) _paused = true;
    }
}
