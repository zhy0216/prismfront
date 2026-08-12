import type {
  ClientEvent,
  PlayerId,
  PlayerView,
  ServerMsg,
  SnapshotMsg,
  Transport,
} from "@prismfront/shared";
import { type GameObjects, Scene } from "phaser";
import {
  CARD_FACE_HEIGHT,
  CARD_FACE_WIDTH,
  CARD_TEMPLATE_ASSETS,
  type ClientCardData,
  type Color,
  cardFaceSpec,
} from "../core/card-face.ts";
import { createCardFaceTexture } from "../core/card-texture.ts";
import { Director, type RenderContext } from "../core/director.ts";
import { IntentController } from "../core/input.ts";
import {
  absoluteSlotToWorld,
  BOARD_CARD_HEIGHT,
  BOARD_CARD_WIDTH,
  beamPath,
  DESIGN_HEIGHT,
  DESIGN_WIDTH,
  ROW_Y,
  SLOT_H,
  SLOT_W,
  worldPointToSlot,
} from "../core/layout.ts";
import { illegalReasonText } from "../core/messages.ts";
import { configureDesignCamera, RENDER_DENSITY, TEXT_SAFE_PADDING } from "../core/rendering.ts";
import { BUS_EVENTS, MATCH_BUS } from "./match-bus.ts";

const SLOT_FILL = 0x25304a;
const SLOT_STROKE = 0x5972a5;
const DROP_SLOT_FILL = 0x246c63;
const DROP_SLOT_STROKE = 0x6ee7d8;
const HAND_CARD_WIDTH = 150;
const HAND_CARD_HEIGHT = HAND_CARD_WIDTH * (CARD_FACE_HEIGHT / CARD_FACE_WIDTH);
const HAND_CARD_PITCH = HAND_CARD_WIDTH + 30;

function fallbackColor(cardId: string): Color {
  const id = cardId.toUpperCase();
  if (id.includes("GREEN") || id.startsWith("PF1_G")) return "green";
  if (id.includes("RED") || id.startsWith("PF1_R")) return "red";
  return "blue";
}

function fallbackCard(
  cardId: string,
  tags?: { readonly atk: number; readonly health: number; readonly cost: number },
): ClientCardData {
  const color = fallbackColor(cardId);
  return {
    id: cardId,
    name: { zh: displayCardLabel(cardId) },
    kind: cardId.includes("HERO") ? "hero" : "minion",
    ...(tags === undefined ? {} : { cost: tags.cost }),
    colors: [color],
    ...(tags === undefined ? {} : { atk: tags.atk, health: tags.health }),
  };
}

interface DragPointer {
  readonly worldX: number;
  readonly worldY: number;
}

function displayCardLabel(label: string): string {
  return label.replaceAll("_", " ").replaceAll("-", " ");
}

class PhaserRenderContext implements RenderContext {
  private readonly scene: MatchScene;

  constructor(scene: MatchScene) {
    this.scene = scene;
  }

  animate(
    kind: Parameters<RenderContext["animate"]>[0],
    events: readonly ClientEvent[],
    durationMs: number,
    signal: AbortSignal,
  ): Promise<void> {
    MATCH_BUS.emit(BUS_EVENTS.beat, { kind, events });
    return new Promise((resolve) => {
      const timer = this.scene.time.delayedCall(durationMs, resolve);
      signal.addEventListener(
        "abort",
        () => {
          timer.remove(false);
          resolve();
        },
        { once: true },
      );
    });
  }

  complete(kind: Parameters<RenderContext["complete"]>[0], events: readonly ClientEvent[]): void {
    MATCH_BUS.emit(BUS_EVENTS.beat, { kind, events, complete: true });
  }

  idle(): void {
    MATCH_BUS.emit(BUS_EVENTS.idle);
  }
}

