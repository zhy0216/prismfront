---
title: Artifact 关键词调研
date: 2026-12-15
tags: Artifact, Classic, Foundry, 关键词, 卡牌规则
---

# Artifact 关键词调研

这份中英对照表覆盖 Valve《Artifact Classic》（1.0）和《Artifact Foundry》（2.0）的客户端词汇表，并用卡牌、技能和物品文本逐项核对。**两版合计 120 个不同的英文标题**，包括状态、动作、阶段和界面提示。Classic 有 63 个，Foundry 有 110 个，其中 53 个同名。

查牌时先认版本，再看效果作用于谁。例如 Foundry 的 **Quickcast（快速施法）**让玩家再行动一次，**Quickstrike（快攻）**让单位在交战中先出手，**Rapid Deploy（快速部署）**让阵亡英雄下一回合就能回来。

**查表**　[战斗与伤害](#战斗与伤害) · [生存与死亡](#生存与死亡) · [目标与控制](#目标与控制) · [位置与移动](#位置与移动) · [行动与手牌](#行动与手牌) · [效果与触发](#效果与触发) · [卡牌与资源](#卡牌与资源) · [阶段与附加标签](#阶段与附加标签) · [棱镜前线对照](#棱镜前线对照) · [来源与复核](#来源与复核)

- **数字和牌名**链接到英文原文所在行。例如 [502 斯温][F10054] 表示在 Foundry 斯温的牌文中能查到 `[g:502[Cleave]]`。数字是该版词条编号，例子也可能是技能、衍生物或模式专用牌。
- **文**表示牌文直接写出术语或相同效果，没有给它独立编号。**词表**表示有标题，但未找到对应的英文牌文标记。**—** 表示该版没有这个独立标题或此处列出的标记。
- 中文以客户端简中标题为准。跨版本名称不同时先列 Classic，再列 Foundry。同一版的动词、状态和别名也会并列。规则按词表概括，补丁明确改过的地方另附链接。

## 战斗与伤害

**攻城和顺势都改过触发条件。** 例如一个 4 攻、2 攻城的单位直击无甲塔，且没有其他效果。Classic 对塔造成 4 点伤害，Foundry 的普通攻击和攻城分别打 4 点和 2 点，合计 6 点。若敌人挡在前面，两版都能在攻击敌人的同时对塔造成 2 点攻城伤害。[Valve《Mechanics!》][mechanics]

| 英文 | 简中 | Classic | Foundry | 规则与差异 |
| --- | --- | --- | --- | --- |
| Attack | 攻击 | [509 斯温][C10054] | [510 断骨长枪][F10738] | 单位的攻击数值。Foundry 文字通常用图标表示，出手动作用 Strike 描述。 |
| Battle | 战斗 | [400 决斗][C10341] | [400 决斗][F10341] | 两单位相互战斗时，通常同时按攻击值互击。法术也能在战斗阶段外发起战斗。 |
| Strike | 发动攻击 | — | [423 寒冬诅咒][F10011] | 由一个单位向目标打出一击，默认等于攻击值，牌面可指定其他数值。只在 Strike 时触发的效果不会因顺势或反伤触发。[术语调整][strike] |
| Sneak Attack | 偷袭 | — | [词表][F-SneakAttack] | 单向战斗，按攻击值伤害目标，仍计算护甲、反伤、透甲。Classic 卡牌[《偷袭》][C10328]使用的是 Battle。 |
| Battle Damage / Physical Damage | 战斗伤害 / 物理伤害 | [609 叛乱煽动者][C10084] | [610 魅惑魔女][F10036] | Classic 指战斗中分配的伤害。Foundry 明列攻击、顺势、攻城、反伤四种物理伤害。牌效也能让单位造成这类伤害。 |
| Siege | 攻城 | [501 雷肤兽群][C10102] | [501 红雾巨锤][F10223] | 战斗阶段额外对敌塔造成指定伤害。Classic 要求被单位阻挡，Foundry 无此要求。 |
| Cleave | 顺势 | [502 斯温][C10054] | [502 斯温][F10054] | 在战斗阶段结算。Classic 被挡时伤害阻挡者左右的近邻。Foundry 无论是否被挡，都伤害攻击者正前及斜前的所有敌人，不伤塔。 |
| Retaliate | 反伤 | [503 倒刺链甲][C10208] | [503 倒刺链甲][F10208] | 被攻击时按反伤值伤害攻击者。战斗阶段外也能发生。即使自己被缴械或晕眩，仍能反伤。 |
| Reflect | 反弹 | — | [528 尖刺外壳][F11058] | 被指定或被攻击时，把本应承受的伤害转给施法者或攻击者。已经反弹过的伤害不会再次反弹。 |
| Quickstrike | 快攻 | — | [522 刺客暗影][F10085] | 战斗双方只有一方有快攻时，它先打。被这一击杀死的对手无法出手。[8 月补丁][quickstrike]将适用范围扩展到决斗等阶段外战斗。 |
| Pierce | 透甲 | [611 碧玉匕首][C10256] | [612 碧玉匕首][F10793] | 单位属性。使该单位的战斗伤害（Classic）或物理伤害（Foundry）绕过护甲。 |
| Piercing | 透甲 | [508 月蚀][C10007] | [509 月蚀][F10007] | 伤害性质。指定的这次伤害不受护甲减免，例如《月蚀》的每一段伤害。 |
| Feeble / Enfeeble | 虚弱 / 弱化 | — | [520 攻城梯][F10177]、[424 妮塔莎的守护][F10262] | 虚弱是受击者的状态，弱化是施加它。战斗阶段打在该单位上的攻击溢伤转给它所属方的塔。 |
| Trample | 践踏 | — | [518 半人马战行者][F10021] | 效果在攻击者身上。战斗阶段由它打出的攻击溢伤转给敌塔。 |
| Decay | 腐朽 | — | [620 寒冬飞龙][F10010] | 战斗时额外受伤，这部分伤害无视护甲。数值和持续时间看来源。 |

**看溢伤时先找效果在哪一边。** 4 攻打 1 血、无甲的敌人，敌人有虚弱，或攻击者有践踏，任一条件成立就能把多出的 3 点转给敌塔。攻城则按自己的数值计算，不依赖溢出多少。

## 生存与死亡

| 英文 | 简中 | Classic | Foundry | 规则与差异 |
| --- | --- | --- | --- | --- |
| Health | 生命 | [510 野蛮灵狼][C10112] | [511 攻城梯][F10177] | 单位承受伤害的生命值。受伤会跨回合保留。 |
| Armor | 护甲 | [504 伐木机][C10022] | [504 冥界亚龙][F10028] | Classic 对每个伤害来源分别减免。Foundry 按回合消耗并在回合开始时刷新，负甲放大第一次受到的伤害。[护甲改动][mechanics] |
| Regeneration | 恢复 | [505 魅惑魔女][C10036] | [505 树精卫士][F10056] | 战斗阶段按数值治疗，通常先恢复再判定死亡。Foundry 快攻提前击杀的单位来不及恢复。[结算修正][repeat] |
| Lifesteal | 吸血 | — | [517 弗拉迪米尔的祭品][F11017] | 在战斗中伤到其他单位且自己存活，按自身攻击值治疗。仅打塔不符合这个条件。 |
| Drain | 法力吸取 | — | [词表][F-Drain] | 词表定义为对一个单位施加腐朽、对另一个单位施加恢复。消耗敌方魔力的词条叫 Burn。 |
| Absorption | 吸取 | — | [文 亚巴顿][F10016] | 把即将受到的伤害转成等量治疗。亚巴顿的回光返照直接描述了这种效果。 |
| Damage Immunity / Damage Immune | 伤害免疫 | [507 亚巴顿][C10016] | [507 神圣干预][F10338] | 不承受伤害，仍可被惩处或杀戮。Foundry 的牌文也沿用 Damage Immunity。 |
| Combat Immune | 战斗免疫 | — | [文 幽魂权杖][F11031] | 免疫物理伤害。幽魂权杖把这一效果和非物理伤害翻倍写在一起。 |
| Spell Vulnerable | 易受法术伤害 | — | [文 幽魂权杖][F11031] | 受到的非物理伤害翻倍，按伤害类型判断。 |
| Death Shield | 免死护盾 | [506 不屈僵尸][C10090] | [506 冥魂大帝][F10991] | 将死时消耗护盾，以 1 点生命存活。最多持有一层，也能挡住惩处或杀戮。 |
| Condemn / Slay | 惩处 / 杀戮 | [408 巫妖][C10038] | [412 淘汰之刃][F10288] | Classic 可标记单位、强化或装备死亡。例如法术[《杀戮》][C10410]用的是 Condemn。Foundry 的 Slay 词条指直接击杀单位。 |
| Lethal to Heroes | 对英雄致命 | [词表][C-LethalToHeroes] | [529 一扫而空][F10344] | Classic 对受到该单位战斗伤害的英雄执行惩处。Foundry 对受到该单位物理伤害的英雄执行杀戮。 |
| Lethal to Creeps | 对小兵致命 | [词表][C-LethalToCreeps] | [词表][F-LethalToCreeps] | 与上一条同理，目标换成小兵。Foundry [调整《一扫而空》][lethal]后，这张牌只赋予对英雄致命。 |
| Soulbound | 灵魂束缚 | [512 米波][C10004] | [文 米波][F10004] | 携带者死亡时，所有兵线上的其他同名友军也死亡。Foundry 米波在技能中直接写出效果。 |

**护甲算例。** 2 甲单位本回合先后受到两次 3 点普通伤害。Classic 两次各损失 1 血，共失去 2 血。Foundry 第一次失去 1 血并耗尽护甲，第二次失去 3 血，共失去 4 血。Foundry 中护甲吸收的伤害仍可触发“造成伤害”，完全免疫的伤害则不能。[Valve 对伤害触发的说明][dealt]

## 目标与控制

读控制效果时，分别检查能否攻击、能否施法、能否使用主动技能、被动技能是否生效。Foundry 的控制动词通常持续到回合结束，牌文可改成一次行动、下一次战斗或其他时长。[默认时长][mechanics]

| 英文 | 简中 | Classic | Foundry | 规则与差异 |
| --- | --- | --- | --- | --- |
| Disarm / Disarmed | 缴械 / 被缴械 | [404 冰封禁制][C10277] | [404 冰封禁制][F10277] | 不能发动攻击。不会单独封住主动技能或反伤。 |
| Silence / Silenced | 沉默 / 被沉默 | [406 狂风][C10339] | [406 狂风][F10339]、[526 亚巴顿][F10016] | 不能使用自身或物品的主动技能。Classic 英雄不再提供同色出牌资格，Foundry 单位不能担任施法者。单独沉默不禁止攻击。 |
| Stun / Stunned | 晕眩 / 被晕眩 | [405 潮汐猎人][C10024] | [405 寒冬诅咒][F10011]、[525 亚巴顿][F10016] | 同时限制攻击、施法与主动技能。例外见 Foundry 亚巴顿，回光返照明确允许在晕眩或沉默中使用。[例外说明][strike] |
| Break | 破坏效果 | — | [文 幽冥剧毒][F10294] | 禁用被动技能。《幽冥剧毒》直接写出这一效果。 |
| Hex | 妖术 | — | [415 羊刀][F10930] | 把单位变成无法采取行动的形态。羊刀的效果持续两回合。 |
| Taunt | 嘲讽 | [403 腹语术][C10418] | [403 腹语术][F10418] | 使所有敌方近邻（Foundry 称毗邻敌人）把战斗目标改为嘲讽者。Foundry 的攻击箭头在移动或回合结束后重置。 |
| Not Targetable | 不可选为目标 | [词表][C-NotTargetable] | [词表][F-NotTargetable] | 法术和技能不能指定它为目标。词条没有限定是哪一方。 |
| Untargetable | 无法成为目标 | — | [508 驱逐][F10348] | 对手不能选择它为目标。这个限制本身不提供伤害免疫。 |
| Blocker | 阻碍者 | — | [523 巨石][F10980] | 不能移动、攻击、受到伤害或被法术和技能指定。《巨石》另写明战斗后移除。 |

**《寒冬诅咒》在两版中的结算不同。** [Classic][C10011] 先缴械目标，经过一次暂缓，再让它的友方近邻与它战斗。[Foundry][F10011] 先晕眩目标，再让近邻向它发动单向攻击。

## 位置与移动

| 英文 | 简中 | Classic | Foundry | 规则与差异 |
| --- | --- | --- | --- | --- |
| Allied Neighbors / Neighbors | 友方近邻 / 近邻 | [601 寒冬诅咒][C10011] | [601 寒冬诅咒][F10011] | 同一排紧挨着该单位的左、右两个位置上的友军。 |
| Enemy Neighbors / Adjacent Enemies | 敌方近邻 / 毗邻敌人 | [600 米波][C10004] | [600 米波][F10004] | Classic 取最近的三个敌方战位。Foundry 取正前方和它左右各一格的敌人。 |
| Blocked | 受阻碍 | — | [607 断骨长枪][F10738] | 当前战斗目标是敌方单位。Classic 在攻城和顺势的释义中也用到这个条件。 |
| Unblocked | 未受阻挡 / 未受阻碍 | [606 无人看管的火炮][C10162] | [606 斯温][F10054] | 当前战斗目标是塔，取决于攻击箭头。 |
| Unopposed | 未受反抗 | — | [628 穷追不舍][F10774] | 正对面没有敌方单位，取决于格子占用情况。 |
| Passed | 经过 | — | [627 寒冬飞龙][F10010] | 移动路径包括起点、终点及两者之间的所有格子，再按牌文筛选受影响的单位。 |
| Swap | 换位 | [文 相位鞋][C10203] | [418 相位鞋][F10203] | Classic 相位鞋要求与另一个友军交换位置。Foundry 相位鞋可直接选择空格，有单位时才交换。 |
| Push | 推移 | — | [414 原力法杖][F10928] | 把单位随机推到左边或右边相邻的空位。 |
| Bounce | 弹开 | — | [410 巨匠投手狗头人][F10753] | 小兵回手，英雄回泉水。受缠绕的单位不能被弹开。 |
| Root / Rooted | 缠绕 / 被缠绕 | — | [421 冰封禁制][F10277]、[515 钩网][F10252] | 禁止移动和弹开。只有移动效果的法术或技能不能指定该单位，另有其他效果时例外。 |
| Summon | 召唤 | [409 分则立][C10005] | [409 分则立][F10005] | 创建单位并直接放上场。Classic 词表写随机空位，Foundry 具体位置看牌文。 |
| Clone | 复制 | — | [422 天穹守望者][F11046] | 召唤该单位的副本。天穹守望者的技能还写明复制装备、持续两回合以及副本的部署限制。 |
| Devour | 吞噬 | — | [516 囚尸岭绝命斗士][F10083] | 覆盖另一单位时获得它的攻击和生命。由灵气赋予的属性不计入。[吞噬修正][devour] |
| Rapid Deployment / Rapid Deploy | 快速部署 | [610 瑞克斯][C10026] | [611 瑞克斯][F10026] | 阵亡后下一回合即可部署，省去通常在泉水等待的一整回合。Foundry 牌文仍写 Rapid Deployment。 |

**正面空着也可能被挡。** 假设单位站在第 3 格，对面第 3 格空着，第 4 格的敌人用嘲讽把它的攻击箭头引向自己。它满足 Unopposed，同时也满足 Blocked。对手从另一路施放《穷追不舍》时可以选它，但它不满足 Unblocked。

## 行动与手牌

| 英文 | 简中 | Classic | Foundry | 规则与差异 |
| --- | --- | --- | --- | --- |
| Get Initiative / Quickcast | 获得先手 / 快速施法 | [604 腰射][C10273] | [604 驱逐][F10348] | 结算后立即再行动一次。若用这次行动让过，Classic 保留先手到下一路，Foundry 保留到下一回合。 |
| Quick | 先攻 | [词表][C-Quick] | — | Classic 状态提示中的再行动。Foundry [早期预告][mechanics]也叫 Quick，存档中的词表和牌文改用 Quickcast。 |
| Chain | 连锁 | — | [词表][F-Chain] | 出牌后可接着行动，也可以结束连锁并把先手交给对方。这个词表条目不能代替 Quickcast 的让过规则。 |
| Scheme | 计谋 | — | [618 高地人投石器][F10310] | 每次自己让过都触发，例如《高地人投石器》增加攻城。 |
| Repeatable | 可重复 | — | [623 淘汰之刃][F10288] | 符合牌面条件时，同一回合可多次施放这张牌。 |
| Repeated | 重复 | — | [532 食人魔魔法师][F10043] | 表示这张牌此前已施放。重复施放仍结算牌效，只有首次会触发“打出一张牌”的效果。[重复施放修正][repeat] |
| Pulse | 暂缓 | [608 月蚀][C10007] | [609 月蚀][F10007] | 同一法术或技能的两个步骤之间，先更新持续效果、处理触发并清理死亡，再执行下一段。牌面可能只显示方框图标。 |
| Jump | 跳移 | — | [416 连环霜冻][F10318] | 为当前效果重新选择目标，方向和范围看牌文。 |
| Lock | 锁定 | [407 拖延战术][C10359] | [407 拖延战术][F10359] | 锁定的牌不能打出，每回合末锁定值减 1。Foundry 词表还说明锁定时向对手亮出。 |
| Revealed | 已亮出 / 亮出 | [词表][C-isRevealed] | [文 达摩克斯霹雳][F10353] | 双方都能看到这张牌。Foundry《达摩克斯霹雳》抽到时即亮出。 |
| Ephemeral | 瞬息 | — | [621 瞭望塔][F10194] | 这张牌如果在回合末仍在手中，就会消失。 |
| Mulch | 养料 | — | [519 活体护甲][F10617] | 打出时从自己牌库抽一张费用更低的牌。 |
| Hacks | 破解 | [词表][C-NumHacks] | [词表][F-NumHacks] | 界面提示这张牌的文字已被改写。 |

**看“重复”时要区分施放次数和伤害段数。** Foundry [《球状闪电》][F10538]本回合可重复施放，只有落到原来空着的格子才获得快速施法。[《连环霜冻》][F10318]是一次施放内反复跳移，段落之间用 Pulse 分隔。

## 效果与触发

| 英文 | 简中 | Classic | Foundry | 规则与差异 |
| --- | --- | --- | --- | --- |
| Active Ability / Active | 主动技能 / 主动 | [文 莱恩][C10060] | [文 米波][F10004] | 行动阶段由玩家主动发动。冷却图标旁的数字表示再次可用需要等待的回合数。Foundry 还会标明魔力费用。 |
| Play Effect | 出牌效果 | [602 高地人破坏者][C10092] | [602 倒刺链甲][F10208] | 打出该牌时的额外效果。Classic 词表以小兵为例，Foundry 物品也可带此标签。 |
| Enter Lane Effect | 进入兵线效果 | — | [文 天辉侍祭][F10935] | 每次部署或移入另一条兵线触发。同路换位不触发。 |
| Death Effect | 死亡效果 | [603 豺狼人殉道者][C10107] | [603 瑞克斯][F10026] | 单位死亡后触发。主动让它离场时要看效果是否造成死亡。 |
| Round Start | 回合开始 | — | [616 露娜][F10006] | 每回合部署完成后、行动开始前触发。 |
| After Combat | 战斗后 | — | [617 陈][F10017] | 战斗阶段结束后触发。 |
| Aura | 灵气 | [文 卓尔游侠][C10032] | [615 狼人][F10014] | 单位处于指定范围且符合条件时持续生效。Classic 卓尔游侠影响所有路，Foundry 狼人按距离给己方小兵加攻击。 |
| Minion | 随从 | — | [619 荣誉守卫][F10610] | 与友方英雄相邻时，该单位获得牌面写明的效果。例如荣誉守卫按相邻英雄数加攻击和护甲。普通非英雄单位叫 Creep。 |
| Give / Gain | 给予 / 获得 | [文 无光之盾][C10287] | [417 半人马战行者][F10021] | 给予目标或让自身获得效果。Classic 看牌面期限。Foundry 默认持续一回合，牌面注明其他时长或“永久”时按牌面结算。 |
| Modify | 修改 | [401 钢背兽][C10030] | [401 超强力量2][F10769] | 永久改动目标，英雄死亡后仍保留。Foundry 仅在《超强力量2》这条存档牌文中找到该编号，其他牌常直接写 permanently。 |
| Enchantment / Enchant | 魔咒 / 附魔 | — | [3 食人魔魔法师][F10043]、[626 破碎时间轴][F10148] | 前者是附着在塔、施法者或单位上的效果，后者是施加它的动作。持续到被驱散或满足牌面移除条件。 |
| Dispel | 驱散 | — | [419 封神之刃][F10263] | 移除魔咒，具体移除对象和数量由牌面决定。 |
| Purge | 净化 | [402 无光之盾][C10287] | [402 驱逐][F10348] | 按牌文移除修改和临时效果。不会治疗伤势，也不抹去原生技能、装备或外部灵气。留意牌面是否只移除对手施加的效果。 |
| Focus | 集中 | — | [词表][F-Focus] | **词表明确标为 UNUSED（未启用）**。设计为下次施法时，按集中数对生命最低的毗邻敌人逐次造成 1 点透甲伤害。 |

## 卡牌与资源

| 英文 | 简中 | Classic | Foundry | 规则与差异 |
| --- | --- | --- | --- | --- |
| Unit | 单位 | [607 冰封禁制][C10277] | [608 冰封禁制][F10277] | 占据战位的英雄或小兵。塔不算单位。 |
| Hero | 英雄 | [0 决斗][C10341] | [0 决斗][F10341] | 可以装备物品、支持本路施法的单位。死亡后回泉水，通常给对手 5 赏金。 |
| Creep | 小兵 | [1 叛乱煽动者][C10084] | [1 狼人][F10014] | 非英雄单位。通常不能装备物品，死亡后不自动重新部署，基础赏金为 1。 |
| Tower | 塔 | [2 无人看管的火炮][C10162] | [2 破碎时间轴][F10148] | 各路需要保护或摧毁的建筑。某些牌可以直接指定塔或给塔附加效果。 |
| Fountain | 泉水 | [300 脱逃路线][C10176] | [300 重出江湖][F10618] | 英雄回到此处时恢复生命并清除临时效果。正常阵亡的英雄会在此等待一整回合。 |
| Spell | 法术 | [4 食人魔魔法师][C10043] | [4 食人魔魔法师][F10043] | 打出时执行一次牌面效果，如造成伤害、抽牌、召唤或修改单位。 |
| Improvement / Tower Enchantment | 强化 / 塔魔咒 | [3 帕格纳][C10048] | [文 破碎时间轴][F10148] | 给塔或兵线附加持续效果，不占战位。Classic 的强化可以跨兵线打出。Foundry 的塔魔咒属于魔咒，牌面常写 Enchant Tower。 |
| Cross Lane | 跨兵线 | [文 偷袭][C10328] | [624 米波][F10004] | Classic 从当前行动路支付并提供英雄条件，可打到其他路。Foundry 能影响施法者所在路以外的兵线，范围仍看牌文。 |
| Spectralcaster | 光谱法师 | — | [文 通灵手术][F10807] | 能施放任意颜色的卡牌。《通灵手术》使用简写 Spectral（光谱）。 |
| Mana | 魔力 | [511 五星连珠][C10334] | [513 帕格纳][F10048] | Classic 各塔分别提供，打出物品以外的牌时支付。Foundry 每位玩家的三路共用一个魔力池，出牌和使用主动技能都可能消耗魔力。[魔力调整][mechanics] |
| Max Mana | 最大魔力 | — | [512 玫叶德鲁伊][F10117] | 增加上限时加入充满的魔力格，减少上限时优先移除空格。 |
| Burn | 燃烧 | — | [411 帕格纳][F10048] | 消耗敌方玩家的魔力，不涉及单位生命。 |
| Bounty | 赏金 | [500 追踪术][C10416] | [500 赏金猎人][F10783] | 单位死亡时对手得到的金钱。Classic 的 Bounty Modified（赏金已修改）和 Foundry 的带数值赏金提示表示该值有改动。 |
| Tracked | 被追踪 | — | [524 赏金猎人][F10783] | 赏金猎人的追踪提高目标的赏金，且该赏金猎人攻击目标时造成额外伤害。 |
| Pillager | 掠夺者 | — | [521 索尔拉可汗][F10058] | 每当该单位伤害敌塔，就从对手处偷取 2 金钱。 |
| Item | 物品 | [5 封神之刃][C10263] | [5 封神之刃][F10263] | 可在商店购买的装备或消耗品。 |
| Weapon Item / Armor Item / Accessory Item | 武器物品 / 防具物品 / 配件物品 | [词表][C-WeaponItem] | [词表][F-WeaponItem] | Classic 分别占据武器、防具、配件栏，对应攻击、护甲和生命。Foundry 词表残留旧分栏，后期改为任意两件不同物品。[装备补丁][items] |
| No Equipped Item Restriction | 无物品装备限制 | [词表][C-NoEquipmentRestriction] | [词表][F-NoEquipmentRestriction] | 提示该英雄可装备任意数量的物品。只描述有这项特性的英雄。 |
| Cursed | 被诅咒 | — | [625 劣魔芒果][F10824] | 这件物品被其他物品替换时会销毁。 |
| Consumable | 消耗品 | [词表][C-ConsumableItem] | [词表][F-ConsumableItem] | 一次性使用，不占装备位。Classic 可在无英雄的路使用且不花魔力。Foundry 的[多色施法实验][multi]要求本路有英雄，词表仍保留旧说法。 |
| Gold Cost | 金钱消耗 | [词表][C-Inspect_GoldCost] | [词表][F-Inspect_GoldCost] | 购买物品的价格。买下后打出不再扣金钱。Classic 也不花魔力，Foundry 另看魔力费用。 |
| Signature Card | 专属卡 | [词表][C-Inspect_IncludedBy] | [词表][F-Inspect_IncludedBy] | 随指定英雄自动加入牌组的卡牌。 |
| Set Info | 套牌详情 | [词表][C-Inspect_Rarity] | [词表][F-Inspect_Rarity] | 显示所属系列和稀有度。词表有 Basic 基本、Common 普通、Uncommon 非普通、Rare 稀有，Foundry 另有 Epic 史诗。 |

## 阶段与附加标签

两版词表都把前四个时点归入 **Lane Phases（兵线阶段）**，后两个归入 **Round Phases（回合阶段）**。Classic 逐路行动，Foundry 各路共用行动阶段。表中的阶段描述指触发时点，具体先后还要看卡面。[Valve 对跨路行动的说明][mechanics]

| 英文 | 简中 | Classic | Foundry | 规则与差异 |
| --- | --- | --- | --- | --- |
| Before the Action Phase | 行动阶段前 | [200 露娜][C10006] | [200 不安恶灵][F10904] | 开始轮流行动之前。Foundry 的 Round Start 明确指定在部署之后。 |
| Action Phase | 行动阶段 | [词表][C-ActionPhase] | [201 特蕾丝汀的战旗][F10385] | 玩家轮流出牌、发动技能或让过，连续两次让过后进入战斗。 |
| Combat Phase | 战斗阶段 | [203 废话少说！][C10326] | [203 斯温][F10054] | 单位按战斗目标出击，结算该阶段的伤害和其他效果。 |
| After the Combat Phase | 战斗阶段后 | [202 叛乱煽动者][C10084] | [202 继续前进][F10826] | 本次战斗结束后的触发时点。Foundry 也有简写 After Combat。 |
| Shopping Phase | 购物阶段 | [205 Gold Rush][C7010] | [词表][F-ShoppingPhase] | 花金钱购买物品。Classic 英文牌文只有 Gold Rush 和 Mana Boost 两条模式文本带此编号。 |
| Deployment Phase | 部署阶段 | [204 剧毒术士][C10001] | [词表][F-DeploymentPhase] | 安排可部署的英雄和兵线小兵。[Foundry 部署说明][deployment]还介绍了固定战位和顶替规则。 |

### 牌面另有写法

以下词在牌面有明确用途，检索 `[g:` 容易漏掉。它们不另计入 120 个标题。

| 英文 | 简中 | 在哪里看 |
| --- | --- | --- |
| Equip Effect | 装备效果 | Classic [碧玉匕首][C10256]在装备时净化。Foundry [同名物品][F10793]改用 Play Effect。 |
| Quicken | 加速 | Classic [莱恩的死亡之指][C10060]在使用后缩短 1 回合冷却，最低为 1。它不授予额外行动。 |
| Deploy | 部署 | Foundry [赏金猎人][F10783]部署时检查目标是否为英雄，符合条件就追踪。 |
| Combat | 战斗 | Foundry [投石机][F10161]用此标签标出战斗时对塔造成的伤害。Battle 则描述单位之间的战斗。 |
| Cooldown / Refresh | 冷却时间 / 刷新 | [刷新球][F11022]使装备者的冷却归零。加速只缩短冷却。 |
| Charge / Charges | 能量 | [露娜][F10006]为[月蚀][F10007]积累能量，月蚀按能量数重复伤害。 |
| Caster / Combat Target | 施法者 / 战斗目标 | [达摩克斯霹雳][F10353]按施法者当前的攻击目标结算，可能打中塔。 |
| Faction | 阵营 | [红雾攻城大师][F10729]按阵营筛选友军。[见异思迁][F10613]能交换小兵的阵营和颜色。 |

客户端还会注明效果来源。例如 Passive Ability（被动技能）无需主动发动，Reactive Ability（反应性技能）在特定事件发生时触发，Continuous Effect（持续效果）在条件成立期间生效，Spell Effect（法术效果）标识法术带来的影响。见[英文提示](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_english.txt#L1374-L1381)和[简中提示](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_schinese.txt#L1368-L1375)。

### 阵营标签

Foundry 的[英文界面][ui-en]和[简中界面][ui-zh]列出了以下阵营标签。牌文还直接标出了 [Hound 猎犬][F10906]。阵营用于筛选对象，不会单独赋予同一套技能。

| 英文 | 简中 | 英文 | 简中 |
| --- | --- | --- | --- |
| Bronze Legion | 古铜军团 | Revtel | 瑞文泰尔 |
| Court of Ristul | 瑞斯托王庭 | Rumusque Faithful | 鲁姆斯克信徒 |
| Keeper of the Ancients | 遗迹守卫 | The S.O.L.K. | 基共会 |
| Marrowfell Hunters | 断骨猎手 | Tyler Estate | 泰勒庄园 |
| Quorum of Weeping Rose | 悲玫城评议团 | Veiled Sisterhood | 魅影之纱姐妹会 |
| Red Mist | 红雾 | Vhoul Rebellion | 豺狼人叛军 |
| Citizen of Quoidge | 囚尸岭公民 | Zombie | 僵尸 |
| Greevil | 贪魔 | factionless | 无阵营 |

## 棱镜前线对照

以下对照用于读本仓库的牌面。棱镜前线规则见[关键词浮层](../ui/CardKeywords.cs)、[回合流程](规则引擎.md#从部署到回合结束)和[破阵结算](规则引擎.md#破阵的结算顺序)。

| Artifact | 棱镜前线 | 读牌时要注意 |
| --- | --- | --- |
| Quickcast 快速施法 | 迅捷 | 都能继续行动。本作默认由本轮最先让过者取得下轮先手，[塔技能“抢先”](规则引擎.md#塔技能)不改动该记录。 |
| Siege 攻城 | 攻城 | 本作攻击随从时才额外伤害基地，攻击英雄不触发。 |
| Cleave 顺势 | 顺劈 | 本作以实际被攻击的敌军为中心，伤害它左右的敌军。斜攻时尤其要区分攻击者和目标的位置。 |
| Feeble 虚弱 | 羸弱 | 本作出击和决斗的攻击溢伤转给基地，法术、反击和顺劈等直接伤害不转移。 |
| Pierce、Piercing 透甲 | 穿刺 | 本作穿刺绕过护甲，仍能被圣盾挡住。 |
| Death Shield 免死护盾 | 圣盾 | 免死护盾在将死时救命。本作圣盾抵挡一次伤害，挡不住直接消灭。 |
| Silence 沉默 | 沉默 | 本作会清除附魔、禁用单位能力。被沉默的英雄仍能解锁同色手牌。 |
| Creep 小兵 | 随从 | 本作随从是单位类型。Foundry 的 Minion 虽也译为随从，却指与英雄相邻的条件效果。 |
| Bounce 弹开 | 弹回 | 本作英雄下轮可部署、普通随从回手、衍生随从消散。详见[弹回规则](规则引擎.md#弹回)。 |

## 来源与复核

数据来自 SteamTracking 保存的 Valve 客户端文本，链接固定到本次读取的提交。版本用各自的 `steam.inf` 核对。两版的规则对照以英文词条为基础，简中用来核对游戏内译名，改动记录见各条旁的 Valve 公告。

| 客户端快照 | 词表 | 英文牌文 | 简中牌文 |
| --- | --- | --- | --- |
| [Classic · 2021-04-21 · 6500791](https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/steam.inf) | [英文](https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_english.txt) · [简中](https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_schinese.txt) | [00](https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_00_english.txt) · [01](https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt) | [00](https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_00_schinese.txt) · [01](https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt) |
| [Foundry · 2021-03-12 · 6414534](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/steam.inf) | [英文](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_english.txt) · [简中](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_schinese.txt) | [00](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_00_english.txt) · [01](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt) | [00](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_00_schinese.txt) · [01](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt) |

| 版本 | 词表标题键 | 去重英文标题 | 英文牌文记录 | 其中带标记 | 标记出现总次数 | 不同标记编号 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Classic | 72 | 63 | 410 | 360 | 921 | 46 |
| Foundry | 129 | 110 | 766 | 670 | 1,898 | 87 |

1. **标题统计**取 `DCG_Glossary_*_Title`，去掉图标、数值占位符及其括号，按完整英文标题去重。相同的 Mana 只计一次，Stun 和 Stunned 保留两个标题，表内放在同一行。阶段按时点拆开，提示数值的变体并回主词。标题数与独立玩法数量不能画等号。
2. **牌文统计**合并每版 00、01 中的英文 `CardText_数字`，按正则 `\[g:(\d+)\[` 抓取全部编号，包含嵌套标记。保留空牌文记录、技能、变体和测试卡，排除 `CardEffect`、`CardModification` 等重复说明。记录数不能用来推算可构筑卡牌数量。
3. **编号只在版内使用**。例如 Classic 的 508 是 Piercing，Foundry 的 508 是 Untargetable。Foundry 的[多重施法][F10043]将 623 嵌在 532 内，[最大魔力][F10117]将 513 嵌在 512 内。只抓最外层会漏掉标记。
4. **简中另行比对**。Classic 简中有 45 种标记，缺少英文中带 205 的两条模式文本。Foundry 简中有 88 种标记，其中 [石堂城典范的简中牌文](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1274)把“回合开始”标为 66086，[同一记录的英文版][F11045]为 616，两者合并为 Round Start。
5. **适用范围**为上述快照的词表和牌文标记。词表可能保留旧版定义、开发中的效果或仅供界面显示的文案。表中例卡证明该文本存在，不能据此断定它进入过正式构筑。没有逐张在客户端实测。

[mechanics]: https://store.steampowered.com/news/app/583950/view/3487417872003751629
[deployment]: https://store.steampowered.com/news/app/583950/view/2217402051955024402
[strike]: https://store.steampowered.com/news/app/1269260/view/2931239083846419672
[quickstrike]: https://store.steampowered.com/news/app/1269260/view/2890702879770175277
[repeat]: https://store.steampowered.com/news/app/1269260/view/2543919999019760616
[lethal]: https://store.steampowered.com/news/app/1269260/view/4711287564960104806
[dealt]: https://store.steampowered.com/news/app/1269260/view/2493253870644467246
[devour]: https://store.steampowered.com/news/app/1269260/view/2760094685599482774
[items]: https://store.steampowered.com/news/app/1269260/view/2951510987420547526
[multi]: https://store.steampowered.com/news/app/1269260/view/2959388481797802730
[ui-en]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_english.txt#L67-L82
[ui-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_schinese.txt#L65-L80

[C-ActionPhase]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_english.txt#L35-L36
[C-ConsumableItem]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_english.txt#L28-L29
[C-Inspect_GoldCost]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_english.txt#L85-L86
[C-Inspect_IncludedBy]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_english.txt#L83-L84
[C-Inspect_Rarity]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_english.txt#L87-L88
[C-LethalToCreeps]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_english.txt#L127-L128
[C-LethalToHeroes]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_english.txt#L129-L130
[C-NoEquipmentRestriction]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_english.txt#L139-L140
[C-NotTargetable]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_english.txt#L145-L146
[C-NumHacks]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_english.txt#L137-L138
[C-Quick]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_english.txt#L151-L152
[C-WeaponItem]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_english.txt#L22-L27
[C-isRevealed]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_english.txt#L141-L142
[C10001]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L7
[C10004]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L17
[C10005]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L24
[C10006]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L26
[C10007]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L31
[C10011]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L38
[C10016]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L45
[C10022]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L66
[C10024]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L77
[C10026]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L85
[C10030]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L100
[C10032]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L111
[C10036]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L120
[C10038]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L125
[C10043]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L129
[C10048]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L148
[C10054]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L163
[C10060]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L184
[C10084]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L247
[C10090]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L259
[C10092]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L266
[C10102]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L285
[C10107]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L295
[C10112]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L305
[C10162]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L412
[C10176]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L452
[C10203]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L504
[C10208]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L521
[C10256]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L632
[C10263]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L648
[C10273]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L672
[C10277]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L681
[C10287]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L694
[C10326]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L782
[C10328]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L788
[C10334]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L798
[C10339]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L808
[C10341]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L813
[C10359]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L842
[C10410]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L897
[C10416]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L909
[C10418]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt#L914
[C7010]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_00_english.txt#L29
[F-Chain]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_english.txt#L202-L203
[F-ConsumableItem]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_english.txt#L28-L29
[F-DeploymentPhase]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_english.txt#L42-L43
[F-Drain]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_english.txt#L264-L265
[F-Focus]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_english.txt#L122-L123
[F-Inspect_GoldCost]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_english.txt#L108-L109
[F-Inspect_IncludedBy]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_english.txt#L106-L107
[F-Inspect_Rarity]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_english.txt#L110-L111
[F-LethalToCreeps]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_english.txt#L155-L156
[F-NoEquipmentRestriction]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_english.txt#L167-L168
[F-NotTargetable]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_english.txt#L173-L174
[F-NumHacks]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_english.txt#L165-L166
[F-ShoppingPhase]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_english.txt#L44-L45
[F-SneakAttack]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_english.txt#L58-L59
[F-WeaponItem]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_english.txt#L22-L27
[F10004]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L8
[F10005]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L18
[F10006]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L21
[F10007]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L28
[F10010]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L31
[F10011]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L38
[F10014]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L41
[F10016]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L2166
[F10017]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L56
[F10021]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L80
[F10026]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L115
[F10028]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L2064
[F10036]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L157
[F10043]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L170
[F10048]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L190
[F10054]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L206
[F10056]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L213
[F10058]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L220
[F10083]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L327
[F10085]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L332
[F10117]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L433
[F10148]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L495
[F10161]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L527
[F10177]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L585
[F10194]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L631
[F10203]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L642
[F10208]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L661
[F10223]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L698
[F10252]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L733
[F10262]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L744
[F10263]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L752
[F10277]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L781
[F10288]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L794
[F10294]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L2072
[F10310]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L843
[F10318]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L861
[F10338]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L896
[F10339]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L900
[F10341]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L907
[F10344]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L913
[F10348]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L917
[F10353]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L927
[F10359]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L937
[F10385]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L974
[F10418]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1009
[F10538]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1041
[F10610]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1087
[F10613]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1106
[F10617]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1119
[F10618]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1123
[F10729]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1423
[F10738]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1456
[F10753]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1496
[F10769]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1551
[F10774]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1567
[F10783]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1603
[F10793]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1644
[F10807]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1691
[F10824]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1726
[F10826]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L2296
[F10904]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L2453
[F10906]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1730
[F10928]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1749
[F10930]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1756
[F10935]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1766
[F10980]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1892
[F10991]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1918
[F11017]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L1995
[F11022]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L2015
[F11031]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L2048
[F11045]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L2110
[F11046]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L2114
[F11058]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt#L2147
