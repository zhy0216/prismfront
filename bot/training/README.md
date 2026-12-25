# 离线自我对弈训练与自动构筑

训练器是独立的 .NET 10 命令行项目。它在本机创建对局，每个机器人只收到自己的可见局面和合法操作。训练期间不会登录排位服、进入匹配队列、读取玩家战报或写入积分库。正式服只运行选定的策略和牌组。

## 运行一次训练

在仓库根目录执行以下命令。第一条运行快速自检，第二条从当前卡包的已发布配置开始训练。目录已有文件时请换一个新目录，以免覆盖上一轮结果。

```sh
dotnet run -c Release --project bot/training -- --check
dotnet run -c Release --project bot/training -- \
  --out build/bot-run-01 --seed 27001 --workers 4
```

默认包含几千场完整对局，耗时与 CPU 有关。只想验证流程时可以缩小样本。下面的命令会走完搜索和验收，样本量低于晋级门槛，最终沿用原配置。

```sh
dotnet run -c Release --project bot/training -- \
  --out build/bot-smoke --generations 1 --population 2 --pairs 1 --draft-games 4 --validation 4
```

| 参数 | 默认值 | 作用 |
| --- | --- | --- |
| `--phase` | `all` | `policy` 训练出牌与部署，`decks` 优化构筑，`draft` 训练选将，`all` 依次做三项，`teams` 训练轮抽阵容，`value` 训练局面模型，`verify` 复验已有结果，`challenge` 对比两个完整版本的纯胜率 |
| `--value-games` | 8400 | `value` 的自我对弈局数，范围 24 至 100,000 |
| `--sample-cache` | 未指定 | `value` 保存和复用完整的自我对弈样本批次，默认只在内存中处理 |
| `--features` | `auto` | `value` 使用起始模型的输入格式。指定 `hand` 时加入己方手牌和复活信息 |
| `--epochs` | 8 | `value` 训练每个网络的最大轮数，范围 1 至 100 |
| `--model-share` | 未指定 | 配合 `verify --policy`，指定第二个局面模型的权重，必须大于 0 且小于 1 |
| `--challenger` | 未指定 | `challenge` 模式下的挑战者配置文件，也可用 `original` 或 `current`。对手由 `--from` 指定 |
| `--target` | 90 | `challenge` 模式下构筑和轮抽各自要求的最低纯胜率，单位为百分比 |
| `--resume` | 未指定 | 从上次中断的 `challenge` 目录读取已完成的换边组，结果写入新的 `--out` 目录 |
| `--from` | `current` | 从当前打包配置、初始配置 `original` 或指定的配置文件开始 |
| `--seed` | 27001 | 确定变异、选牌和每场对局的种子。复现实验时沿用，继续训练或复验时换一段新的种子 |
| `--generations` | 4 | 决策和构筑两个阶段各自的训练代数 |
| `--population` | 12 | 每代候选数量。构筑阶段还保留上代的五套牌 |
| `--pairs` | 12 | 每个候选每代的对战组数。每组两局，复赛打三倍组数，策略复赛前三名再加赛六倍组数 |
| `--draft-games` | 1600 | 轮抽选将的探索对局数，默认双方都从当轮公开的候选中随机选择 |
| `--opponent` | 未指定 | `teams` 的固定陪练配置，支持文件、`current` 或 `original`。指定时至少训练四局 |
| `--tune-deck` | 未指定 | 在 `--phase decks` 时指定 1 至 5，只替换该编号的牌组 |
| `--validation` | 300 | 每项验收的对战组数。建议使用 100 的倍数，均匀覆盖四类场景和 25 种对阵 |
| `--workers` | CPU 核数的一半，最多 8 | 控制本地同时运行的对局数。调整并发数不会改变随机种子和选择顺序 |

## 怎样挑选策略和牌组