export class MatchScene extends Scene {
  private viewer: PlayerId = 0;
  private view: PlayerView | null = null;
  private readonly units = new Map<number, GameObjects.Container>();
  private readonly boardObjects: GameObjects.GameObject[] = [];
  private readonly friendlySlots = new Map<number, GameObjects.Rectangle>();
  private readonly handObjects: GameObjects.GameObject[] = [];
  private readonly beams: GameObjects.Graphics[] = [];
  private director!: Director;
  private transport: Transport | undefined;
  private intent: IntentController | null = null;
  private authoritative: PlayerView | null = null;
  private lastSnapshotSeq = -1;
  private pendingEventSeq = -1;
  private autoActed = "";
  // HotseatTransport owns both controllers when autoplay is requested. Letting
  // MatchScene also submit would race the two sockets at the same seq.
  private readonly autoplay =
    new URLSearchParams(location.search).has("autoplay") &&
    !new URLSearchParams(location.search).has("hotseat");
  private lastLegal: SnapshotMsg["legal"] | null = null;
  private endLabel!: GameObjects.Text;
  private notice!: GameObjects.Text;
  private noticeTimer: { remove(dispatchCallback?: boolean): void } | null = null;

  constructor(transport?: Transport) {
    super("MatchScene");
    this.transport = transport;
  }

  create(): void {
    configureDesignCamera(this);
    this.cameras.main.setBackgroundColor(0x0c1222);
    this.endLabel = this.add
      .text(DESIGN_WIDTH / 2, DESIGN_HEIGHT / 2, "", {
        color: "#ffffff",
        backgroundColor: "#16213cee",
        fontSize: "40px",
        padding: { x: 28, y: 20 },
        resolution: RENDER_DENSITY,
      })
      .setOrigin(0.5)
      // The board is redrawn when the viewer seat is assigned, so creation
      // order is not enough to keep the result banner above board objects.
      // Keep it in a dedicated top layer instead of letting slot outlines and
      // the centre title bleed through the end-of-match message.
      .setDepth(1_000)
      .setVisible(false);
    // 出牌被拒/被锁的原因浮层：位于己方战线与手牌之间，短暂显示后自动消失。
    this.notice = this.add
      .text(DESIGN_WIDTH / 2, 796, "", {
        color: "#ffd9a0",
        backgroundColor: "#101522ee",
        fontSize: "24px",
        padding: { x: 18, y: 10 },
        resolution: RENDER_DENSITY,
      })
      .setOrigin(0.5)
      .setDepth(950)
      .setVisible(false);
    this.drawBoard();
    this.director = new Director(new PhaserRenderContext(this));
    document.body.dataset.directorReady = "true";
    MATCH_BUS.on(
      BUS_EVENTS.beat,
      ({ events, complete }: { events: readonly ClientEvent[]; complete?: boolean }) =>
        this.renderBeat(events, complete === true),
    );
    MATCH_BUS.on(BUS_EVENTS.idle, () => {
      if (this.authoritative !== null) {
        this.view = this.authoritative;
        this.renderView(this.authoritative);
      }
    });
    this.transport?.onMessage((message) => this.onServerMessage(message));
    MATCH_BUS.on(
      BUS_EVENTS.input,
      (action: { kind: string; hero?: number; value?: number | string | null }) => {
        if (action.kind === "pass") this.intent?.pass();
        else if (
          action.kind === "deploy-place" &&
          typeof action.hero === "number" &&
          typeof action.value === "number"
        ) {
          this.intent?.placeHero(action.hero, action.value);
        } else if (action.kind === "deploy-hover") {
          this.highlightDeployTargets(typeof action.value === "number" ? action.value : null);
        } else if (action.kind === "deploy") this.intent?.commitDeploy();
        else if (action.kind === "respond") this.intent?.respond(action.value ?? null);
      },
    );
    document.addEventListener("visibilitychange", () => {
      if (document.hidden) this.director.fastForward();
    });
    this.scene.launch("HudScene");
    this.scene.launch("OverlayScene");
    document.body.dataset.clientReady = "true";
  }

  setTransport(transport: Transport): void {
    this.transport = transport;
    transport.onMessage((message) => this.onServerMessage(message));
  }

