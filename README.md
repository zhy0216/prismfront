# 棱镜前线 · Prismfront

一款九格双人卡牌游戏。挑选承光者解锁手牌，调遣友军守住空位，或让过争取下轮先手。双方连续让过后同时出击，先击破对手的 36 点基地生命即可获胜。

项目使用 **Godot 4.7.2 .NET、C# 和 .NET 10 SDK**。界面、规则、机器人、联机主机与命令行工具共用一个 Godot 项目。游戏资源和中文字体随包提供。

## 启动

已导出的桌面版请完整解压后运行 Windows 下的 `Prismfront.exe` 或 Linux 下的 `Prismfront.x86_64`，同目录的 PCK 文件和 data 目录需要一起保留。

从源码运行时，请确认 `godot` 指向 **.NET 版**。可以在 Godot 编辑器导入根目录的 [project.godot](project.godot)，构建 C# 项目后按 F5。也可在项目根目录运行以下命令。

```sh
dotnet build
godot --headless --import
godot
```

### 操作

- 在主菜单用左右箭头切换疾袭、万象、均衡三套预构筑和自己保存的牌组，也可点「载入牌组」直接选择。人机与同屏双人可离线游玩。联机使用 Godot ENet，适合可信局域网，默认 UDP 27355。详见[联机与模拟](docs/联机与模拟.md)。
- 首轮看过起手 5 张牌，从复燃泉拖两位英雄到下排，解锁同色牌。也可先点英雄再点空格。点击已放置的英雄可撤回。按空格或点击确认部署。之后每轮补 2 张牌。
- 轮到你时，选出牌、调遣或让过。随从拖到己方空位，法术点击施放，按高亮提示选择单位、基地或攻击方向。左上角为光晶费用，左下角为攻击，右下角为生命。
- 每轮可花 1 光晶调遣一次。直接拖动场上的友军到左右相邻的空格，或点「调遣」、友军和落点。眩晕时不能调遣或出击。卡牌的推拉、跃迁和换位不占用调遣。
- 悬停在落点、最终目标或斜攻方向上，看双方马上让过时会发生什么。青色箭头代表我方，红色代表敌方，箭头上的数字表示直攻基地的攻击力。红叉标记预计阵亡的单位。基地旁显示预计损失，包含攻城等附加伤害。
- 本轮最先让过的人获得下轮先手。对手继续行动时，你仍有机会应对。若对手也让过，就会立即战斗。
- 悬停查看卡牌能力，右键查看大图或取消选择。空格让过，Esc 返回，F11 切换全屏。
- 点击主菜单右下角或对局菜单下方的音量条，分别调整音乐和音效。点击音符图标或按 F7 可静音或恢复音乐，点击扬声器图标或按 F8 可静音或恢复音效。十档音量和静音状态自动保存在本机 `user://audio.cfg`。
- 卡牌图鉴可以浏览全部 36 张卡。战例回放提供 8 个历史场景和最近一局本机保存的同版本战报，支持双方视角、暂停及单步。旧场景的测试卡借用相近的 PF1 插图，实际对局数值来自录像。此前卡表的本地战报须用对应旧版客户端播放。已保存的自定义牌组可沿用，新对局使用当前数值。

想试一手反打，可以把熔火猛士放到剩 2 点生命的敌军对面。入场伤害会先清空那一格。对手若已用掉调遣，就需要靠手牌堵住缺口。你也可以先让过，留着猛士下轮抢先出手。

### 编辑与保存牌组

1. 在主菜单点「编辑牌组」调整当前选中的牌组，或在编辑界面点「新建牌组」从空牌组开始。
2. 切换阵营，点击卡牌或加号添加一张。点击减号或右侧已选卡牌移除一张。右键可看详情。每个阵营各选 10 张随从或法术，共 30 张，同一张牌最多 3 份。三位承光者自动加入对局。
3. 选满后点「保存并使用」，输入名称，保存后即可开局。改用新名称可以另存一份，覆盖同名牌组需要确认。主菜单或编辑界面的「载入牌组」可选用或删除本机存档。每套自定义牌组在 Godot 用户数据目录 `user://decks/` 中单独保存。

人机与同屏双人的双方使用当前选中的牌组。联机双方使用房主选中的牌组。

### 指定开局和回放

```sh
godot -- pve --preset=spread --seed=42
godot -- hotseat --preset=mixed
godot -- gallery
godot -- decks --preset=mixed
godot -- watch --name=deploy-r1-r2 --seat=1
godot -- watch --file=user://matches/战报文件名.json --seat=0
```

### 回归测试与导出

```sh
godot --headless -- test
godot --headless -- test-session
godot --headless -- sim --games=600 --preset-all
godot --headless -- sim --games=1800 --preset-all --p1=greedy
godot --audio-driver Dummy --fixed-fps 30 -- ui-test
```

最后一项需要图形环境，可在 Linux 上用 `xvfb-run -a` 启动。追加 `--captures=绝对目录` 可保存实机截图。测试涵盖卡表指纹、预构筑、牌组编辑与存档、确定性洗牌、规则和卡效、联机、回放、拖放和同屏换人。

安装与引擎匹配的 .NET 导出模板后可生成 x86-64 桌面版。

```sh
mkdir -p build/linux build/windows
godot --headless --export-release Linux
godot --headless --export-release Windows
```

## 项目结构

| 目录 | 内容 |
| --- | --- |
| [game](game) | [规则与投影](docs/规则引擎.md)、卡效解释器、卡表工具和回放读取 |
| [data](data) | [PF1 卡表、文案和预构筑](docs/卡表.md)。当前执行器实现 PF1 实际使用的 29 个 IR 操作，历史 DSL 文档中的其他操作属于设计资料 |
| [net](net) | 会话管理、联机同步、重连、机器人与批量模拟 |
| [ui](ui) | [主场景](ui/main.tscn)、菜单、图鉴、战场、输入与[按事件播放的动画](ui/Choreography.cs) |
| [assets/audio](assets/audio) | 主菜单和战场各有一首循环配乐，另有 22 个操作与战斗音效及胜、负、平三段结算曲。素材通过 GenMedia 调用 `elevenlabs/music/v2.5` 生成，经过剪辑、分层混音和响度调整。实战与回放共用[动画时间轴](ui/Choreography.cs) |
| [assets](assets) | 古典油画风格的 [36 张卡图](assets/cards)、[浮空城](assets/citadel.png)和[暮色战场](assets/arena.png)。插画由内置 imagegen 生成，[提示词](docs/art-prompts.md)与[每张卡的取样区域](ui/CardLibrary.cs)随项目保存 |
| [tests](tests) | 命令行回归和窗口交互测试 |
| [replays/golden](replays/golden) | 原版八个对局场景的双视角快照和事件 |

界面字体是 Noto Serif CJK SC Bold 和 Noto Sans CJK SC Regular 的项目用字子集，遵循 [SIL Open Font License 1.1](assets/fonts/OFL.txt)。添加新文案时请检查字形覆盖。旧版 Bun、Phaser、Colyseus 工程已移除，联机双方需要使用相同版本的新客户端。