1. **决策训练**。在十项现有权重附近成对采样，分别上调和下调。候选先通过战术用例，再挑战起始策略和上代优胜者。双方使用相同预构筑、相同排位牌组、独立轮抽或相同随机合法牌组。下一代以领先策略各项权重的几何平均值为中心，逐代收窄搜索范围。策略复赛的前三名按复赛和加赛的合并成绩选出一名进入验收。斩杀判断、合法性检查和单步搜索预算保持固定。
2. **构筑优化**。从五套起始牌组出发，交换英雄及其专属卡、引入新英雄、调整卡牌份数、首发和塔技能。如果起始配置中已有学到的轮抽评分，每次生成候选时有四分之一的概率优先尝试高分英雄，搭配新抽取或从起始牌组继承的专属卡。对手的生成方式保持不变。每副牌都通过游戏的构筑校验。候选牌组对战起始牌组、上代优胜者、预构筑和随机合法牌组。每代保留五种阵容参加复赛。复赛按英雄组合去重，从前 15 种组合和原始阵容中选择总得分最高的五套。五套合计至少覆盖起始牌池那样多的英雄（当前为 10 名），同一英雄最多出现在其中三套。
3. **轮抽选将**。探索对局随机选将，随后双方以相同策略打完比赛。用两队的英雄和胜负结果拟合带正则化的逻辑回归，单独估计先手优势。基础配置训练单个英雄评分。已有阵容模型的配置会继续训练搭配、克制和首发。
4. **独立验收**。训练、复赛、验收和 `verify` 复验分别使用不同的种子区间。每组两局交换座位，双方各先手一次。先用同牌组和轮抽验证出牌策略。构筑和选将分别固定出牌策略验收。它们与出牌策略同时更新时，还要分别搭配新策略挑战完整旧版。组合未通过时保留已通过的出牌策略，沿用对应的旧牌组或旧选将方式。

胜、平、负分别得 1、0.5、0 分。以每组两局的平均得分为一个样本，估算下限为平均得分减去 1.96 倍样本标准误。至少 100 组且下限高于 50% 才通过。策略还须通过战术用例，且四类场景的各自得分率都不低于 45%。这些门槛用于筛选候选版本，对照得分率不能直接换算为玩家胜率。

## 训练局面模型

运行 `value` 后，训练器会用起始策略自我对弈，分别学习还有行动机会的局面和双方连续跳过后的局面。模型使用 .NET 在 CPU 上训练，同一个版本的裁判负责训练和验收。

```sh
dotnet run -c Release --project bot/training -- \
  --phase value --from current --value-games 16000 --epochs 8 \
  --seed 574631 --validation 500 --out build/bot-value-01
```

每五局安排一局构筑，其余为轮抽。约一半轮抽局随机选将，以覆盖较少使用的组合。每次行动前，从玩家视图提取双方的公开单位、技能、资源和牌数，模拟双方就此进入战斗。对局结束后，裁判给这些样本标上终局得分。对手手牌内容、牌库顺序和比赛随机数都不进入模型。

没有起始网络时，默认只用公开信息，每方 160 个输入。加入 `--features hand` 后，每方扩展为 224 个输入。训练时轮换观察座位，每条样本只记录一方能看到的信息。额外输入包括双方下轮可部署的英雄数量、当前可用的颜色，以及观察者手中可负担的牌数、随从攻防和可花费的水晶等。升级旧网络时分别在两个座位的原权重后补零。以后用 `--features auto` 续训即可保留该格式。训练报告的 `featuresPerSeat` 会记录实际输入数。

每 11 局留出一整局选择训练轮数，同一局的样本只进一个集合。两个网络分别最多保留 35 万和 5 万条样本，超出时均匀抽样。网络对两个座位共用参数，交换座位后评分变号。训练器用 Adam 降低交叉熵，连续四轮没有改善就停止。可在 `report.json` 的 `value/fit` 记录中检查各网络的样本数、每轮验证损失和选中的轮次。

续训时把上一次的配置交给 `--from`，换一批种子并指定新目录。配置带有局面模型时，训练器继承两个网络的权重和宽度，在新样本上重新计算归一化参数，并重置 Adam 的动量。每个网络先记录原模型在这批验证局上的损失 `startingLoss`。如果所有新轮次都未改善，保留该网络的原始权重，报告中 `bestEpoch` 为 0。