  renderBeat(events: readonly ClientEvent[], complete = false): void {
    if (complete) {
      for (const beam of this.beams) beam.destroy();
      this.beams.length = 0;
      document.body.dataset.lastBeatComplete = "true";
      return;
    }
    for (const beam of this.beams) beam.destroy();
    this.beams.length = 0;
    const eventView = this.authoritative ?? this.view;
    if (eventView === null) return;
    for (const event of events) {
      if (event.name !== "struck" || event.source === null || event.source === undefined) continue;
      const source = eventView.entities[event.source];
      if (source === undefined || !("owner" in source) || source.slot === null) continue;
      const target =
        event.target === null || event.target === undefined
          ? undefined
          : eventView.entities[event.target];
      const targetIsUnit = target !== undefined && "slot" in target && target.slot !== null;
      const [from, to] =
        targetIsUnit && "owner" in target
          ? [
              absoluteSlotToWorld(this.viewer, source.owner, source.slot),
              absoluteSlotToWorld(this.viewer, target.owner, target.slot ?? 0),
            ]
          : beamPath(this.viewer, source.owner, source.slot, source.tags.direction, false);
      const beam = this.add
        .graphics()
        .lineStyle(10, 0x88e8ff, 0.9)
        .lineBetween(from.x, from.y, to.x, to.y);
      this.beams.push(beam);
    }
  }

  private onServerMessage(message: ServerMsg): void {
    if (message.t === "seat") {
      this.viewer = message.seat;
      if (this.transport !== undefined)
        this.intent = new IntentController(this.transport, this.viewer);
      this.drawBoard();
      if (this.view !== null) this.renderView(this.view);
    }
    if (message.t === "snapshot") {
      const recovery =
        this.lastSnapshotSeq < 0 ||
        message.seq > this.lastSnapshotSeq + 1 ||
        message.view.seq > this.lastSnapshotSeq + 1;
      this.authoritative = message.view;
      this.lastSnapshotSeq = Math.max(this.lastSnapshotSeq, message.seq);
      if (recovery) this.director.fastForward();
      // The authoritative snapshot is also the input for queued beats. Keeping
      // it in presentation would make a newly summoned unit invisible to the
      // following struck beam. Beat completion still redraws the final frame.
      this.view = message.view;
      this.lastLegal = message.legal;
      this.intent?.sync(message.seq, message.legal);
      if (message.view.phase === "deploy" && this.intent?.mode.kind === "idle") {
        this.intent.beginDeploy();
      }
      if (recovery || !this.director.isPlaying) this.renderView(message.view);
      MATCH_BUS.emit(BUS_EVENTS.snapshot, message);
      if (this.autoplay) this.autoAct(message);
    } else if (message.t === "events") {
      this.pendingEventSeq = Math.max(this.pendingEventSeq, message.seq);
      this.director.enqueue(message.events);
      MATCH_BUS.emit(BUS_EVENTS.events, message);
      const oldCount = Number(document.body.dataset.eventCount ?? 0);
      document.body.dataset.eventCount = String(oldCount + message.events.length);
      if (message.events.some((event) => event.name === "card_played")) {
        document.body.dataset.cardPlayed = "true";
      }
    } else if (message.t === "prompt") {
      this.intent?.prompt(message.request);
      MATCH_BUS.emit(BUS_EVENTS.prompt, message);
    } else if (message.t === "rejected") {
      document.body.dataset.rejections = String(Number(document.body.dataset.rejections ?? 0) + 1);
      document.body.dataset.lastReject = message.code;
      this.intent?.reject();
      MATCH_BUS.emit(BUS_EVENTS.rejected, message);
    } else if (message.t === "over") {
      document.body.dataset.matchOver = `${message.winner ?? "draw"}:${message.reason}`;
      this.director.fastForward();
      this.endLabel
        .setText(
          `对局结束：${message.winner === null ? "平局" : `玩家 ${message.winner + 1} 胜`}\n${message.reason}`,
        )
        .setVisible(true);
    }
  }

