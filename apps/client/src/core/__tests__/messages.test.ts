import { expect, test } from "bun:test";
import { handColorHint, illegalReasonText } from "../messages.ts";

test("色门锁牌：点名缺哪一色光源", () => {
  const text = illegalReasonText({ reason: "color_locked", missingColors: ["red"] });
  expect(text).toContain("红");
  expect(text).toContain("光源");
});

test("色门锁牌：多色用顿号连接", () => {
  const text = illegalReasonText({ reason: "color_locked", missingColors: ["red", "blue"] });
  expect(text).toContain("红、蓝");
});

test("常见拒绝码有对应人话；合法（null）为空串", () => {
  expect(illegalReasonText({ reason: "not_enough_crystals", missingColors: [] })).toBe("水晶不足");
  expect(illegalReasonText({ reason: "wrong_player", missingColors: [] })).toBe("等待对方行动");
  expect(illegalReasonText({ reason: null, missingColors: [] })).toBe("");
});

test("未知拒绝码原样透出，不吞掉", () => {
  expect(illegalReasonText({ reason: "some_new_code", missingColors: [] })).toContain(
    "some_new_code",
  );
});

test("部署提示：手牌颜色按固定顺序汇总，零张的颜色不出现", () => {
  const counts = new Map([
    ["blue", 1],
    ["red", 4],
  ]);
  expect(handColorHint(counts)).toBe("手牌颜色：红×4 蓝×1 —— 部署同色英雄才能打出");
  expect(handColorHint(new Map())).toBe("");
});