默认 `--lambda 1` 只用终局结果。起始配置已有局面模型时，可用 `--lambda 0.92` 启用 TD(λ) 续训。最后一个局面用实际得分，向前每一步取后续训练目标的 92% 和原模型对下一局面预测的 8%。预测时会屏蔽双方的手牌内容。每局单独计算，留出局与最终对照始终按实际赛果评估。

```sh
dotnet run -c Release --project bot/training -- \
  --phase value --from build/bot-value-01/profile.json --value-games 16000 --epochs 8 --lambda 0.92 \
  --seed 966012 --validation 500 --out build/bot-value-02
```

新策略先过战术检查，再用另一批种子验收对战表现。训练结果与搜索参数一并保存在 `planning`。用 `--phase verify --policy build/bot-value-01/policy-candidate.json` 可单独复验。要测两种模式的纯胜率，请使用完整配置运行 `challenge`。训练损失和晋级用的得分率都不能代替这项对照。

### 中断后继续收集样本

长时间训练时，可以从第一轮开始指定一个单独的缓存目录。训练器按种子顺序每 64 局保存一批，最后一批可少于 64 局。每批完整写入后才可复用。

```sh
dotnet run -c Release --project bot/training -- \
  --phase value --from current --seed 713599 --value-games 16000 \
  --sample-cache build/self-play-713599 --out build/value-attempt-01
```

中断后沿用上述命令，只把 `--out` 改为新目录，例如 `build/value-attempt-02`。可以调整并发数。训练器会核对裁判、机器人和训练器的构建标识、起始配置指纹、种子及输入维度。切换版本或策略时请使用新的缓存目录。缓存只用于本地训练，可在实验结束后删除。

缓存保存每局的原始观察和终局得分。重新运行时会从头拟合网络，并重新进行战术检查和验收对局。报告中 `games` 只统计本次实际进行的对局，`value/fit` 中的 `count` 统计全部自我对弈局数，其中 `reusedGames` 来自缓存。

### 合并两个局面模型

可以对两批自我对弈分别训练，再按比例合并评分。下面的命令保留第一份配置的搜索、构筑和轮抽策略，只对局面模型做组合。第一份模型占 46%，第二份占 54%。

```sh
dotnet run -c Release --project bot/training -- \
  --phase verify --from build/bot-value-01/policy-candidate.json \
  --policy build/bot-value-02/policy-candidate.json --model-share 0.54 \
  --seed 2719233 --validation 500 --out build/bot-combined-01
```

训练器分别合并可行动和回合结束时的网络。两个网络的隐藏单元数相加，每类上限为 64。若只有一份模型使用手牌信息，另一份模型为双方各自补零。合并结果要经过战术检查和换边验收。输出的 `policy-candidate.json` 可用于完整的 `challenge` 对照，`profile.json` 只接受通过验收的改动。

### 复验后续行动搜索

将下方的 `continuation` 字段合并到候选配置的 `planning` 对象，再运行 `challenge`。省略此字段时，原配置的行为和指纹保持不变。后续从配置继续训练时会保留搜索设置。

```json
{ "continuation": { "samples": 5, "finishWidth": 5, "weight": 0.65 } }
```

- `samples` 为 0 至 8。每次从对手公开剩余牌表中无放回抽样，按公开手牌数取前几张，模拟抽牌时继续使用同一排列。排名靠前的至多三个行动共用这一组抽样。每条路线最多向后计算八次行动，所有抽样合计最多增加 1,820 个分支。
- `weight` 为 0 至 1，表示抽样结果在最后选择中的权重。它或 `samples` 为 0 时，跳过抽样。
- `finishWidth` 为 0 至 8。对手已无法回应时，每层最多保留这么多种走法，逐步比较继续出牌和结束本轮的收益。设为 0 可单独关闭此功能。

### 评估本轮剩余的水晶和调遣机会

可在候选配置的 `planning` 中加入 `resources`，再用相同种子和对手比较修改前后的表现。省略时沿用原有评分。示例中的七项系数都在 0 至 20 之间。