  private autoAct(message: Extract<ServerMsg, { t: "snapshot" }>): void {
    const key = `${message.seq}:${message.view.phase}:${message.view.priority}:${this.viewer}`;
    if (key === this.autoActed || this.intent === null) return;
    if (message.view.phase === "deploy") {
      this.autoActed = key;
      if (this.intent.mode.kind !== "deploy") this.intent.beginDeploy();
      // 数量与名单以 legal.deploy 为准（复活名额不在排期表里）；放到最靠左的空格。
      const empty: number[] = [];
      for (const [slot, occupant] of (message.view.slots[this.viewer] ?? []).entries()) {
        if (occupant === null) empty.push(slot);
      }
      const picked = message.legal.deploy.heroes.slice(0, message.legal.deploy.required);
      for (const [index, hero] of picked.entries()) {
        const slot = empty[index];
        if (slot !== undefined) this.intent.placeHero(hero, slot);
      }
      this.intent.commitDeploy();
      return;
    }
    if (message.view.pendingInput?.player === this.viewer) {
      this.autoActed = key;
      this.intent.respond(message.view.pendingInput.options[0] ?? null);
      return;
    }
    if (message.view.phase === "actions" && message.view.priority === this.viewer) {
      this.autoActed = key;
      const legal = message.legal.playCard.find((move) => move.legal && move.card !== null);
      if (legal?.card !== null && legal !== undefined && legal.slot !== null) {
        this.intent.beginCard(legal.card);
        this.intent.playAt(legal.slot);
      } else {
        this.intent.pass();
      }
    }
  }

  private drawBoard(): void {
    for (const object of this.boardObjects) object.destroy();
    this.boardObjects.length = 0;
    this.friendlySlots.clear();
    for (const owner of [0, 1] as const) {
      for (let index = 0; index < 9; index += 1) {
        const { x, y } = absoluteSlotToWorld(this.viewer, owner, index);
        const slot = this.add
          .rectangle(x, y, SLOT_W - 8, SLOT_H - 8, SLOT_FILL, 0.65)
          .setStrokeStyle(2, SLOT_STROKE)
          .setInteractive()
          .on("pointerup", () => {
            if (owner === this.viewer) this.intent?.playAt(index);
          });
        if (owner === this.viewer) this.friendlySlots.set(index, slot);
        this.boardObjects.push(
          slot,
          this.add.text(x - SLOT_W / 2 + 14, y - SLOT_H / 2 + 8, String(index), {
            color: "#8ca4d3",
            fontSize: "18px",
            padding: TEXT_SAFE_PADDING,
            resolution: RENDER_DENSITY,
          }),
        );
      }
    }
    this.boardObjects.push(
      this.add
        .text(DESIGN_WIDTH / 2, (ROW_Y.enemy + ROW_Y.friendly) / 2, "PRISMFRONT · 九曜战线", {
          color: "#b9d3ff",
          fontSize: "30px",
          padding: TEXT_SAFE_PADDING,
          resolution: RENDER_DENSITY,
        })
        .setOrigin(0.5),
    );
  }

