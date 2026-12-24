---
title: Artifact 关键词调研
date: 2026-12-15
tags: Artifact, Classic, Foundry, 关键词, 卡牌规则
---

# Artifact 关键词调研

这份中英对照表覆盖 Valve《Artifact Classic》（1.0）和《Artifact Foundry》（2.0）的客户端词汇表，并用卡牌、技能和物品文本逐项核对。**两版合计 120 个不同的英文标题**，包括状态、动作、阶段和界面提示。Classic 有 63 个，Foundry 有 110 个，其中 53 个同名。

查牌时先认版本，再看效果作用于谁。例如 Foundry 的 **Quickcast（快速施法）**让玩家再行动一次，**Quickstrike（快攻）**让单位在交战中先出手，**Rapid Deploy（快速部署）**让阵亡英雄下一回合就能回来。

**查表**　[战斗与伤害](#战斗与伤害) · [生存与死亡](#生存与死亡) · [目标与控制](#目标与控制) · [位置与移动](#位置与移动) · [行动与手牌](#行动与手牌) · [效果与触发](#效果与触发) · [卡牌与资源](#卡牌与资源) · [阶段与附加标签](#阶段与附加标签) · [棱镜前线对照](#棱镜前线对照) · [来源与复核](#来源与复核)

- **中文关键词**按客户端简中词表列出。例卡后的中文链接保留牌面写法。例如词表写“晕眩”，Foundry《寒冬诅咒》的牌面写“眩晕”。
- 点击**编号和牌名**看英文原文，点击旁边的**中文标记**看同一条简中牌文。例如 [502 斯温][F10054] · [顺势][F10054-zh] 对应 `[g:502[Cleave]]` 和 `[g:502[顺势]]`。
- **文**表示直接描述效果，没有独立编号。**词表**链接到客户端的术语解释。**—** 表示该版未找到对应的独立标题或标记。两版名称不同时先列 Classic，再列 Foundry。

## 战斗与伤害

**攻城和顺势都改过触发条件。** 例如一个 4 攻、2 攻城的单位直击无甲塔，且没有其他效果。Classic 对塔造成 4 点伤害，Foundry 的普通攻击和攻城分别打 4 点和 2 点，合计 6 点。若敌人挡在前面，两版都能在攻击敌人的同时对塔造成 2 点攻城伤害。[Valve《Mechanics!》][mechanics]

| 中文关键词 | 英文 | Classic | Foundry | 规则与差异 |
| --- | --- | --- | --- | --- |
| **攻击** | Attack | [509 斯温][C10054] · [攻击][C10054-zh] | [510 断骨长枪][F10738] · [攻击][F10738-zh] | 单位的攻击数值。Foundry 文字通常用图标表示，出手动作用 Strike（发动攻击）描述。 |
| **战斗** | Battle | [400 决斗][C10341] · [战斗][C10341-zh] | [400 决斗][F10341] · [战斗][F10341-zh] | 两单位相互战斗时，通常同时按攻击值互击。法术也能在战斗阶段外发起战斗。 |
| **发动攻击** | Strike | — | [423 寒冬诅咒][F10011] · [发动攻击][F10011-zh] | 由一个单位向目标打出一击，默认等于攻击值，牌面可指定其他数值。只在发动攻击（Strike）时触发的效果不会因顺势或反伤触发。[术语调整][strike] |
| **偷袭** | Sneak Attack | — | [英文词表][F-SneakAttack] · [中文][F-SneakAttack-zh] | 单向战斗，按攻击值伤害目标，仍计算护甲、反伤、透甲。Classic 卡牌[《偷袭》][C10328]（[中文][C10328-zh]）使用的是战斗（Battle）。 |
| **战斗伤害** / **物理伤害** | Battle Damage / Physical Damage | [609 叛乱煽动者][C10084] · [战斗伤害][C10084-zh] | [610 魅惑魔女][F10036] · [物理伤害][F10036-zh] | Classic 指战斗中分配的伤害。Foundry 明列攻击、顺势、攻城、反伤四种物理伤害。牌效也能让单位造成这类伤害。 |
| **攻城** | Siege | [501 雷肤兽群][C10102] · [攻城][C10102-zh] | [501 红雾巨锤][F10223] · [攻城][F10223-zh] | 战斗阶段额外对敌塔造成指定伤害。Classic 要求被单位阻挡，Foundry 无此要求。 |
| **顺势** | Cleave | [502 斯温][C10054] · [顺势][C10054-zh] | [502 斯温][F10054] · [顺势][F10054-zh] | 在战斗阶段结算。Classic 被挡时伤害阻挡者左右的近邻。Foundry 无论是否被挡，都伤害攻击者正前及斜前的所有敌人，不伤塔。 |
| **反伤** | Retaliate | [503 倒刺链甲][C10208] · [反伤][C10208-zh] | [503 倒刺链甲][F10208] · [反伤][F10208-zh] | 被攻击时按反伤值伤害攻击者。战斗阶段外也能发生。即使自己被缴械或晕眩，仍能反伤。 |
| **反弹** | Reflect | — | [528 尖刺外壳][F11058] · [反弹][F11058-zh] | 被指定或被攻击时，把本应承受的伤害转给施法者或攻击者。已经反弹过的伤害不会再次反弹。 |
| **快攻** | Quickstrike | — | [522 刺客暗影][F10085] · [快攻][F10085-zh] | 战斗双方只有一方有快攻时，它先打。被这一击杀死的对手无法出手。[8 月补丁][quickstrike]将适用范围扩展到决斗等阶段外战斗。 |
| **透甲** | Pierce | [611 碧玉匕首][C10256] · [透甲][C10256-zh] | [612 碧玉匕首][F10793] · [透甲][F10793-zh] | 单位属性。使该单位的战斗伤害（Classic）或物理伤害（Foundry）绕过护甲。 |
| **透甲** | Piercing | [508 月蚀][C10007] · [透甲][C10007-zh] | [509 月蚀][F10007] · [透甲][F10007-zh] | 伤害性质。指定的这次伤害不受护甲减免，例如《月蚀》的每一段伤害。 |
| **虚弱** / **弱化** | Feeble / Enfeeble | — | [520 攻城梯][F10177] · [虚弱][F10177-zh]<br>[424 妮塔莎的守护][F10262] · [弱化][F10262-zh] | 虚弱是受击者的状态，弱化是施加它。战斗阶段打在该单位上的攻击溢伤转给它所属方的塔。 |
| **践踏** | Trample | — | [518 半人马战行者][F10021] · [践踏][F10021-zh] | 效果在攻击者身上。战斗阶段由它打出的攻击溢伤转给敌塔。 |
| **腐朽** | Decay | — | [620 寒冬飞龙][F10010] · [腐朽][F10010-zh] | 战斗时额外受伤，这部分伤害无视护甲。数值和持续时间看来源。 |

**看溢伤时先找效果在哪一边。** 4 攻打 1 血、无甲的敌人，敌人有虚弱，或攻击者有践踏，任一条件成立就能把多出的 3 点转给敌塔。攻城则按自己的数值计算，不依赖溢出多少。

## 生存与死亡

| 中文关键词 | 英文 | Classic | Foundry | 规则与差异 |
| --- | --- | --- | --- | --- |
| **生命** | Health | [510 野蛮灵狼][C10112] · [生命][C10112-zh] | [511 攻城梯][F10177] · [生命][F10177-zh] | 单位承受伤害的生命值。受伤会跨回合保留。 |
| **护甲** | Armor | [504 伐木机][C10022] · [护甲][C10022-zh] | [504 冥界亚龙][F10028] · [护甲][F10028-zh] | Classic 对每个伤害来源分别减免。Foundry 按回合消耗并在回合开始时刷新，负甲放大第一次受到的伤害。[护甲改动][mechanics] |
| **恢复** | Regeneration | [505 魅惑魔女][C10036] · [恢复][C10036-zh] | [505 树精卫士][F10056] · [恢复][F10056-zh] | 战斗阶段按数值治疗，通常先恢复再判定死亡。Foundry 快攻提前击杀的单位来不及恢复。[结算修正][repeat] |
| **吸血** | Lifesteal | — | [517 弗拉迪米尔的祭品][F11017] · [吸血][F11017-zh] | 在战斗中伤到其他单位且自己存活，按自身攻击值治疗。仅打塔不符合这个条件。 |
| **法力吸取** | Drain | — | [英文词表][F-Drain] · [中文][F-Drain-zh] | 词表定义为对一个单位施加腐朽、对另一个单位施加恢复。消耗敌方魔力的词条叫燃烧（Burn）。 |
| **吸取** | Absorption | — | [文 亚巴顿][F10016] · [中文][F10016-zh] | 把即将受到的伤害转成等量治疗。亚巴顿的回光返照直接描述了这种效果。 |
| **伤害免疫** | Damage Immunity / Damage Immune | [507 亚巴顿][C10016] · [伤害免疫][C10016-zh] | [507 神圣干预][F10338] · [伤害免疫][F10338-zh] | 不承受伤害，仍可被惩处或杀戮。Foundry 的牌文也沿用 Damage Immunity。 |
| **战斗免疫** | Combat Immune | — | [文 幽魂权杖][F11031] · [中文][F11031-zh] | 免疫物理伤害。幽魂权杖把这一效果和非物理伤害翻倍写在一起。 |
| **易受法术伤害** | Spell Vulnerable | — | [文 幽魂权杖][F11031] · [中文][F11031-zh] | 受到的非物理伤害翻倍，按伤害类型判断。 |
| **免死护盾** | Death Shield | [506 不屈僵尸][C10090] · [免死护盾][C10090-zh] | [506 冥魂大帝][F10991] · [免死护盾][F10991-zh] | 将死时消耗护盾，以 1 点生命存活。最多持有一层，也能挡住惩处或杀戮。 |
| **惩处** / **杀戮** | Condemn / Slay | [408 巫妖][C10038] · [惩处][C10038-zh] | [412 淘汰之刃][F10288] · [杀戮][F10288-zh] | Classic 可标记单位、强化或装备死亡。例如法术[《杀戮》][C10410]（[中文][C10410-zh]）用的是惩处（Condemn）。Foundry 的 Slay 词条指直接击杀单位。 |
| **对英雄致命** | Lethal to Heroes | [英文词表][C-LethalToHeroes] · [中文][C-LethalToHeroes-zh] | [529 一扫而空][F10344] · [对英雄致命][F10344-zh] | Classic 对受到该单位战斗伤害的英雄执行惩处。Foundry 对受到该单位物理伤害的英雄执行杀戮。 |
| **对小兵致命** | Lethal to Creeps | [英文词表][C-LethalToCreeps] · [中文][C-LethalToCreeps-zh] | [英文词表][F-LethalToCreeps] · [中文][F-LethalToCreeps-zh] | 与上一条同理，目标换成小兵。Foundry [调整《一扫而空》][lethal]后，这张牌只赋予对英雄致命。 |
| **灵魂束缚** | Soulbound | [512 米波][C10004] · [灵魂束缚][C10004-zh] | [文 米波][F10004] · [中文][F10004-zh] | 携带者死亡时，所有兵线上的其他同名友军也死亡。Foundry 米波在技能中直接写出效果。 |

**护甲算例。** 2 甲单位本回合先后受到两次 3 点普通伤害。Classic 两次各损失 1 血，共失去 2 血。Foundry 第一次失去 1 血并耗尽护甲，第二次失去 3 血，共失去 4 血。Foundry 中护甲吸收的伤害仍可触发“造成伤害”，完全免疫的伤害则不能。[Valve 对伤害触发的说明][dealt]

## 目标与控制

读控制效果时，分别检查能否攻击、能否施法、能否使用主动技能、被动技能是否生效。Foundry 的控制动词通常持续到回合结束，牌文可改成一次行动、下一次战斗或其他时长。[默认时长][mechanics]

| 中文关键词 | 英文 | Classic | Foundry | 规则与差异 |
| --- | --- | --- | --- | --- |
| **缴械** / **被缴械** | Disarm / Disarmed | [404 冰封禁制][C10277] · [缴械][C10277-zh] | [404 冰封禁制][F10277] · [缴械][F10277-zh] | 不能发动攻击。不会单独封住主动技能或反伤。 |
| **沉默** / **被沉默** | Silence / Silenced | [406 狂风][C10339] · [沉默][C10339-zh] | [406 狂风][F10339] · [沉默][F10339-zh]<br>[526 亚巴顿][F10016] · [被沉默][F10016-zh] | 不能使用自身或物品的主动技能。Classic 英雄不再提供同色出牌资格，Foundry 单位不能担任施法者。单独沉默不禁止攻击。 |
| **晕眩** / **被晕眩** | Stun / Stunned | [405 潮汐猎人][C10024] · [晕眩][C10024-zh] | [405 寒冬诅咒][F10011] · [眩晕][F10011-zh]<br>[525 亚巴顿][F10016] · [被眩晕][F10016-zh] | 同时限制攻击、施法与主动技能。例外见 Foundry 亚巴顿，回光返照明确允许在晕眩或沉默中使用。[例外说明][strike] |
| **破坏效果** | Break | — | [文 幽冥剧毒][F10294] · [中文][F10294-zh] | 禁用被动技能。《幽冥剧毒》直接写出这一效果。 |
| **妖术** | Hex | — | [415 羊刀][F10930] · [妖术][F10930-zh] | 把单位变成无法采取行动的形态。羊刀的效果持续两回合。 |
| **嘲讽** | Taunt | [403 腹语术][C10418] · [嘲讽][C10418-zh] | [403 腹语术][F10418] · [嘲讽][F10418-zh] | 使所有敌方近邻（Foundry 称毗邻敌人）把战斗目标改为嘲讽者。Foundry 的攻击箭头在移动或回合结束后重置。 |
| **不可选为目标** | Not Targetable | [英文词表][C-NotTargetable] · [中文][C-NotTargetable-zh] | [英文词表][F-NotTargetable] · [中文][F-NotTargetable-zh] | 法术和技能不能指定它为目标。词条没有限定是哪一方。 |
| **无法成为目标** | Untargetable | — | [508 驱逐][F10348] · [无法成为目标][F10348-zh] | 对手不能选择它为目标。这个限制本身不提供伤害免疫。 |
| **阻碍者** | Blocker | — | [523 巨石][F10980] · [阻碍者][F10980-zh] | 不能移动、攻击、受到伤害或被法术和技能指定。《巨石》另写明战斗后移除。 |

**《寒冬诅咒》在两版中的结算不同。** [Classic][C10011]（[中文][C10011-zh]）先缴械目标，经过一次暂缓，再让它的友方近邻与它战斗。[Foundry][F10011]（[中文][F10011-zh]）先晕眩目标，再让近邻向它发动单向攻击。

## 位置与移动

| 中文关键词 | 英文 | Classic | Foundry | 规则与差异 |
| --- | --- | --- | --- | --- |
| **友方近邻** / **近邻** | Allied Neighbors / Neighbors | [601 寒冬诅咒][C10011] · [友方近邻][C10011-zh] | [601 寒冬诅咒][F10011] · [近邻][F10011-zh] | 同一排紧挨着该单位的左、右两个位置上的友军。 |
| **敌方近邻** / **毗邻敌人** | Enemy Neighbors / Adjacent Enemies | [600 米波][C10004] · [敌方近邻][C10004-zh] | [600 米波][F10004] · [毗邻敌人][F10004-zh] | Classic 取最近的三个敌方战位。Foundry 取正前方和它左右各一格的敌人。 |
| **受阻碍** | Blocked | — | [607 断骨长枪][F10738] · [受阻碍][F10738-zh] | 当前战斗目标是敌方单位。Classic 在攻城和顺势的释义中也用到这个条件。 |
| **未受阻挡** / **未受阻碍** | Unblocked | [606 无人看管的火炮][C10162] · [未受阻挡][C10162-zh] | [606 斯温][F10054] · [未受阻碍][F10054-zh] | 当前战斗目标是塔，取决于攻击箭头。 |
| **未受反抗** | Unopposed | — | [628 穷追不舍][F10774] · [未受反抗][F10774-zh] | 正对面没有敌方单位，取决于格子占用情况。 |
| **经过** | Passed | — | [627 寒冬飞龙][F10010] · [经过][F10010-zh] | 移动路径包括起点、终点及两者之间的所有格子，再按牌文筛选受影响的单位。 |
| **换位** | Swap | [文 相位鞋][C10203] · [中文][C10203-zh] | [418 相位鞋][F10203] · [换位][F10203-zh] | Classic 相位鞋要求与另一个友军交换位置。Foundry 相位鞋可直接选择空格，有单位时才交换。 |
| **推移** | Push | — | [414 原力法杖][F10928] · [推移][F10928-zh] | 把单位随机推到左边或右边相邻的空位。 |
| **弹开** | Bounce | — | [410 巨匠投手狗头人][F10753] · [弹开][F10753-zh] | 小兵回手，英雄回泉水。受缠绕的单位不能被弹开。 |
| **缠绕** / **被缠绕** | Root / Rooted | — | [421 冰封禁制][F10277] · [缠绕][F10277-zh]<br>[515 钩网][F10252] · [被缠绕][F10252-zh] | 禁止移动和弹开。只有移动效果的法术或技能不能指定该单位，另有其他效果时例外。 |
| **召唤** | Summon | [409 分则立][C10005] · [召唤][C10005-zh] | [409 分则立][F10005] · [召唤][F10005-zh] | 创建单位并直接放上场。Classic 词表写随机空位，Foundry 具体位置看牌文。 |
| **复制** | Clone | — | [422 天穹守望者][F11046] · [复制][F11046-zh] | 召唤该单位的副本。天穹守望者的技能还写明复制装备、持续两回合以及副本的部署限制。 |
| **吞噬** | Devour | — | [516 囚尸岭绝命斗士][F10083] · [吞噬][F10083-zh] | 覆盖另一单位时获得它的攻击和生命。由灵气赋予的属性不计入。[吞噬修正][devour] |
| **快速部署** | Rapid Deployment / Rapid Deploy | [610 瑞克斯][C10026] · [快速部署][C10026-zh] | [611 瑞克斯][F10026] · [快速部署][F10026-zh] | 阵亡后下一回合即可部署，省去通常在泉水等待的一整回合。Foundry 牌文仍写 Rapid Deployment。 |

**正面空着也可能被挡。** 假设单位站在第 3 格，对面第 3 格空着，第 4 格的敌人用嘲讽把它的攻击箭头引向自己。它既是**未受反抗**（Unopposed），又是**受阻碍**（Blocked）。对手从另一路施放《穷追不舍》时可以选它，但它不满足**未受阻碍**（Unblocked）。

## 行动与手牌

| 中文关键词 | 英文 | Classic | Foundry | 规则与差异 |
| --- | --- | --- | --- | --- |
| **获得先手** / **快速施法** | Get Initiative / Quickcast | [604 腰射][C10273] · [获得先手][C10273-zh] | [604 驱逐][F10348] · [快速施法][F10348-zh] | 结算后立即再行动一次。若用这次行动让过，Classic 保留先手到下一路，Foundry 保留到下一回合。 |
| **先攻** | Quick | [英文词表][C-Quick] · [中文][C-Quick-zh] | — | Classic 状态提示中的再行动。Foundry [早期预告][mechanics]也叫 Quick，存档中的词表和牌文改用 Quickcast。 |
| **连锁** | Chain | — | [英文词表][F-Chain] · [中文][F-Chain-zh] | 出牌后可接着行动，也可以结束连锁并把先手交给对方。快速施法（Quickcast）另有让过规则。 |
| **计谋** | Scheme | — | [618 高地人投石器][F10310] · [计谋][F10310-zh] | 每次自己让过都触发，例如《高地人投石器》增加攻城。 |
| **可重复** | Repeatable | — | [623 淘汰之刃][F10288] · [可重复][F10288-zh] | 符合牌面条件时，同一回合可多次施放这张牌。 |
| **重复** | Repeated | — | [532 食人魔魔法师][F10043] · [重复][F10043-zh] | 表示这张牌此前已施放。重复施放仍结算牌效，只有首次会触发“打出一张牌”的效果。[重复施放修正][repeat] |
| **暂缓** | Pulse | [608 月蚀][C10007] · [□ 暂缓][C10007-zh] | [609 月蚀][F10007] · [□ 暂缓][F10007-zh] | 同一法术或技能的两个步骤之间，先更新持续效果、处理触发并清理死亡，再执行下一段。牌面可能只显示方框图标。 |
| **跳移** | Jump | — | [416 连环霜冻][F10318] · [跳移][F10318-zh] | 为当前效果重新选择目标，方向和范围看牌文。 |
| **锁定** | Lock | [407 拖延战术][C10359] · [锁定][C10359-zh] | [407 拖延战术][F10359] · [锁定][F10359-zh] | 锁定的牌不能打出，每回合末锁定值减 1。Foundry 词表还说明锁定时向对手亮出。 |
| **已亮出** / **亮出** | Revealed | [英文词表][C-isRevealed] · [中文][C-isRevealed-zh] | [文 达摩克斯霹雳][F10353] · [中文][F10353-zh] | 双方都能看到这张牌。Foundry《达摩克斯霹雳》抽到时即亮出。 |
| **瞬息** | Ephemeral | — | [621 瞭望塔][F10194] · [瞬息][F10194-zh] | 这张牌如果在回合末仍在手中，就会消失。 |
| **养料** | Mulch | — | [519 活体护甲][F10617] · [养料][F10617-zh] | 打出时从自己牌库抽一张费用更低的牌。 |
| **破解** | Hacks | [英文词表][C-NumHacks] · [中文][C-NumHacks-zh] | [英文词表][F-NumHacks] · [中文][F-NumHacks-zh] | 界面提示这张牌的文字已被改写。 |

**看“重复”时要区分施放次数和伤害段数。** Foundry [《球状闪电》][F10538]（[中文][F10538-zh]）本回合可重复施放，只有落到原来空着的格子才获得快速施法。[《连环霜冻》][F10318]（[中文][F10318-zh]）是一次施放内反复跳移，各段之间用暂缓（Pulse）分隔。

## 效果与触发

| 中文关键词 | 英文 | Classic | Foundry | 规则与差异 |
| --- | --- | --- | --- | --- |
| **主动技能** / **主动** | Active Ability / Active | [文 莱恩][C10060] · [中文][C10060-zh] | [文 米波][F10004] · [中文][F10004-zh] | 行动阶段由玩家主动发动。冷却图标旁的数字表示再次可用需要等待的回合数。Foundry 还会标明魔力费用。 |
| **出牌效果** | Play Effect | [602 高地人破坏者][C10092] · [出牌效果][C10092-zh] | [602 倒刺链甲][F10208] · [出牌效果][F10208-zh] | 打出该牌时的额外效果。Classic 词表以小兵为例，Foundry 物品也可带此标签。 |
| **进入兵线效果** | Enter Lane Effect | — | [文 天辉侍祭][F10935] · [中文][F10935-zh] | 每次部署或移入另一条兵线触发。同路换位不触发。 |
| **死亡效果** | Death Effect | [603 豺狼人殉道者][C10107] · [死亡效果][C10107-zh] | [603 瑞克斯][F10026] · [死亡效果][F10026-zh] | 单位死亡后触发。主动让它离场时要看效果是否造成死亡。 |
| **回合开始** | Round Start | — | [616 露娜][F10006] · [回合开始][F10006-zh] | 每回合部署完成后、行动开始前触发。 |
| **战斗后** | After Combat | — | [617 陈][F10017] · [战斗后][F10017-zh] | 战斗阶段结束后触发。 |
| **灵气** | Aura | [文 卓尔游侠][C10032] · [中文][C10032-zh] | [615 狼人][F10014] · [灵气][F10014-zh] | 单位处于指定范围且符合条件时持续生效。Classic 卓尔游侠影响所有路，Foundry 狼人按距离给己方小兵加攻击。 |
| **随从** | Minion | — | [619 荣誉守卫][F10610] · [随从][F10610-zh] | 与友方英雄相邻时，该单位获得牌面写明的效果。例如荣誉守卫按相邻英雄数加攻击和护甲。普通非英雄单位叫小兵（Creep）。 |
| **给予** / **获得** | Give / Gain | [文 无光之盾][C10287] · [中文][C10287-zh] | [417 半人马战行者][F10021] · [给予][F10021-zh] | 给予目标或让自身获得效果。Classic 看牌面期限。Foundry 默认持续一回合，牌面注明其他时长或“永久”时按牌面结算。 |
| **修改** | Modify | [401 钢背兽][C10030] · [修改][C10030-zh] | [401 超强力量2][F10769] · [修改][F10769-zh] | 永久改动目标，英雄死亡后仍保留。Foundry 仅在《超强力量2》这条存档牌文中找到该编号，其他牌常直接写“永久”（permanently）。 |
| **魔咒** / **附魔** | Enchantment / Enchant | — | [3 食人魔魔法师][F10043] · [魔咒][F10043-zh]<br>[626 破碎时间轴][F10148] · [附魔][F10148-zh] | 前者是附着在塔、施法者或单位上的效果，后者是施加它的动作。持续到被驱散或满足牌面移除条件。 |
| **驱散** | Dispel | — | [419 封神之刃][F10263] · [驱散][F10263-zh] | 移除魔咒，具体移除对象和数量由牌面决定。 |
| **净化** | Purge | [402 无光之盾][C10287] · [净化][C10287-zh] | [402 驱逐][F10348] · [净化][F10348-zh] | 按牌文移除修改和临时效果。不会治疗伤势，也不抹去原生技能、装备或外部灵气。留意牌面是否只移除对手施加的效果。 |
| **集中** | Focus | — | [英文词表][F-Focus] · [中文][F-Focus-zh] | **词表明确标为 UNUSED（未启用）**。设计为下次施法时，按集中数对生命最低的毗邻敌人逐次造成 1 点透甲伤害。 |

## 卡牌与资源

| 中文关键词 | 英文 | Classic | Foundry | 规则与差异 |
| --- | --- | --- | --- | --- |
| **单位** | Unit | [607 冰封禁制][C10277] · [单位][C10277-zh] | [608 冰封禁制][F10277] · [单位][F10277-zh] | 占据战位的英雄或小兵。塔不算单位。 |
| **英雄** | Hero | [0 决斗][C10341] · [英雄][C10341-zh] | [0 决斗][F10341] · [英雄][F10341-zh] | 可以装备物品、支持本路施法的单位。死亡后回泉水，通常给对手 5 赏金。 |
| **小兵** | Creep | [1 叛乱煽动者][C10084] · [小兵][C10084-zh] | [1 狼人][F10014] · [小兵][F10014-zh] | 非英雄单位。通常不能装备物品，死亡后不自动重新部署，基础赏金为 1。 |
| **塔** | Tower | [2 无人看管的火炮][C10162] · [塔][C10162-zh] | [2 破碎时间轴][F10148] · [塔][F10148-zh] | 各路需要保护或摧毁的建筑。某些牌可以直接指定塔或给塔附加效果。 |
| **泉水** | Fountain | [300 脱逃路线][C10176] · [泉水][C10176-zh] | [300 重出江湖][F10618] · [泉水][F10618-zh] | 英雄回到此处时恢复生命并清除临时效果。正常阵亡的英雄会在此等待一整回合。 |
| **法术** | Spell | [4 食人魔魔法师][C10043] · [法术][C10043-zh] | [4 食人魔魔法师][F10043] · [法术][F10043-zh] | 打出时执行一次牌面效果，如造成伤害、抽牌、召唤或修改单位。 |
| **强化** / **塔魔咒** | Improvement / Tower Enchantment | [3 帕格纳][C10048] · [强化][C10048-zh] | [文 破碎时间轴][F10148] · [中文][F10148-zh] | 给塔或兵线附加持续效果，不占战位。Classic 的强化可以跨兵线打出。Foundry 的塔魔咒属于魔咒，牌面常写 Enchant Tower（给塔附魔）。 |
| **跨兵线** | Cross Lane | [文 偷袭][C10328] · [中文][C10328-zh] | [624 米波][F10004] · [跨兵线][F10004-zh] | Classic 从当前行动路支付并提供英雄条件，可打到其他路。Foundry 能影响施法者所在路以外的兵线，范围仍看牌文。 |
| **光谱法师** | Spectralcaster | — | [文 通灵手术][F10807] · [中文][F10807-zh] | 能施放任意颜色的卡牌。《通灵手术》使用简写 Spectral（光谱）。 |
| **魔力** | Mana | [511 五星连珠][C10334] · [魔力][C10334-zh] | [513 帕格纳][F10048] · [魔力][F10048-zh] | Classic 各塔分别提供，打出物品以外的牌时支付。Foundry 每位玩家的三路共用一个魔力池，出牌和使用主动技能都可能消耗魔力。[魔力调整][mechanics] |
| **最大魔力** | Max Mana | — | [512 玫叶德鲁伊][F10117] · [最大魔力][F10117-zh] | 增加上限时加入充满的魔力格，减少上限时优先移除空格。 |
| **燃烧** | Burn | — | [411 帕格纳][F10048] · [燃烧][F10048-zh] | 消耗敌方玩家的魔力，不涉及单位生命。 |
| **赏金** | Bounty | [500 追踪术][C10416] · [赏金][C10416-zh] | [500 赏金猎人][F10783] · [赏金][F10783-zh] | 单位死亡时对手得到的金钱。Classic 的 Bounty Modified（赏金已修改）和 Foundry 的带数值赏金提示表示该值有改动。 |
| **被追踪** | Tracked | — | [524 赏金猎人][F10783] · [被追踪][F10783-zh] | 赏金猎人的追踪提高目标的赏金，且该赏金猎人攻击目标时造成额外伤害。 |
| **掠夺者** | Pillager | — | [521 索尔拉可汗][F10058] · [掠夺者][F10058-zh] | 每当该单位伤害敌塔，就从对手处偷取 2 金钱。 |
| **物品** | Item | [5 封神之刃][C10263] · [物品][C10263-zh] | [5 封神之刃][F10263] · [物品][F10263-zh] | 可在商店购买的装备或消耗品。 |
| **武器物品** / **防具物品** / **配件物品** | Weapon Item / Armor Item / Accessory Item | [英文词表][C-WeaponItem] · [中文][C-WeaponItem-zh] | [英文词表][F-WeaponItem] · [中文][F-WeaponItem-zh] | Classic 分别占据武器、防具、配件栏，对应攻击、护甲和生命。Foundry 词表残留旧分栏，后期改为任意两件不同物品。[装备补丁][items] |
| **无物品装备限制** | No Equipped Item Restriction | [英文词表][C-NoEquipmentRestriction] · [中文][C-NoEquipmentRestriction-zh] | [英文词表][F-NoEquipmentRestriction] · [中文][F-NoEquipmentRestriction-zh] | 提示该英雄可装备任意数量的物品。只描述有这项特性的英雄。 |
| **被诅咒** | Cursed | — | [625 劣魔芒果][F10824] · [被诅咒][F10824-zh] | 这件物品被其他物品替换时会销毁。 |
| **消耗品** | Consumable | [英文词表][C-ConsumableItem] · [中文][C-ConsumableItem-zh] | [英文词表][F-ConsumableItem] · [中文][F-ConsumableItem-zh] | 一次性使用，不占装备位。Classic 可在无英雄的路使用且不花魔力。Foundry 的[多色施法实验][multi]要求本路有英雄，词表仍保留旧说法。 |
| **金钱消耗** | Gold Cost | [英文词表][C-Inspect_GoldCost] · [中文][C-Inspect_GoldCost-zh] | [英文词表][F-Inspect_GoldCost] · [中文][F-Inspect_GoldCost-zh] | 购买物品的价格。买下后打出不再扣金钱。Classic 也不花魔力，Foundry 另看魔力费用。 |
| **专属卡** | Signature Card | [英文词表][C-Inspect_IncludedBy] · [中文][C-Inspect_IncludedBy-zh] | [英文词表][F-Inspect_IncludedBy] · [中文][F-Inspect_IncludedBy-zh] | 随指定英雄自动加入牌组的卡牌。 |
| **套牌详情** | Set Info | [英文词表][C-Inspect_Rarity] · [中文][C-Inspect_Rarity-zh] | [英文词表][F-Inspect_Rarity] · [中文][F-Inspect_Rarity-zh] | 显示所属系列和稀有度。词表有 Basic 基本、Common 普通、Uncommon 非普通、Rare 稀有，Foundry 另有 Epic 史诗。 |

## 阶段与附加标签

两版词表都把前四个时点归入 **Lane Phases（兵线阶段）**，后两个归入 **Round Phases（回合阶段）**。Classic 逐路行动，Foundry 各路共用行动阶段。表中的阶段描述指触发时点，具体先后还要看卡面。[Valve 对跨路行动的说明][mechanics]

| 中文关键词 | 英文 | Classic | Foundry | 规则与差异 |
| --- | --- | --- | --- | --- |
| **行动阶段前** | Before the Action Phase | [200 露娜][C10006] · [行动阶段前][C10006-zh] | [200 不安恶灵][F10904] · [行动阶段前][F10904-zh] | 开始轮流行动之前。Foundry 的回合开始（Round Start）明确指定在部署之后。 |
| **行动阶段** | Action Phase | [英文词表][C-ActionPhase] · [中文][C-ActionPhase-zh] | [201 特蕾丝汀的战旗][F10385] · [行动阶段][F10385-zh] | 玩家轮流出牌、发动技能或让过，连续两次让过后进入战斗。 |
| **战斗阶段** | Combat Phase | [203 废话少说！][C10326] · [战斗阶段][C10326-zh] | [203 斯温][F10054] · [战斗阶段][F10054-zh] | 单位按战斗目标出击，结算该阶段的伤害和其他效果。 |
| **战斗阶段后** | After the Combat Phase | [202 叛乱煽动者][C10084] · [战斗阶段后][C10084-zh] | [202 继续前进][F10826] · [战斗阶段后][F10826-zh] | 本次战斗结束后的触发时点。Foundry 也有简写“战斗后”（After Combat）。 |
| **购物阶段** | Shopping Phase | [205 Gold Rush][C7010] · [仅中文词表][C-ShoppingPhase-zh] | [英文词表][F-ShoppingPhase] · [中文][F-ShoppingPhase-zh] | 花金钱购买物品。Classic 英文牌文只有 Gold Rush 和 Mana Boost 两条模式文本带此编号。 |
| **部署阶段** | Deployment Phase | [204 剧毒术士][C10001] · [部署阶段][C10001-zh] | [英文词表][F-DeploymentPhase] · [中文][F-DeploymentPhase-zh] | 安排可部署的英雄和兵线小兵。[Foundry 部署说明][deployment]还介绍了固定战位和顶替规则。 |

### 牌面另有写法

以下词在牌面有明确用途，检索 `[g:` 容易漏掉。它们不另计入 120 个标题。

| 中文关键词 | 英文 | 在哪里看 |
| --- | --- | --- |
| **装备效果** | Equip Effect | Classic [碧玉匕首][C10256]（[中文][C10256-zh]）在装备时净化。Foundry [同名物品][F10793]（[中文][F10793-zh]）改用出牌效果（Play Effect）。 |
| **加速** | Quicken | Classic [莱恩的死亡之指][C10060]（[中文][C10060-zh]）在使用后缩短 1 回合冷却，最低为 1。它不授予额外行动。 |
| **部署** | Deploy | Foundry [赏金猎人][F10783]（[中文][F10783-zh]）部署时检查目标是否为英雄，符合条件就追踪。 |
| **战斗** | Combat | Foundry [投石机][F10161]（[中文][F10161-zh]）用此标签标出战斗时对塔造成的伤害。战斗（Battle）则描述单位之间的战斗。 |
| **冷却时间** / **刷新** | Cooldown / Refresh | [刷新球][F11022]（[中文][F11022-zh]）使装备者的冷却归零。加速只缩短冷却。 |
| **能量** | Charge / Charges | [露娜][F10006]（[中文][F10006-zh]）为[月蚀][F10007]（[中文][F10007-zh]）积累能量，月蚀按能量数重复伤害。 |
| **施法者** / **战斗目标** | Caster / Combat Target | [达摩克斯霹雳][F10353]（[中文][F10353-zh]）按施法者当前的攻击目标结算，可能打中塔。 |
| **阵营** | Faction | [红雾攻城大师][F10729]（[中文][F10729-zh]）按阵营筛选友军。[见异思迁][F10613]（[中文][F10613-zh]）能交换小兵的阵营和颜色。 |

客户端还会注明效果来源。例如 Passive Ability（被动技能）无需主动发动，Reactive Ability（反应性技能）在特定事件发生时触发，Continuous Effect（持续效果）在条件成立期间生效，Spell Effect（法术效果）标识法术带来的影响。见[英文提示](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_english.txt#L1374-L1381)和[简中提示](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_schinese.txt#L1368-L1375)。

### 阵营标签

Foundry 的[英文界面][ui-en]和[简中界面][ui-zh]列出了以下阵营标签。牌文还直接标出了 [**猎犬**][F10906-zh]（[Hound][F10906]）。阵营用于筛选对象，不会单独赋予同一套技能。

| 中文 | 英文 | 中文 | 英文 |
| --- | --- | --- | --- |
| **古铜军团** | Bronze Legion | **瑞文泰尔** | Revtel |
| **瑞斯托王庭** | Court of Ristul | **鲁姆斯克信徒** | Rumusque Faithful |
| **遗迹守卫** | Keeper of the Ancients | **基共会** | The S.O.L.K. |
| **断骨猎手** | Marrowfell Hunters | **泰勒庄园** | Tyler Estate |
| **悲玫城评议团** | Quorum of Weeping Rose | **魅影之纱姐妹会** | Veiled Sisterhood |
| **红雾** | Red Mist | **豺狼人叛军** | Vhoul Rebellion |
| **囚尸岭公民** | Citizen of Quoidge | **僵尸** | Zombie |
| **贪魔** | Greevil | **无阵营** | factionless |

## 棱镜前线对照

牌面、技能、战斗提示和编辑器优先用本表的简中词条。两版译法有别时取 Foundry 词条，例卡有不同写法时取词表标题，例如「晕眩」。具体结算见[关键词浮层](../ui/CardKeywords.cs)、[回合流程](规则引擎.md#从部署到回合结束)和[破阵结算](规则引擎.md#破阵的结算顺序)。下表只对照名称，沿用 PF1 的判定和数值。

| 现用名 | Artifact | 旧称或常见说法 | 棱镜前线的判定 |
| --- | --- | --- | --- |
| **快速施法** | Quickcast | 迅捷 | 出牌或使用技能后仍由你行动。若你让过、对手也紧接着让过，下轮你先动。与快攻、快速部署无关。 |
| **快攻** | Quickstrike | 先出手 | 只有一方有快攻时先攻击对方，击倒后对方不能还击。双方都有快攻时同时攻击。 |
| **快速部署** | Rapid Deployment | 提前归队 | 复燃就绪的不灭先锋阵亡后，下轮可重新部署。 |
| **战斗目标** | Combat Target | 出击目标 | 按攻击方向、嘲讽和正面守军决定。没有守军拦截时，攻击目标为基地。 |
| **战斗** | Battle | 互击 | 锁定两个单位的攻击力与目标，先处理快攻，速度相同则同时攻击。「角力」和「林间决斗」都能发起战斗。 |
| **发动攻击** | Strike | 立即攻击 | 指定单位单向攻击。目标不会常规还击，反伤仍会触发。 |
| **攻城** | Siege | 攻城 | 只在攻击小兵时额外伤害基地。 |
| **顺势** | Cleave | 顺劈 | 伤害实际攻击目标的近邻，斜攻时也以目标为中心。 |
| **反伤** | Retaliate | 反击 | 受攻击时按效果数值伤害攻击者。与战斗中按攻击力还击分开结算。 |
| **虚弱** / **弱化** | Feeble / Enfeeble | 羸弱 / 使其羸弱 | 虚弱是状态，弱化是施加该状态。出击、战斗和发动攻击的溢伤转给受击方基地，法术、反伤和顺势的直接伤害不转移。 |
| **透甲** | Pierce / Piercing | 穿刺、穿甲 | 绕过护甲且不消耗护甲，仍会被圣盾挡住。 |
| **杀戮** | Slay | 消灭 | 直接令目标阵亡，跳过护甲和圣盾。普通伤害致死只称击杀。 |
| **晕眩** | Stun | 眩晕 | 禁止出击、调遣和主动技能。英雄不能解锁同色手牌，仍有被动和援色。 |
| **沉默** | Silence | 沉默 | 清除魔咒并禁用自身能力。英雄仍可解锁同色手牌。 |
| **净化** / **驱散** | Purge / Dispel | 净化 / 驱散 | 塔技能「净化」可以解除友军的负面效果，也可以驱散敌军的增益。两者都保留伤势和外部灵气。 |
| **近邻** | Neighbors | 相邻友军、两侧 | 以指定单位为准，同一排左右各一格。敌军的近邻也在敌方一排。 |
| **毗邻敌人** | Adjacent Enemies | 正面和左右斜前方的敌军 | 嘲讽只改变当时这三个位置上的敌军的出击方向。 |
| **未受反抗** | Unopposed | 正面无敌军 | 只看正面格是否为空，斜攻也一样。与按攻击目标判断的「未受阻碍」有别。 |
| **换位** | Swap | 交换站位 | 交换两名单位的位置，分别触发移动效果。 |
| **弹开** | Bounce | 弹回 | 英雄回泉水，下轮可部署。普通小兵回手，衍生小兵消散。[弹开规则](规则引擎.md#弹开) |
| **出牌效果** | Play Effect | 入场效果 | 从手牌打出时触发，短牌文可写「出牌时」。召唤、移动和换位不触发。 |
| **回合开始** | Round Start | 轮次开始时 | 本作的 [`round_began`](../game/Rules/TurnFlow.cs) 触发在轮初抽牌之后、双方揭示新部署之前。 |
| **回合前** | Before the Action Phase | 行动阶段前 | 本作的 [`pre_round`](../game/Rules/TurnFlow.cs) 在部署结束后、轮流行动前触发。无人部署时照常触发。 |
| **战前** | Before Combat | 战斗开始时 | 双方连续让过后、锁定出击目标前触发 [`combat_began`](../game/Rules/Combat.cs)。 |
| **战斗后** | After Combat | 战后 | 战斗结束后，仍在场的单位立即触发。单次战斗只触发存活的交战双方。 |
| **灵气** | Aura | 光环 | 持续生效，随来源、位置和条件变化而重算。 |
| **魔咒** / **附魔** | Enchantment / Enchant | 统称附魔 | 已附着的效果叫魔咒，施加魔咒的动作叫附魔。 |
| **加速** / **刷新** | Quicken / Refresh | 减冷却 / 清零冷却 | 加速让主动和被动技能各减少指定轮数的冷却，最低为 0。刷新直接清零两种冷却。主动技能可以重新付费施放，被动技能满足条件时可再次触发。 |
| **英雄** | Hero | 承光者 | 在场且未晕眩时解锁同色手牌。阵亡后通常在泉水休整一整轮。 |
| **小兵** | Creep | 随从 | 包括衍生小兵。内部类型名沿用 `minion`。Foundry 的「随从」（Minion）特指与英雄相邻时生效的能力。 |
| **魔力** / **最大魔力** | Mana / Max Mana | 光晶 / 光晶上限 | 首轮 5 点，之后每轮最大魔力增加 1 点并回满。 |
| **泉水** | Fountain | 复燃泉 | 英雄休整和等待部署的区域。故事中仍可使用「复燃泉」「光晶」「承光者」等设定名。 |

### 保留本作名称的机制

- **圣盾**抵挡一次伤害，非致命伤害也会消耗它，无法阻止杀戮。Artifact 的「免死护盾」在将死时才生效，让单位以 1 点生命存活。
- **直攻、斜攻、右推、左拉、跃迁**描述战线上的方向和落点。右推和左拉指定方向，跃迁移向最左空格，均与随机向左或向右的「推移」不同。
- **基地**是每方唯一的胜负目标。**调遣、抢先、召回**等[塔技能](规则引擎.md#塔技能)每方每轮限用一次。「抢先」保留当前行动权，并让本轮下一次出牌或使用英雄技能获得快速施法。
- **专属卡**沿用 Signature Card 的译名。每位英雄有七种专属卡，构筑时从中选满十张，每种可带零至三张。**红援、绿援、蓝援**只检查指定颜色的己方英雄是否在场。[构筑与援色](英雄与专属卡.md#三色联动)

## 来源与复核

数据来自 SteamTracking 保存的 Valve 客户端文本，链接固定到本次读取的提交。版本用各自的 `steam.inf` 核对。两版的规则对照以英文词条为基础，简中用来核对游戏内译名，改动记录见各条旁的 Valve 公告。

| 客户端快照 | 词表 | 英文牌文 | 简中牌文 |
| --- | --- | --- | --- |
| [Classic · 2021-04-21 · 6500791](https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/steam.inf) | [英文](https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_english.txt) · [简中](https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_schinese.txt) | [00](https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_00_english.txt) · [01](https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_english.txt) | [00](https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_00_schinese.txt) · [01](https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt) |
| [Foundry · 2021-03-12 · 6414534](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/steam.inf) | [英文](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_english.txt) · [简中](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_schinese.txt) | [00](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_00_english.txt) · [01](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_english.txt) | [00](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_00_schinese.txt) · [01](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt) |

| 版本 | 词表标题键 | 去重标题 | 牌文记录 | 其中带标记 | 标记出现总次数 | 不同标记编号 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Classic 英文 | 72 | 63 | 410 | 360 | 921 | 46 |
| Classic 简中 | 72 | 59 | 401 | 353 | 900 | 45 |
| Foundry 英文 | 129 | 110 | 766 | 670 | 1,898 | 87 |
| Foundry 简中 | 129 | 110 | 723 | 668 | 1,889 | 88 |

1. **标题统计**取 `DCG_Glossary_*_Title`，去掉图标、数值占位符及其括号，每种语言按完整标题分别去重。例如英文的 Pierce 与 Piercing 各算一个标题，两者在简中都叫“透甲”，只计一次。阶段按时点拆开，提示数值的变体并回主词。标题数与独立玩法数量不能画等号。
2. **牌文统计**按语言分别合并每版 00、01 中的 `CardText_数字`，按正则 `\[g:(\d+)\[` 抓取编号，包含嵌套标记。每条记录可跨行，缺编号或左方括号的标记不计。保留空牌文记录、技能、变体和测试卡，排除 `CardEffect`、`CardModification` 等重复说明。记录数不能用来推算可构筑卡牌数量。
3. **编号只在版内使用**。例如 Classic 的 508 是透甲（Piercing），Foundry 的 508 是无法成为目标（Untargetable）。Foundry 的[多重施法][F10043]将 623 嵌在 532 内，[最大魔力][F10117]将 513 嵌在 512 内。只抓最外层会漏掉标记。
4. **简中例卡**按同版卡牌 ID 和词条编号匹配。133 个编号示例中有 132 个能对应到简中牌文。Classic 的 205 只出现在两条缺少简中翻译的模式文本中，中文链接指向词表。Foundry [石堂城典范的简中牌文](https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1274)把“回合开始”标为 66086，[同一记录的英文版][F11045]为 616。上表按原始编号统计，查词时两者都归入回合开始（Round Start）。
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

[C-ActionPhase-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L35-L36
[C-ConsumableItem-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L28-L29
[C-Inspect_GoldCost-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L85-L86
[C-Inspect_IncludedBy-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L83-L84
[C-Inspect_Rarity-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L87-L88
[C-LethalToCreeps-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L127-L128
[C-LethalToHeroes-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L129-L130
[C-NoEquipmentRestriction-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L139-L140
[C-NotTargetable-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L145-L146
[C-NumHacks-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L137-L138
[C-Quick-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L151-L152
[C-ShoppingPhase-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L44-L45
[C-WeaponItem-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L22-L27
[C-isRevealed-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L141-L142
[C10001-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L7
[C10004-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L17-L18
[C10005-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L25
[C10006-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L27
[C10007-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L32
[C10011-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L39
[C10016-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L46
[C10022-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L67
[C10024-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L78
[C10026-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L86
[C10030-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L101
[C10032-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L112
[C10036-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L121
[C10038-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L126
[C10043-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L130
[C10048-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L149
[C10054-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L164
[C10060-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L185
[C10084-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L248
[C10090-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L260
[C10092-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L267
[C10102-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L286
[C10107-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L296
[C10112-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L306
[C10162-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L413
[C10176-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L453
[C10203-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L505
[C10208-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L522
[C10256-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L633
[C10263-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L649
[C10273-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L673
[C10277-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L682
[C10287-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L695
[C10326-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L783
[C10328-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L789
[C10334-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L799
[C10339-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L809
[C10341-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L814
[C10359-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L843
[C10416-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L910
[C10418-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L915
[F-Chain-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L202-L203
[F-ConsumableItem-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L28-L29
[F-DeploymentPhase-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L42-L43
[F-Drain-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L264-L265
[F-Focus-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L122-L123
[F-Inspect_GoldCost-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L108-L109
[F-Inspect_IncludedBy-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L106-L107
[F-Inspect_Rarity-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L110-L111
[F-LethalToCreeps-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L155-L156
[F-NoEquipmentRestriction-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L167-L168
[F-NotTargetable-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L173-L174
[F-NumHacks-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L165-L166
[F-ShoppingPhase-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L44-L45
[F-SneakAttack-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L58-L59
[F-WeaponItem-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/panorama/localization/dcg_glossary_schinese.txt#L22-L27
[F10004-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L7
[F10005-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L14
[F10006-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L16
[F10007-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L21
[F10010-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L23
[F10011-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L28
[F10014-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L30
[F10016-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1302
[F10017-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L38
[F10021-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L53
[F10026-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L74
[F10028-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1245
[F10036-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L99
[F10043-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L107
[F10048-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L119
[F10054-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L129
[F10056-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L133
[F10058-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L137
[F10083-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L201
[F10085-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L204
[F10117-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L267
[F10148-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L302
[F10161-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L320
[F10177-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L361
[F10194-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L392
[F10203-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L399
[F10208-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L412
[F10223-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L436
[F10252-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L459
[F10262-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L465
[F10263-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L470
[F10277-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L489
[F10288-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L497
[F10294-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1251
[F10310-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L530-L531
[F10318-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L544
[F10338-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L567
[F10339-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L570
[F10341-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L574
[F10344-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L578
[F10348-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L580
[F10353-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L587
[F10359-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L594
[F10385-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L618
[F10418-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L639
[F10538-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L658
[F10610-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L683
[F10613-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L695
[F10617-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L703
[F10618-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L706
[F10729-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L881
[F10738-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L897
[F10753-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L920
[F10769-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L951
[F10774-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L960
[F10783-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L979
[F10793-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1001
[F10807-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1027
[F10824-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1046
[F10826-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1379
[F10904-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1482
[F10906-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1048
[F10928-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1058
[F10930-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1062
[F10935-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1067
[F10980-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1134
[F10991-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1149
[F11017-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1202
[F11022-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1215
[F11031-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1237
[F11046-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1276
[F11058-zh]: https://github.com/SteamTracking/GameTracking-Artifact-Beta/blob/5282e945cd0bbb78efacfbdbe72617f1afb57629/game/dcg/resource/card_set_01_schinese.txt#L1293
[C10410-zh]: https://github.com/SteamTracking/GameTracking-Artifact/blob/e2e4f8371324e66bc815b8199c0c2743a4331b10/game/dcg/resource/card_set_01_schinese.txt#L898