```json
{ "resources": { "pass": 0.8, "board": 0.2, "defeat": 7.5, "shift": 0.6, "counter": 1.1, "last": 1.25, "saving": 0.35 } }
```

- `pass`、`board`、`defeat` 分别调整剩余水晶时跳过的代价、预演战斗后的场上人数差和即将战败的惩罚。
- 对方还有水晶时，`shift` 和 `counter` 衡量提前调遣的风险，后者只在对方尚未用塔技能时生效。`last` 衡量用尽水晶的代价。如果当前行动会迫使对方回应才能避免失败，免去这三项代价。
- `saving` 根据双方手牌张数估计保留水晶的价值，只在仍能继续出牌且启用了局面模型时生效。

## 训练轮抽阵容

用 `teams` 从任意起始配置学习阵容。每局独立随机首发组合和调遣、净化两种塔技能，估计队友搭配、敌方克制、颜色和后备选择对战果的贡献。英雄组合比单个英雄多，建议增加探索局数。

```sh
dotnet run -c Release --project bot/training -- \
  --phase teams --from current --draft-games 12000 --validation 500 \
  --seed 612601 --out build/bot-teams-01
```

模型保存在候选配置的 `selection` 字段。选将时从公开英雄池抽样估计后续候选，并模拟双方选将。每个选项使用同一组独立于对局的随机种子。选完后按首发组合和后备评分决定出场顺序。用 `--phase verify --draft build/bot-teams-01/draft-candidate.json` 可以复验完整选将模型，保留原有出牌策略。

训练器会按塔技能分别估计队友配合和敌方英雄对战果的影响，保存为 `selection.tower`。双方选完英雄后，机器人将基础分差与六名已公开英雄的对应分差相加，负分时采用备选技能。同分或配置没有这项参数时使用 `towerSkill`。对手尚未确认的首发顺序和塔技能不参与决策。

要比较选将搜索的深度，可在候选配置中设置 `selection.lookahead`。默认值 0 表示模拟后续轮次时直接按评分选人。设为 1 到 96 时，每个当前选项会采样相应次数，后续轮次再逐个比较所有可选英雄，直到双方阵容完整。开启后可用 `selection.advantage` 调整阵容分差基准，默认值为 0。继续训练阵容时会保留这两项设置。

如果已经保存了上一版配置，可以将它作为固定陪练，学习同一位英雄在不同打法下的表现。

```sh
dotnet run -c Release --project bot/training -- \
  --phase teams --from build/bot-value-01/profile.json --opponent build/bot-value-01/initial.json \
  --draft-games 12000 --validation 500 --seed 817903 --out build/bot-teams-02
```

上例包含 3,000 组换边对局，另外 6,000 局由两个版本各自自我对弈。换边时固定陪练使用自己的完整策略，训练方每次有 40% 的概率随机选将，并随机调整首发和塔技能。拟合时单独估计两套策略的整体差距，再按己方和陪练分别估计英雄及颜色的影响。报告会列出陪练指纹和换边对局数。训练结束后仍要与起始策略独立对照，配合 `challenge` 才能确认对指定版本的纯胜率。

### 单独改进一套牌

如果分项成绩显示某套牌表现偏弱，可以固定另外四套，只搜索它的替代方案。例如下面的命令针对第五套。新牌组须分别通过与原第五套的直接对战以及对起始五套牌的轮换对战。两轮使用不同种子。任一项未通过，输出就会保留原配置。

```sh
dotnet run -c Release --project bot/training -- \
  --phase decks --tune-deck 5 --from build/bot-run-01/profile.json \
  --out build/bot-single-05 --seed 831009 --validation 400
```

## 读取结果和再次训练

| 文件 | 内容 |
| --- | --- |
| `summary.md` | 中文验收表、分场景和分牌组成绩、前后权重、选将评分、输出牌组和塔技能 |
| `report.json` | 运行参数、各阶段种子、成绩及验收记录。每一代都会更新 |
| `initial.json` | 本次起始配置 |
| `policy-candidate.json`、`decks-candidate.json`、`draft-candidate.json` | 进入验收的候选版本，可能未通过 |
| `after-policy.json` | 已完成策略验收的中间结果，可以接着优化牌组 |
| `after-decks.json` | 构筑验收后的中间结果，可配合 `--phase draft --from 文件` 继续训练选将 |
| `profile.json` | 完整执行后输出的配置。未通过的部分自动沿用起始版本 |

