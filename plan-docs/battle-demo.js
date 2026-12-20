// 第四回合的单轮演示。牌面取自 data/cards.json 和 data/descriptions.json。
(() => {
  "use strict";

  const baseHp = 40;

  function hero(name, color, atk, hp, armor, text, passive, active) {
    return {
      name, kind: "hero", color, cost: 0, atk, hp, armor, text, quick: false,
      passive: { name: passive[0], text: passive[1] },
      active: { name: active[0], cost: active[1], text: active[2] }
    };
  }
  function unit(name, color, cost, atk, hp, text) {
    return { name, kind: "unit", color, cost, atk, hp, armor: 0, text, quick: false };
  }
  function spell(name, color, cost, text, quick = false) {
    return { name, kind: "spell", color, cost, atk: 0, hp: 0, armor: 0, text, quick };
  }
  const cards = {
    HERO_BRIAR: hero("棘冠亡后", "green", 3, 6, 1, "引来多路攻击，让每名攻击者受伤。",
      ["棘刺", "每次受攻击时，对攻击者反击1伤。"], ["荆棘甲", 2, "自身本轮获得嘲讽和3点护甲。"]),
    HERO_RED: hero("燎火汗王", "red", 5, 4, 0, "用低费随从抢占空位，擂鼓齐攻。",
      ["轻骑", "相邻的1至2费友方随从攻击+1。"], ["催锋", 1, "快速施法。一名友方随从本轮攻击+2。"]),
    HERO_VOID: hero("虚空裁官", "blue", 4, 5, 0, "先沉默敌军，再让寂灭行者清场。",
      ["定罪", "战前对正面已沉默的敌军造成3伤。"], ["封印", 2, "沉默一名敌军并清除其附魔。"]),
    HERO_SPRING: hero("长春花母", "green", 3, 7, 0, "让花木活过战斗，逐轮壮大队伍。",
      ["繁花", "战后，相邻友方随从各永久获得+1/+1。"], ["甘露", 1, "为一名受伤的友军恢复3点生命。"]),
    HERO_FROST: hero("霜潮女王", "blue", 3, 5, 1, "眩晕关键敌军，让冰狱镇守追击。",
      ["冰甲", "每有一名敌军陷入眩晕，自身本轮护甲+1。"], ["霜封", 2, "使一名敌军本轮眩晕。"]),
    HERO_SUN: hero("焚日祭司", "red", 4, 6, 0, "用火羽渡鸦消耗基地，留火球术收尾。",
      ["余烬", "战前若正面敌军已受伤，敌方基地受2伤。"], ["日灼", 2, "对一名敌军或敌方基地造成2伤。"]),
    R02: unit("焰鬃斗士", "red", 2, 4, 2, "正面出击，空位直攻基地。"),
    G07: unit("圣枝护卫", "green", 3, 3, 2, "圣盾。抵挡一次伤害。"),
    G23: unit("饮露灵鹿", "green", 2, 3, 3, "每次战后，相邻友军各恢复2点生命。"),
    R23: unit("火羽渡鸦", "red", 2, 3, 1, "入场时对敌方基地造成1点伤害。"),
    B23: unit("冰狱镇守", "blue", 4, 3, 5, "战前对正面眩晕的敌军造成4伤。"),
    B25: spell("寒星", "blue", 2, "快速施法。使一名敌军本轮眩晕。", true),
    R25: spell("焚心烙印", "red", 2, "一名敌军受3伤，眩晕则敌基地受2伤。"),
    G25: spell("春潮漫野", "green", 3, "全体友军永久获得+1/+1。"),
    R09: spell("火球术", "red", 4, "对任一单位或基地造成6点伤害。")
  };
  for (const id in cards) cards[id].id = id;

  function spawn(id) {
    if (!id) return null;
    const { atk, hp, armor } = cards[id];
    return { id, atk, hp, maxHp: hp, armor, stun: false, shield: id === "G07", used: false };
  }
  function start() {
    const enemy = [null, "R02", "HERO_BRIAR", null, "HERO_RED", null, "HERO_VOID", "G07", null].map(spawn);
    const mine = [null, "G23", null, "HERO_SPRING", "HERO_FROST", null, "R23", null, "HERO_SUN"].map(spawn);
    mine[3].hp -= 2;
    return {
      rows: [enemy, mine], hp: [baseHp - 12, baseHp - 8], mana: [2, 6],
      hand: ["B25", "R25", "G23", "B23", "G25", "R09"], shifted: false, passed: false
    };
  }

  function targets(state, action) {
    const [type, index] = action.split(":");
    const mine = state.rows[1], caster = mine[index], mana = state.mana[1];
    const slots = (side, test = Boolean) =>
      state.rows[side].flatMap((u, i) => test(u, i) ? [side + ":" + i] : []);
    if (type === "move") {
      if (!caster || caster.stun || state.shifted || mana < 1) return [];
      return slots(1, (u, i) => !u && Math.abs(i - index) === 1);
    }
    if (type === "skill") {
      const skill = cards[caster?.id]?.active;
      if (!skill || caster.used || caster.stun || mana < skill.cost) return [];
      if (caster.id === "HERO_SPRING") return slots(1, u => u && u.hp < u.maxHp);
      if (caster.id === "HERO_FROST") return slots(0, u => u && !u.stun);
      return [...slots(0), "0:base"];
    }
    const card = cards[state.hand[index]];
    if (type !== "hand" || !card || mana < card.cost) return [];
    if (!mine.some(u => u && cards[u.id].kind === "hero" && cards[u.id].color === card.color)) return [];
    if (card.kind === "unit") return slots(1, u => !u);
    if (card.id === "G25") return ["all"];
    if (card.id === "R09") return [...slots(0), "0:base", ...slots(1), "1:base"];
    return slots(0);
  }

  function hit(u, amount) {
    if (u.shield) {
      u.shield = false;
      return;
    }
    const blocked = Math.min(amount, u.armor);
    u.armor -= blocked;
    u.hp -= amount - blocked;
  }
  function grow(u) { u.atk++; u.maxHp++; u.hp++; }
  function heal(u, amount) { u.hp = Math.min(u.maxHp, u.hp + amount); }

  function apply(state, action, target) {
    const next = structuredClone(state);
    const [type, index] = action.split(":");
    const [side, slot] = target.split(":");
    const mine = next.rows[1], caster = mine[index];
    if (type === "move") {
      mine[slot] = caster;
      mine[index] = null;
      next.mana[1]--;
      next.shifted = next.passed = true;
      return next;
    }
    const skill = type === "skill";
    const id = skill ? caster.id : next.hand.splice(index, 1)[0];
    const card = cards[id];
    next.mana[1] -= skill ? card.active.cost : card.cost;
    if (skill) caster.used = true;
    // 普通行动后对手自动让过。快速施法打断连续让过，仍由我方行动。
    next.passed = !card.quick;
    const u = next.rows[side]?.[slot];
    if (card.kind === "unit") {
      mine[slot] = spawn(id);
    } else if (id === "G25") {
      mine.filter(Boolean).forEach(grow);
    } else if (id === "HERO_SPRING") {
      heal(u, 3);
    } else if (id === "B25" || id === "HERO_FROST") {
      const queen = mine.find(ally => ally?.id === "HERO_FROST");
      if (!u.stun && queen) queen.armor++;
      u.stun = true;
    } else {
      const damage = { HERO_SUN: 2, R25: 3, R09: 6 }[id];
      if (slot === "base") next.hp[side] -= damage;
      else {
        if (id === "R25" && u.stun) next.hp[0] -= 2;
        hit(u, damage);
        if (u.hp <= 0) next.rows[side][slot] = null;
      }
    }
    return next;
  }

  function forecast(state) {
    const after = structuredClone(state), dead = [];
    const [enemy, mine] = after.rows;
    function removeFallen() {
      after.rows.forEach((row, side) => row.forEach((u, i) => {
        if (u && u.hp <= 0) {
          dead.push(side + ":" + i);
          row[i] = null;
        }
      }));
    }
    // 战前击杀会改变直攻路线。
    mine.forEach((u, i) => {
      const foe = enemy[i];
      if (!u || !foe) return;
      if (u.id === "HERO_SUN" && foe.hp < foe.maxHp) after.hp[0] -= 2;
      if (u.id === "B23" && foe.stun) hit(foe, 4);
    });
    removeFallen();
    const beforeStrike = after.rows.map(row=>row.map(unit=>unit?.id ?? null));
    // 双方同时出击，所有攻击与棘刺都结算完再移除单位。
    after.rows.forEach((row, side) => row.forEach((u, i) => {
      if (!u || u.stun) return;
      const target = after.rows[1 - side][i];
      if (!target) after.hp[1 - side] -= u.atk;
      else {
        hit(target, u.atk);
        if (target.id === "HERO_BRIAR") hit(u, 1);
      }
    }));
    removeFallen();
    mine.forEach((u, i) => {
      if (!u) return;
      for (const ally of [mine[i - 1], mine[i + 1]]) {
        if (!ally) continue;
        if (u.id === "G23") heal(ally, 2);
        if (u.id === "HERO_SPRING" && cards[ally.id].kind === "unit") grow(ally);
      }
      if (u.id === "HERO_FROST") u.armor = Math.min(u.armor, cards[u.id].armor);
    });
    for (const u of enemy) if (u) u.stun = false;
    const loss = state.hp.map((hp, side) => hp - after.hp[side]);
    return { loss, dead, after, beforeStrike };
  }

  window.Demo = { baseHp, cards, start, targets, apply, forecast };
})();