  private renderView(view: PlayerView): void {
    for (const unit of this.units.values()) unit.destroy();
    this.units.clear();
    for (const object of this.handObjects) {
      this.tweens.killTweensOf(object);
      object.destroy();
    }
    this.handObjects.length = 0;
    this.resetDropTargets();
    for (const owner of [0, 1] as const) {
      for (let index = 0; index < view.slots[owner].length; index += 1) {
        const id = view.slots[owner][index];
        if (id === null || id === undefined) continue;
        const entity = view.entities[id];
        if (entity === undefined || entity.cardId === null) continue;
        const { x, y } = absoluteSlotToWorld(this.viewer, owner, index);
        const faceKey = `card:${entity.cardId}`;
        if (!this.textures.exists(faceKey)) this.makePlaceholderFace(entity.cardId, entity.tags);
        const art = this.add
          .image(0, 0, faceKey)
          .setDisplaySize(BOARD_CARD_WIDTH, BOARD_CARD_HEIGHT);
        const attackBadge = this.add
          .circle(-BOARD_CARD_WIDTH / 2 + 14, BOARD_CARD_HEIGHT / 2 - 16, 13, 0x101522, 0.9)
          .setStrokeStyle(2, owner === this.viewer ? 0x8ec9ff : 0xf09aaa);
        const healthBadge = this.add
          .circle(BOARD_CARD_WIDTH / 2 - 14, BOARD_CARD_HEIGHT / 2 - 16, 13, 0x101522, 0.9)
          .setStrokeStyle(2, owner === this.viewer ? 0x8ec9ff : 0xf09aaa);
        const attack = this.add
          .text(-BOARD_CARD_WIDTH / 2 + 14, BOARD_CARD_HEIGHT / 2 - 16, `${entity.tags.atk}`, {
            color: "#f2f6ff",
            fontSize: "17px",
            padding: TEXT_SAFE_PADDING,
            resolution: RENDER_DENSITY,
          })
          .setOrigin(0.5);
        const health = this.add
          .text(
            BOARD_CARD_WIDTH / 2 - 14,
            BOARD_CARD_HEIGHT / 2 - 16,
            `${entity.tags.health - entity.damage}`,
            {
              color: "#f2f6ff",
              fontSize: "17px",
              padding: TEXT_SAFE_PADDING,
              resolution: RENDER_DENSITY,
            },
          )
          .setOrigin(0.5);
        const container = this.add.container(x, y, [art, attackBadge, healthBadge, attack, health]);
        this.units.set(id, container);
      }
    }
    const hand = view.zones[`p${this.viewer}:hand`] ?? [];
    for (let index = 0; index < hand.length; index += 1) {
      const id = hand[index];
      const entity = id === undefined ? undefined : view.entities[id];
      if (id === undefined || entity?.cardId === null || entity === undefined) continue;
      const faceKey = `card:${entity.cardId}`;
      if (!this.textures.exists(faceKey)) this.makePlaceholderFace(entity.cardId, entity.tags);
      const card = this.add
        .image(400 + index * HAND_CARD_PITCH, 968, faceKey)
        .setDisplaySize(HAND_CARD_WIDTH, HAND_CARD_HEIGHT)
        .setInteractive({ useHandCursor: true })
        .on("pointerdown", () => this.intent?.beginCard(id));
      const origin = { x: card.x, y: card.y };
      const restingScale = { x: card.scaleX, y: card.scaleY };
      this.input.setDraggable(card);
      card.on("pointerover", () => {
        if (card.getData("dragging") === true) return;
        this.tweens.add({
          targets: card,
          y: origin.y - 18,
          scaleX: restingScale.x * 1.06,
          scaleY: restingScale.y * 1.06,
          duration: 110,
          ease: "Sine.Out",
        });
      });
      card.on("pointerout", () => {
        if (card.getData("dragging") === true) return;
        this.tweens.add({
          targets: card,
          y: origin.y,
          scaleX: restingScale.x,
          scaleY: restingScale.y,
          duration: 110,
          ease: "Sine.Out",
        });
      });
      card.on("dragstart", () => {
        this.intent?.beginCard(id);
        this.tweens.killTweensOf(card);
        card.setData("dragging", true).setDepth(100);
        this.highlightDropTargets(id, null);
        this.tweens.add({
          targets: card,
          scaleX: restingScale.x * 1.1,
          scaleY: restingScale.y * 1.1,
          duration: 90,
          ease: "Sine.Out",
        });
      });
      card.on("drag", (pointer: DragPointer, dragX: number, dragY: number) => {
        card.setPosition(dragX, dragY);
        card.setRotation(Math.max(-0.08, Math.min(0.08, (dragX - origin.x) / 900)));
        const hovered = worldPointToSlot("friendly", pointer.worldX, pointer.worldY);
        this.highlightDropTargets(id, hovered);
      });
      card.on("dragend", (pointer: DragPointer) => {
        card.setData("dragging", false);
        const slot = worldPointToSlot("friendly", pointer.worldX, pointer.worldY);
        const played = slot !== null && (this.intent?.playAt(slot) ?? false);
        // 玩家明确把牌放到了某个格子却没打出去：把引擎的拒绝理由翻译出来，
        // 否则色门/水晶不足只表现为"牌自己弹回去了"。
        if (!played && slot !== null) {
          const move = this.lastLegal?.playCard.find((entry) => entry.card === id);
          if (move !== undefined && move.legal === false) {
            this.showNotice(illegalReasonText(move));
          } else if (move?.legal === true && !move.slots.includes(slot)) {
            this.showNotice("这张牌不能放到该格");
          }
        }
        this.resetDropTargets();
        this.tweens.killTweensOf(card);
        if (played && slot !== null) {
          const target = absoluteSlotToWorld(this.viewer, this.viewer, slot);
          this.tweens.add({
            targets: card,
            x: target.x,
            y: target.y,
            alpha: 0,
            rotation: 0,
            scaleX: restingScale.x * 0.75,
            scaleY: restingScale.y * 0.75,
            duration: 160,
            ease: "Sine.In",
          });
        } else {
          this.tweens.add({
            targets: card,
            x: origin.x,
            y: origin.y,
            rotation: 0,
            scaleX: restingScale.x,
            scaleY: restingScale.y,
            duration: 180,
            ease: "Back.Out",
            onComplete: () => card.setDepth(0),
          });
        }
      });
      const legal = this.lastLegal?.playCard.find((move) => move.card === id);
      if (legal?.legal === false) {
        const reason = illegalReasonText(legal);
        card.setAlpha(0.45).setData("tooltip", reason);
        card.on("pointerover", () => this.showNotice(reason));
      }
      this.handObjects.push(card);
    }
    document.body.dataset.handCardCount = String(hand.length);
    document.body.dataset.lastSeq = String(view.seq);
    document.body.dataset.phase = view.phase;
    document.body.dataset.unitCount = String(this.units.size);
  }