下面的例子对第一轮的出牌策略和牌组做独立复验。如已通过轮抽验收，可加上 `--draft build/bot-run-01/profile.json`。三个参数可分别指向不同文件，也可只提供其中一项。之后用 `--from build/bot-check-02/profile.json` 可以继续训练。

复验通过新牌组后，训练器会另做一轮对照。起始版和新版各自打 `--validation` 组，对手使用起始策略，交替使用 13 套预构筑和新生成的随机合法牌组。两版面对相同的对手、先后手和牌序种子。额外成绩单独列出，不参与筛选。

```sh
dotnet run -c Release --project bot/training -- \
  --phase verify --from current --seed 219401 --validation 400 \
  --policy build/bot-run-01/profile.json --decks build/bot-run-01/profile.json \
  --out build/bot-check-02
```

## 对固定版本验收纯胜率

训练时的得分率给平局半分。要考察完整机器人的胜率，用 `challenge` 将两个版本直接对战。纯胜率等于胜局数除以全部局数，含平局。两个模式都至少完成 100 组换边对局并分别达到目标才会标记达标。使用未参与搜索或筛选的种子，构筑建议使用 25 的倍数组，覆盖两边五套阵容的所有组合。

```sh
dotnet run -c Release --project bot/training -- \
  --phase challenge --from current --challenger build/bot-run-01/profile.json \
  --seed 471591 --validation 1000 --target 90 --out build/bot-challenge-01
```

上例每种模式打 2,000 局，双方面对相同的换边种子。每个版本按自己的配置选牌和出牌。输出目录保存完整的 `baseline.json`、`challenger.json`、`report.json` 和 `summary.md`，只做对照，不替换任何配置。复测时可将 `--from` 指向之前保存的 `baseline.json`，并核实卡包和双方指纹。

在 `pairs.csv` 中，每行是一组换边对局，列出模式、种子、双方牌组编号和挑战者先后手各自的结果。构筑编号从 1 开始，轮抽留空。每完成 100 组和每个模式结束时写入一次。中途取消时可用它排查问题，最终是否达标请看完整报告。构筑成绩按挑战者的牌组和对手的牌组分别汇总。

### 继续中断的对照赛

如果上面的命令中途停止，保留原目录，使用同一版程序、卡包、种子、组数和目标继续。只使用自己保留的原始记录。对照赛会复用已完成的胜负，换了程序或策略后请重新开始。

```sh
previous=build/bot-challenge-01
dotnet run -c Release --project bot/training -- \
  --phase challenge --from "$previous/baseline.json" --challenger "$previous/challenger.json" \
  --seed 471591 --validation 1000 --target 90 --resume "$previous" --out build/bot-challenge-resumed
```

训练器核实双方完整配置，检查每行的模式、种子、牌组顺序和胜负格式。若末行未写完，重新对战这一组。每种已有记录的模式会重打最后一组，先后手结果必须都与原记录一致。每组只统计一次。`resume.json` 列出此前记录的组数、直接复用的组数和本次实际打的局数。

## 让排位服使用新结果

把验收后的 `profile.json` 放在 `bot/profiles/` 下，用文件中的 `bundle` 值命名并保留 `.json` 后缀。例如 `bot/profiles/pf1@3cc96c64270d4c39.json`。重新构建后运行 `./tests/ranked.sh`。按[排位服发布说明](../../docs/联机与模拟.md#正式服)发布后，核对 `/health` 中的 `bundle` 和 `botProfile` 与中文报告一致。

不同卡包的配置分别保留。训练器拒绝导入其他卡包或规则版本的配置。排位服始终只查找当前卡包对应的文件，找不到时使用初始策略。训练程序和对局数据不会打进排位服务。
