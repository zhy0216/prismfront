using Godot;
using System.Text.Json.Nodes;

namespace Prismfront;

public partial class Front
{
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<SavedDeck, Card[]> _deckPortraits = new();

    private Card[] DeckPortraits(SavedDeck deck) => _deckPortraits.GetValue(deck,
        d => GameMatch.DeckHeroes(d.Cards).Select(_library.Get).ToArray());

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
            Text("选择对战模式", MenuX, 362, 28, Ivory);
            ModeButton(449, "人机对战", "离线练习 · 不限时", MenuIcon.Bot, PrepareMatch);
            ModeButton(571, "网络对战", OperatingSystem.IsBrowser() ? "在线排位匹配" : "排位匹配或局域网房间",
                MenuIcon.Globe, () => Go(Page.Ranked));
        }
        else Settings();
        MenuLink(MenuX, 698, "‹  返回", null, Back);
    }

    private void Home()
    {
        var start = new Rect2(109, 359, 486, 82);
        if (CanReconnect)
        {
            if (Reconnecting) Text("正在重连…", MenuX, 400, 30, Aqua);
            else BattleButton(start, "重 连 游 戏", Reconnect);
            string game = _rankedResume is { } ranked ? $"排位 · {ranked.Profile.Name}" : "局域网房间";
            Text($"{game}   ·   超时未返回将判负", MenuX, 472, 19, Mist, false, 480);
            Button(new(250, 501, 204, 48), "断开连接", Disconnect, size: 20);
        }
        else BattleButton(start, "开 始 游 戏", () => Go(Page.Modes));

        if (!Reconnecting)
        {
            int offset = CanReconnect ? 108 : 0;
            MenuButtonFace(new(156, 472 + offset, 392, 64), "编辑牌组", MenuIcon.Quill, () => EditDeck(CurrentDeck));
            MenuButtonFace(new(156, 552 + offset, 392, 64), "卡牌图鉴", MenuIcon.Cards, () => Go(Page.Gallery));
            int y = 698 + offset;
            MenuLink(257, y, "玩法指引", MenuIcon.Book, () => Go(Page.Guide));
            Diamond(new(MenuX, y), 4, Ink, Gold, 1.6f);
            MenuLink(447, y, "设置", MenuIcon.Settings, () => Go(Page.Settings));
        }
        if (_clock < _noticeUntil && _notice != "") Text(_notice, MenuX, 854, 19, Aqua, false, 510);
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

    private void CycleDeck(int delta)
    {
        _deckIndex = (_deckIndex + _decks.Count + delta) % _decks.Count;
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
        Panel(new(399, 211, 802, 485), Alpha(Ink, .95f), Gold, 23);
        Text("局域网对战", 800, 281, 41, Ivory);
        Rule(800, 343, 340);
        bool waiting = _page == Page.Waiting;
        if (!waiting)
        {
            Text("双方使用房主的牌组", 624, 375, 19, Mist, false);
            Button(new(750, 353, 339, 44), $"{CurrentDeck.Name}   ·   更换牌组", () => PickDeck(), size: 20);
            Text("默认端口 27355   ·   可填写 IP:端口", 800, 491, 18, Mist, false);
            Button(new(531, 529, 253, 58), "创建房间", () => Start("host"));
            Button(new(816, 529, 253, 58), "加入房间", () => Start("join"), true);
        }
        else
        {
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
        string[] headings = _keywordGuide ? ["护甲与透甲", "嘲讽", CardKeywords.Feeble, CardKeywords.Quickcast, "战前与召唤", CardKeywords.Bounce]
            : ["秘密部署", "英雄技能", "塔技能", "争夺先手", "战斗预判", "攻破基地"];
        string[] lines = _keywordGuide ?
        [
            "蓝盾数字为剩余护甲。每点抵挡1点伤害，用完下轮回满。透甲绕过护甲，圣盾仍能抵挡。",
            "嘲讽只在上场或获得时触发一次，吸引当时的毗邻敌人（正面及斜前方）。换入的敌军和决斗不受影响。",
            "攻击虚弱单位时，超过其剩余护甲和生命的伤害打到基地。法术伤害不溢出。金色数字标出预计溢伤。",
            "带快速施法的牌或技能结算后仍由你行动。「抢先」还会让本轮下一次出牌或使用技能获得快速施法。",
            "战前效果先于双方出击。幼狼从最左空格上场，当轮就能攻击。幼狼只有2点生命且虚弱，小心被打穿。",
            "弹开不算阵亡。英雄回到泉水，下轮可重新部署。小兵回到手牌，再打出可触发出牌效果。衍生小兵消散。"
        ] :
        [
            "未晕眩的在场英雄解锁同色牌。首轮部署两位，次轮上第三位。被顶替的英雄下轮归队，阵亡需多等一轮。",
            "点击英雄下方的技能名施放主动。冷却 2 轮的技能首轮用过，第三轮恢复。晕眩禁用主动，沉默禁用两项。",
            "编辑牌组时选一项塔技能，默认「调遣」。点击「让过」上方的技能使用，每次加 1 费，下轮重置。带调遣时可直接拖动友军。",
            "双方轮流出牌、施放技能或让过。快速施法可继续行动。先让过者下轮先手。每轮抽2张并回满魔力，第四轮有8点。",
            "按 P 开关预判，也可悬停让过、落点或目标。青色箭头为我方，红色为敌方，数字为基地伤害，红叉为阵亡。",
            "双方连续让过后同时出击，默认攻击正面。失去斜攻目标就改攻正面，正面无人才能直攻基地。击破基地即胜。"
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
        Text("红色培养英雄、攻城破阵     ·     绿色用小兵守线、强化队伍     ·     蓝色靠法术回魔、补牌和清场", 800, 773, 21, Gold);
        Text("任选三位不同英雄，每位从 7 种专属卡中带 10 张，同名最多 3 张。己方有绿色英雄在场时，绿援额外生效，红援、蓝援同理。", 800, 808, 19, Ivory, false);
        Text("右键查看卡牌或取消选择     ·     空格确认部署或让过     ·     Esc 返回     ·     F11 全屏", 800, 840, 20, Mist, false);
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
        if (card.Hero && (_page != Page.Match || !Watching || Legal["useSkill"] != null))
        {
            HeroDetail(_library.Heroes[card.Id]);
            return;
        }
        string affiliation = card.Hero ? _library.Heroes[card.Id].Theme :
            card.HeroId is string owner ? _library.Get(owner).Name + (card.Signature ? "招牌卡" : "专属") : "无法加入牌组";
        RulesText($"{card.Type}   ·   {affiliation}   ·   {card.Id}", 1139, 238, 20, card.Tint, 500);
        Text(card.Name, 1139, 315, 54, Ivory);
        Text(card.English, 1139, 386, 24, Gold);
        Rule(1139, 441, 391);
        string stats = (card.Collectible ? $"魔力 {card.Cost}    " : "") + (card.Spell ? "" : $"攻击 {card.Attack}    生命 {card.Health}")
            + (card.Armor > 0 ? $"    护甲 {card.Armor}" : "");
        RulesText(stats.Trim(), 1139, 495, 24, Ivory, 510);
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
        RulesText($"攻击 {hero.Attack}      护甲 {hero.Armor}      生命 {hero.Health}", x, 339, 23, Ivory, 514);
        void Skill(HeroSkill skill, int y, string title, Color color)
        {
            Panel(new(x - 275, y - 53, 550, 106), Alpha(color, .06f), Alpha(color, .56f), 11);
            RulesText($"{skill.Name}    ·    {title}", x, y - 20, 22, color, 514);
            RulesText(skill.Text, x, y + 20, 21, Ivory, 514);
        }
        if (profile.Passive is { } passive) Skill(passive, profile.Active == null ? 502 : 438, "被动", Gold);
        if (profile.Active is { } active)
            Skill(active, profile.Passive == null ? 502 : 566, $"主动    {active.Cost} 魔力    {active.Timing}", Aqua);
        if (profile.SkillCount == 0)
        {
            RulesText($"推荐搭档    ·    {profile.Partner.Name}", x, 452, 21, Gold, 514);
            RulesText(profile.Combo, x, 508, 19, Mist, 550);
        }
        var link = Center(new(x, 659), new(376, 48));
        Text($"招牌卡    ·    {profile.Signature.Name}   ›", x, 659, 22, link.HasPoint(_pointer) ? Ivory : Gold);
        _hits.Add(new(link, () => _detail = profile.Signature, profile.Signature));
        RulesText(hero.Text, x, 704, 19, Mist, 555);
        Button(new(x - 100, 754, 200, 56), "关闭", () => _detail = null, true);
    }

    private static string CardNote(Card card) => card.Hero ? "在场且未晕眩时解锁同色牌。阵亡后休整一轮再归队。" : card.Id switch
    {
        "PF1_B03" or "PF1_B21" => "沉默会移除能力、状态和魔咒，斜攻改为正面出击。",
        "PF1_B04" or "PF1_B22" or "PF1_B24" or "PF1_B25" => "晕眩的英雄无法解锁同色牌。战斗阶段结束时解除晕眩。",
        "PF1_B02" or "PF1_B08" or "PF1_B10" => "先付费用，再回复魔力。超出本轮上限的部分无法保留。",
        "PF1_B09" => "先打全体敌军，再打存活的敌方小兵。圣盾只抵挡第一击。",
        "PF1_G04" => "强化会保留，离开近邻位置也不会消失。",
        "PF1_G09" => "长老的灵气只强化近邻小兵。",
        "PF1_G11" or "PF1_R11" or "PF1_R54" => "双方同时出击。晕眩或零攻者无法出手，存活者仍可在战斗阶段出击。",
        "PF1_R06" => "攻城1使敌方基地受1伤。和督军的围城可叠加，攻击英雄时均不触发。",
        "PF1_R09" => "目标不会还击，但反伤、攻城和战意仍会触发。英雄在战斗阶段照常出击。",
        "PF1_B18" => "指定友军。英雄再次施放仍要付费，晕眩和沉默不会解除。",
        "PF1_R04" or "PF1_R18" or "PF1_R44" or "PF1_R57" or "PF1_R59"
            => "斜攻没有目标或目标离开时改攻正面。正面无人才能直攻基地。",
        "PF1_G06" or "PF1_G20" => "受到致命攻击时也会反伤。",
        "PF1_R12" => "打出后继续行动。遭到攻击时，溢伤由我方基地承受。",
        "PF1_R13" or "PF1_G16" => "嘲讽只吸引当时的毗邻敌人。每点护甲抵挡1伤。",
        "PF1_R14" or "PF1_R15" => "攻击虚弱单位时，超过护甲与剩余生命的伤害转给其基地。",
        "PF1_B13" => "先弱化目标及其近邻，再对目标造成1点伤害。",
        "PF1_B12" or "PF1_B14" => "透甲绕过护甲，仍会被圣盾抵挡。",
        "PF1_R16" => "强化一名友方英雄。可以选择其他颜色的英雄。",
        "PF1_G13" or "PF1_G15" => "护甲消耗后下轮回满。治疗只恢复生命。",
        "PF1_G14" or "PF1_G17" => "幼狼为2攻2血的虚弱小兵，上场当轮即可攻击。满场时停止召唤。",
        "PF1_WOLF" => "受到攻击时，超过剩余护甲与生命的伤害转给我方基地。",
        "PF1_B11" => "带快速施法的牌结算后，行动权仍在你手中。",
        "PF1_B15" => "两种效果只能选一种。悬停按钮可预览本轮出击。",
        "PF1_R17" => "先强化英雄，再发动催锋。英雄被沉默、弹开或阵亡归队后失去强化。",
        "PF1_G18" => "先在最左空格召唤灵芽，再提高所有己方小兵的生命上限，包含新灵芽。",
        "PF1_R19" or "PF1_R20" => "相邻格被占用或超出战线时，目标留在原位。",
        "PF1_R21" => "战前效果只伤害正面的小兵。出击时照常攻击。",
        "PF1_R25" => "命中前已受伤或晕眩才会烧到敌方基地，两个条件同时满足也只算一次。",
        "PF1_G19" => "林间决斗也能触发。攻击英雄和基地时不抽牌。",
        "PF1_G22" or "PF1_G31" => "嘲讽只在施放时触发一次。护甲加成永久保留。",
        "PF1_G24" => "灵芽战斗后上场，最早在下一轮出击。满场时跳过召唤。",
        "PF1_BUD" => "甘露召唤的灵芽当轮可出击，播春树精的灵芽要等到下轮。",
        "PF1_G25" => "只强化施放时在场的己方小兵，之后召唤的灵芽没有加成。",
        "PF1_B16" or "PF1_B19" => "英雄下轮可重新部署，小兵回手，衍生小兵消散。",
        "PF1_B17" => "即使阵亡，仍按已锁定的攻击次数抽牌。",
        "PF1_B20" => "先用封咒环沉默三格，再杀戮所有已沉默的敌军，包含敌方英雄。",
        "PF1_B23" => "战前检查正面的敌军。未晕眩时不受这次伤害。",
        "PF1_R26" or "PF1_R32" or "PF1_B34" => "出牌时检查援色一次。获得的成长在援助英雄离场后保留。",
        "PF1_R28" => "蓝援晕眩正面敌军。右斜方无人时仍攻击正面敌军。",
        "PF1_R29" => "只能选择尚未斜攻的友方英雄。方向和攻击加成都在本轮结束时消失。",
        "PF1_R30" => "攻击小兵时，敌方基地受1伤。攻击英雄时不触发。",
        "PF1_R31" => "有蓝援时先打目标的近邻，即使中间的敌军阵亡也能波及两边。",
        "PF1_R33" or "PF1_B33" => "攻击虚弱单位时，超过护甲和剩余生命的伤害打到其基地。",
        "PF1_R34" => "只在己方法术结算后触发，主动技能不算施法。",
        "PF1_R35" or "PF1_B30" => "先沉默再造成伤害，可以移除圣盾和魔咒提供的护甲。",
        "PF1_G26" or "PF1_G27" => "护甲永久保留。只影响施放或出牌时的近邻。",
        "PF1_G28" => "攻击单位后存活才会成长。林间决斗也能触发。",
        "PF1_G29" => "强化小兵。蓝援让它的近邻英雄各加速1轮。",
        "PF1_R08" or "PF1_B28" or "PF1_B29" or "PF1_B55" or "PF1_B56"
            => "冷却减到零就能再次施放，仍须支付魔力。不能储存多余轮数。",
        "PF1_B52" => "选一名友方英雄。加速最多减2轮冷却，减到零即可再次施放。",
        "PF1_G30" => "蓝援只在出牌时嘲讽一次。每次受击都能反伤。",
        "PF1_G32" => "先在最左空格召唤。红援也强化刚召唤的幼狼。",
        "PF1_G34" => "红援只让灵熊本轮加攻。战斗后，近邻永久增加1点生命上限。",
        "PF1_G35" or "PF1_B31" => "灵芽为1攻2血，当轮可出击。满场时只结算基础效果。",
        "PF1_B26" => "左边有单位或超出边界时无法拉动，红援伤害仍然生效。",
        "PF1_B27" => "两名友军换位后都能触发折光幕，绿援的成长永久保留。",
        "PF1_B32" => "虚弱和全队护甲都只持续本轮。",
        "PF1_R40" => "透甲绕过护甲。满血的赤痕虎侯受伤后，会再获得2攻。",
        "PF1_R46" => "右侧没有空位时仍会加甲，无法触发移动效果。",
        "PF1_R53" => "铜角可汗挡住的攻击也能触发震城。法术伤害不能触发。",
        "PF1_R60" => "让赤翎鹫王发动攻击，即使击杀目标，顺势仍会伤及目标的近邻。",
        "PF1_R63" => "强化一名友方英雄。蓝援会晕眩该英雄正面的敌军。",
        "PF1_R67" or "PF1_G69" => "守军左侧没有空位时拉不动，友军仍会获得强化。",
        "PF1_G40" => "增加生命上限会保留已有伤害。快速施法让你可以继续行动。",
        "PF1_G47" => "两名小兵都会触发轻羽。这次换位不会提高调遣费用。",
        "PF1_G53" => "先放下其他小兵，再把卫士放在它们中间。",
        "PF1_G55" => "治疗一名友方小兵。护甲加成只持续本轮。",
        "PF1_G59" => "红援只强化林鸮自身。战斗后，己方灵芽永久增加1点攻击。",
        "PF1_G61" => "只有一个空位时召唤一株。灵芽当轮就能出击。",
        "PF1_G64" => "只在出牌时检查正面。后来被挡住也保留这次成长。",
        "PF1_B38" or "PF1_B66" => "施法时目标已有伤害才能抽牌。护甲损耗不算受伤。",
        "PF1_B45" => "领航员在场时，两名敌军都会虚弱，可接冰峡晕眩。",
        "PF1_B59" => "先付4魔力。敌军站得越密集，能击中的目标越多。",
        "PF1_B68" => "弹开的英雄下轮可重新部署。该英雄的技能冷却保留。",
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
        Func<int, Recording>[] lessons = [Recording.Signature, Recording.Breakthrough, Recording.Alliance];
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