  private makePlaceholderFace(
    cardId: string,
    tags?: { readonly atk: number; readonly health: number; readonly cost: number },
  ): void {
    const card = fallbackCard(cardId, tags);
    const spec = cardFaceSpec(card);
    if (!this.textures.exists(spec.template.key)) {
      // Boot normally loads all three. This keeps isolated MatchScene tests robust.
      const color = CARD_TEMPLATE_ASSETS[spec.template.color];
      throw new Error(`missing card template texture ${color.key}`);
    }
    createCardFaceTexture(this, spec);
  }

  private highlightDropTargets(card: number, hovered: number | null): void {
    const legal = this.lastLegal?.playCard.find((move) => move.card === card);
    const legalSlots = new Set(legal?.legal === true ? legal.slots : []);
    for (const [index, slot] of this.friendlySlots) {
      if (!legalSlots.has(index)) {
        slot.setFillStyle(SLOT_FILL, 0.65).setStrokeStyle(2, SLOT_STROKE);
        continue;
      }
      slot
        .setFillStyle(DROP_SLOT_FILL, hovered === index ? 0.95 : 0.78)
        .setStrokeStyle(hovered === index ? 5 : 3, DROP_SLOT_STROKE);
    }
  }

  private highlightDeployTargets(hovered: number | null): void {
    const occupied = new Set(
      (this.view?.slots[this.viewer] ?? []).flatMap((id, index) =>
        id === null || id === undefined ? [] : [index],
      ),
    );
    for (const [index, slot] of this.friendlySlots) {
      if (occupied.has(index)) {
        slot.setFillStyle(SLOT_FILL, 0.65).setStrokeStyle(2, SLOT_STROKE);
        continue;
      }
      slot
        .setFillStyle(DROP_SLOT_FILL, hovered === index ? 0.95 : 0.78)
        .setStrokeStyle(hovered === index ? 5 : 3, DROP_SLOT_STROKE);
    }
  }

  private resetDropTargets(): void {
    for (const slot of this.friendlySlots.values()) {
      slot.setFillStyle(SLOT_FILL, 0.65).setStrokeStyle(2, SLOT_STROKE);
    }
  }

  private showNotice(text: string): void {
    if (text === "") return;
    this.noticeTimer?.remove(false);
    this.notice.setText(text).setVisible(true);
    // 浏览器冒烟测试与本仓其它可观测状态一样走 body dataset。
    document.body.dataset.lastNotice = text;
    this.noticeTimer = this.time.delayedCall(2_400, () => this.notice.setVisible(false));
  }
}
