# 排位机器人配置与复验

每个卡包有一份独立配置。JSON 文件包含十项局面评分权重、五套构筑、对应的塔技能和轮抽选将评分。带有 `planning` 和 `selection` 时还包括多步搜索参数、局面网络与阵容模型。同名 Markdown 文件列出复验结果、每套牌的卡牌数量和英雄登场顺序。排位服只读取与当前卡包匹配的 JSON。

本次发布保留网页客户端的卡包 `pf1@3cc96c64270d4c39`。仓库里已调整平衡的 `pf1@23c2fff941d0c9a8` 有单独的训练结果。下次单独更新排位服前，先比对线上 [健康检查](https://playprismfront.com/health) 的 `bundle` 和待发布卡表的 `bundleId`。需要更换卡包时，按[正式服说明](../../docs/联机与模拟.md#正式服)同步更新客户端。

## 线上卡包复验

[最新对照报告](pf1@3cc96c64270d4c39.md)使用的挑战者为 `e4d98d5b8033`，对手为训练前线上配置 [`d7fc98670c75`](../training/baselines/d7fc98670c75.json)。在仓库根目录执行以下命令，从已提交的源码构建训练器。卡表取自 `f50fbf7`，不覆盖工作区里的开发版卡表。此次复验使用 .NET 10 和 Linux x64。

```sh
work="$(mktemp -d)"
git archive HEAD -- bot game net tests/BotTests.cs data/presets.json | tar -x -C "$work"
git show f50fbf7:data/cards.json > "$work/data/cards.json"
dotnet build "$work/bot/training" -c Release
trainer="$work/bot/training/bin/Release/net10.0/Prismfront.Training.dll"
seed=943751273
pairs=5000
dotnet "$trainer" --phase challenge --from "$work/bot/training/baselines/d7fc98670c75.json" \
  --challenger current --seed "$seed" --validation "$pairs" --target 90 --out "$work/replay"
cmp "$work/replay/challenger.json" "$work/bot/profiles/pf1@3cc96c64270d4c39.json"
for file in pairs.csv report.json
do
  cmp "$work/replay/$file" "$work/bot/training/results/e4d98d5b8033/$seed/$file"
done
```

上述命令重新对战 20,000 局，可能需要几个小时。复查筛选阶段时，将 `seed` 改为 `581289527`，`pairs` 改为 `1000`，并使用新的输出目录。对照赛意外中断时，可以[接着打完剩余的组](../training/README.md#继续中断的对照赛)。训练或筛选下一版时需要更换种子。

## 复现第一轮训练环境

以下命令在临时目录中还原规则 27 和第一轮训练器，工作区中的卡包保持不变。在仓库根目录运行。表中的版本号对应 `data/cards.json` 的来源。

| 卡包 | 卡表提交 | 构筑搜索种子 | 代数 | 每代候选 | 每个候选的换边组数 |
| --- | --- | ---: | ---: | ---: | ---: |
| [pf1@3cc96c64270d4c39](../training/baselines/d7fc98670c75.md) | `f50fbf7` | 173901 | 5 | 16 | 15 |
| [pf1@23c2fff941d0c9a8](pf1@23c2fff941d0c9a8.md) | `238c379` | 987221 | 5 | 12 | 16 |

```sh
work="$(mktemp -d)"
git archive 757180a -- bot game net tests/BotTests.cs data/presets.json | tar -x -C "$work"
git show f50fbf7:data/cards.json > "$work/data/cards.json"
dotnet build "$work/bot/training" -c Release
trainer="$work/bot/training/bin/Release/net10.0/Prismfront.Training.dll"
```

下例使用表中第一行的卡包。复现另一行时，需同时修改上方 `git show` 的卡表提交和下方构筑搜索的参数。两个卡包都保留了起始出牌和部署权重，因此可以分别从 `original` 复现构筑和轮抽。

```sh
dotnet "$trainer" --phase decks --from original --seed 173901 \
  --generations 5 --population 16 --pairs 15 --validation 400 --out "$work/decks"
dotnet "$trainer" --phase draft --from original --seed 353902 \
  --draft-games 2400 --validation 500 --out "$work/draft"
dotnet "$trainer" --phase verify --from original --seed 4902271 --validation 600 \
  --decks "$work/decks/profile.json" --draft "$work/draft/profile.json" --out "$work/first"
```

## 单独改进线上卡包的第五套牌

`pf1@23c2fff941d0c9a8` 使用上一步的结果。`pf1@3cc96c64270d4c39` 的第一轮复验中，第五套对上旧版五套牌的得分率为 40.83%。固定前四套，用已学到的轮抽评分继续搜索第五套，得到长春花母、翠冠驭灵者和霜泉灵女的组合。

```sh
dotnet "$trainer" --phase decks --from "$work/first/profile.json" --tune-deck 5 \
  --seed 1448961 --generations 4 --population 14 --pairs 15 --validation 400 --out "$work/refined"
```

| 测试对手 | 胜 / 负 / 平 | 得分率 | 估算下限 |
| --- | --- | ---: | ---: |
| 第一轮第五套 | 568 / 209 / 23 | 72.44% | 69.28% |
| 第一轮五套轮换 | 442 / 330 / 28 | 57.00% | 53.53% |

两项都通过后，再将五套牌一起与训练前的机器人对战。使用[复验命令](#复验第一轮配置)时，可以将 `profile` 指向 `"$work/refined/profile.json"` 复验刚生成的配置。

## 出牌与部署的验收

第一轮中两个卡包的候选权重在独立对局中的估算下限均低于 50%，因此当时的发布配置保留原权重。可用 `--phase policy --from original --seed 987221` 单独复现这一阶段，代数、候选数和对战组数按表设置。

| 卡包 | 代数 | 每代候选 | 每个候选的换边组数 | 验收组数 | 胜 / 负 / 平 | 得分率 | 估算下限 |
| --- | ---: | ---: | ---: | ---: | --- | ---: | ---: |
| `pf1@3cc96c64270d4c39` | 6 | 16 | 24 | 600 | 580 / 557 / 63 | 50.96% | 48.51% |
| `pf1@23c2fff941d0c9a8` | 5 | 12 | 16 | 400 | 390 / 352 / 58 | 52.38% | 49.37% |

## 复验第一轮配置

如只需复验，构建后可直接指定仓库中的配置文件，不需要重跑搜索。以下命令让新旧牌组在相同出牌策略下交叉对战，再固定出牌策略比较两种轮抽选法。额外的对照赛使用相同预构筑和随机牌组来检验双方遇到其他对手时的表现。复验 `pf1@23c2fff941d0c9a8` 时，记得改用对应卡表、配置文件和种子 `4902271`。

```sh
profile=bot/training/baselines/d7fc98670c75.json
dotnet "$trainer" --phase verify --from original --seed 9113161 --validation 600 \
  --decks "$profile" --draft "$profile" --out "$work/verify"
cmp "$profile" "$work/verify/profile.json"
```

复验既有报告时用报告内的种子。进一步训练请换用新的种子，参见[训练说明](../training/README.md)。
