// 出牌不合法时给玩家看的中文原因。
//
// 色门是 PF1 的核心张力（部署了哪两名英雄决定哪一色手牌打得出），但引擎只回
// `color_locked` 这种协议码；不翻译的话，玩家看到的只是"牌变灰、拖不动"，
// 第一反应是客户端坏了，而不是自己没部署对应颜色的英雄。

export const COLOR_NAMES: Readonly<Record<string, string>> = {
  red: "红",
  green: "绿",
  blue: "蓝",
};

export interface IllegalMove {
  readonly reason: string | null;
  readonly missingColors: readonly string[];
}

/** 一条置灰手牌的人话解释；`reason === null`（合法）返回空串。 */
export function illegalReasonText(move: IllegalMove): string {
  switch (move.reason) {
    case null:
      return "";
    case "color_locked": {
      const names = move.missingColors.map((color) => COLOR_NAMES[color] ?? color).join("、");
      return `缺少${names}色光源：对应颜色的英雄不在场，这张牌打不出`;
    }
    case "not_enough_crystals":
      return "水晶不足";
    case "slot_occupied":
      return "战线没有空格";
    case "wrong_player":
      return "等待对方行动";
    case "awaiting_input":
      return "等待结算选择";
    case "wrong_phase":
      return "当前阶段不能出牌";
    case "game_over":
      return "对局已结束";
    default:
      return `不可用（${move.reason}）`;
  }
}

/** 部署面板的手牌颜色摘要，例如 `手牌颜色：红×5 —— 部署同色英雄才能打出`。 */
export function handColorHint(counts: ReadonlyMap<string, number>): string {
  const parts: string[] = [];
  for (const color of ["red", "green", "blue"]) {
    const count = counts.get(color) ?? 0;
    if (count > 0) parts.push(`${COLOR_NAMES[color]}×${count}`);
  }
  if (parts.length === 0) return "";
  return `手牌颜色：${parts.join(" ")} —— 部署同色英雄才能打出`;
}
