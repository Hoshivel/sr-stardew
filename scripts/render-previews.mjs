import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import {
  createCanvas,
  encodePng,
  generateArcadeSheetCanvas,
  generateCabinetCanvas,
  generateIconCanvas,
} from "./gen-assets.mjs";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const ROOT = path.resolve(__dirname, "..");

// Compact 5x7 crisp bitmap font (printable ASCII subset) for deterministic zero-dependency preview rendering.
const FONT_5X7 = {
  " ": ["00000", "00000", "00000", "00000", "00000", "00000", "00000"],
  A: ["01110", "10001", "10001", "11111", "10001", "10001", "10001"],
  B: ["11110", "10001", "10001", "11110", "10001", "10001", "11110"],
  C: ["01111", "10000", "10000", "10000", "10000", "10000", "01111"],
  D: ["11110", "10001", "10001", "10001", "10001", "10001", "11110"],
  E: ["11111", "10000", "10000", "11110", "10000", "10000", "11111"],
  F: ["11111", "10000", "10000", "11110", "10000", "10000", "10000"],
  G: ["01111", "10000", "10000", "10111", "10001", "10001", "01110"],
  H: ["10001", "10001", "10001", "11111", "10001", "10001", "10001"],
  I: ["01110", "00100", "00100", "00100", "00100", "00100", "01110"],
  J: ["00111", "00010", "00010", "00010", "10010", "10010", "01100"],
  K: ["10001", "10010", "10100", "11000", "10100", "10010", "10001"],
  L: ["10000", "10000", "10000", "10000", "10000", "10000", "11111"],
  M: ["10001", "11011", "10101", "10101", "10001", "10001", "10001"],
  N: ["10001", "11001", "10101", "10011", "10001", "10001", "10001"],
  O: ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
  P: ["11110", "10001", "10001", "11110", "10000", "10000", "10000"],
  Q: ["01110", "10001", "10001", "10001", "10101", "10010", "01101"],
  R: ["11110", "10001", "10001", "11110", "10100", "10010", "10001"],
  S: ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
  T: ["11111", "00100", "00100", "00100", "00100", "00100", "00100"],
  U: ["10001", "10001", "10001", "10001", "10001", "10001", "01110"],
  V: ["10001", "10001", "10001", "10001", "10001", "01010", "00100"],
  W: ["10001", "10001", "10001", "10101", "10101", "11011", "10001"],
  X: ["10001", "10001", "01010", "00100", "01010", "10001", "10001"],
  Y: ["10001", "10001", "01010", "00100", "00100", "00100", "00100"],
  Z: ["11111", "00001", "00010", "00100", "01000", "10000", "11111"],
  "0": ["01110", "10011", "10101", "10101", "11001", "10001", "01110"],
  "1": ["00100", "01100", "00100", "00100", "00100", "00100", "01110"],
  "2": ["01110", "10001", "00001", "00110", "01000", "10000", "11111"],
  "3": ["11110", "00001", "00001", "01110", "00001", "00001", "11110"],
  "4": ["00010", "00110", "01010", "10010", "11111", "00010", "00010"],
  "5": ["11111", "10000", "11110", "00001", "00001", "10001", "01110"],
  "6": ["01110", "10000", "11110", "10001", "10001", "10001", "01110"],
  "7": ["11111", "00001", "00010", "00100", "01000", "01000", "01000"],
  "8": ["01110", "10001", "10001", "01110", "10001", "10001", "01110"],
  "9": ["01110", "10001", "10001", "01111", "00001", "00010", "01100"],
  ".": ["00000", "00000", "00000", "00000", "00000", "01100", "01100"],
  ":": ["00000", "01100", "01100", "00000", "01100", "01100", "00000"],
  "/": ["00001", "00010", "00010", "00100", "01000", "01000", "10000"],
  "-": ["00000", "00000", "00000", "11111", "00000", "00000", "00000"],
  "+": ["00000", "00100", "00100", "11111", "00100", "00100", "00000"],
  "%": ["11001", "11010", "00010", "00100", "01000", "01011", "10011"],
  "!": ["00100", "00100", "00100", "00100", "00100", "00000", "00100"],
  "#": ["01010", "11111", "01010", "01010", "01010", "11111", "01010"],
  "*": ["00000", "10101", "01110", "11111", "01110", "10101", "00000"],
  "(": ["00010", "00100", "01000", "01000", "01000", "00100", "00010"],
  ")": ["01000", "00100", "00010", "00010", "00010", "00100", "01000"],
  "[": ["01110", "01000", "01000", "01000", "01000", "01000", "01110"],
  "]": ["01110", "00010", "00010", "00010", "00010", "00010", "01110"],
  "&": ["01100", "10010", "10100", "01000", "10101", "10010", "01101"],
  "|": ["00100", "00100", "00100", "00100", "00100", "00100", "00100"],
  ",": ["00000", "00000", "00000", "00000", "00100", "00100", "01000"],
  "'": ["00100", "00100", "00000", "00000", "00000", "00000", "00000"],
  ">": ["10000", "01000", "00100", "00010", "00100", "01000", "10000"],
  "<": ["00001", "00010", "00100", "01000", "00100", "00010", "00001"],
};

function drawText(c, text, x, y, hex, scale = 2, shadow = true) {
  const upper = String(text).toUpperCase();
  let cx = Math.round(x);
  for (let i = 0; i < upper.length; i++) {
    const glyph = FONT_5X7[upper[i]] ?? FONT_5X7[" "];
    for (let r = 0; r < 7; r++) {
      for (let col = 0; col < 5; col++) {
        if (glyph[r][col] === "1") {
          if (shadow) {
            c.rect(cx + col * scale + scale, y + r * scale + scale, scale, scale, 0x090b14, 180);
          }
          c.rect(cx + col * scale, y + r * scale, scale, scale, hex);
        }
      }
    }
    cx += 6 * scale;
  }
}

function textWidth(text, scale = 2) {
  return Math.max(0, String(text).length * 6 * scale - scale);
}

function drawCenteredText(c, text, rx, ry, rw, rh, hex, scale = 2) {
  const w = textWidth(text, scale);
  const h = 7 * scale;
  drawText(c, text, rx + Math.floor((rw - w) / 2), ry + Math.floor((rh - h) / 2), hex, scale);
}

function blitCell(dst, sheet, col, row, dx, dy, scale = 1) {
  dst.blit(sheet, col * 32, row * 32, 32, 32, dx, dy, scale);
}

function drawSaloonBackdrop(c) {
  // Warm Stardrop Saloon walnut woodplank background + golden vignette.
  c.rect(0, 0, 1280, 720, 0x1b1214);
  for (let y = 0; y < 720; y += 24) {
    c.rect(0, y, 1280, 22, y % 48 === 0 ? 0x261816 : 0x211514);
    c.rect(0, y + 22, 1280, 2, 0x130c0c);
  }
  c.rect(0, 0, 1280, 720, 0x080c18, 120);
}

function drawCrtCabinetFrame(c, sheet, activeTab, seasonCol, luckCol, tokensText) {
  drawSaloonBackdrop(c);
  const mx = 40;
  const my = 22;
  const mw = 1200;
  const mh = 676;

  // Outer walnut & gilded brass arcade bezel.
  c.rect(mx, my, mw, mh, 0x3b2116);
  c.border(mx, my, mw, mh, 0xd6a244, 5);
  c.rect(mx + 12, my + 12, mw - 24, mh - 24, 0x18111a);

  // CRT inner screen.
  const cx = mx + 22;
  const cy = my + 104;
  const cw = mw - 44;
  const ch = mh - 126;
  c.rect(cx, cy, cw, ch, 0x0b1324);
  c.border(cx, cy, cw, ch, 0x5be2ff, 2);

  // Real CRT brass corner brackets from spritesheet!
  blitCell(c, sheet, 8, 4, mx + 2, my + 2, 1);
  blitCell(c, sheet, 9, 4, mx + mw - 34, my + 2, 1);
  blitCell(c, sheet, 10, 4, mx + 2, my + mh - 34, 1);
  blitCell(c, sheet, 11, 4, mx + mw - 34, my + mh - 34, 1);

  // Subtle CRT scanlines.
  for (let sy = cy + 4; sy < cy + ch - 4; sy += 6) {
    c.rect(cx + 2, sy, cw - 4, 1, 0x000000, 44);
  }

  // Header marquee bar.
  blitCell(c, sheet, 14, 4, mx + 44, my + 16, 1);
  drawText(c, "SHATTERED ASTROLABE // SALOON ARCADE V1.0", mx + 86, my + 24, 0xffe478, 2);

  blitCell(c, sheet, seasonCol, 3, mx + mw - 252, my + 16, 1);
  blitCell(c, sheet, luckCol, 5, mx + mw - 212, my + 16, 1);
  blitCell(c, sheet, 13, 2, mx + mw - 170, my + 16, 1);
  drawText(c, tokensText, mx + mw - 132, my + 24, 0xffe478, 2);
  c.rect(mx + mw - 54, my + 16, 32, 32, 0x762a34);
  c.border(mx + mw - 54, my + 16, 32, 32, 0x5be2ff, 2);
  drawCenteredText(c, "X", mx + mw - 54, my + 16, 32, 32, 0xffffff, 2);

  // 4 Navigation Tabs.
  const tabs = ["EXPEDITION 1.0", "8 ALCHEMY TRIALS", "ENDLESS & TROPHY", "CODEX & LINKS"];
  const tabW = 280;
  for (let i = 0; i < 4; i++) {
    const tx = mx + 26 + i * (tabW + 10);
    const ty = my + 58;
    const active = i === activeTab;
    c.rect(tx, ty, tabW, 40, active ? 0x223e62 : 0x141f36);
    c.border(tx, ty, tabW, 40, active ? 0x5be2ff : 0x445672, 2);
    drawCenteredText(c, tabs[i], tx, ty, tabW, 40, active ? 0xffe478 : 0x98aecc, 2);
  }

  return { cx, cy, cw, ch };
}

function drawMiniBar(c, x, y, w, h, cur, max, fillHex, shield = false) {
  c.rect(x, y, w, h, 0x0a0d16);
  const fw = Math.max(0, Math.min(w - 2, Math.round(((w - 2) * cur) / Math.max(1, max))));
  if (fw > 0) c.rect(x + 1, y + 1, fw, h - 2, fillHex);
  if (shield) c.border(x, y, w, h, 0x5be2ff, 1);
}

/**
 * Preview 01: Museum showcase of 512x256 spritesheet (2x crisp) + 8x Saloon Cabinet + 128x128 Icon.
 */
function renderPreview01(cabinet, icon, sheet) {
  const c = createCanvas(1280, 720);
  drawSaloonBackdrop(c);
  c.rect(14, 14, 1252, 692, 0x0d1526);
  c.border(14, 14, 1252, 692, 0xd6a244, 3);

  drawText(c, "SR-STARDEW V1.0.0 // BESPOKE CRT PIXEL ART & SALOON CABINET", 30, 28, 0xffe478, 2);
  drawText(c, "16X32 CABINET (FRONT+BUILDINGS)  |  128X128 ICON  |  512X256 SHEET (2X CRISP)", 30, 52, 0x5be2ff, 2);

  // Left Showcase Column: Cabinet 8x + Icon 128x128
  c.rect(26, 80, 200, 610, 0x142038);
  c.border(26, 80, 200, 610, 0x5be2ff, 2);
  drawCenteredText(c, "SALOON CABINET", 26, 90, 200, 20, 0xffe478, 2);
  c.blit(cabinet, 0, 0, 16, 32, 62, 124, 8); // 128x256 exact integer 8x!
  c.border(60, 122, 132, 130, 0x5be2ff, 1, 130);
  c.border(60, 252, 132, 130, 0xffe478, 1, 130);
  drawCenteredText(c, "TILE Y-1 / Y", 26, 392, 200, 18, 0x98aecc, 2);

  drawCenteredText(c, "128X128 ICON", 26, 434, 200, 20, 0xffe478, 2);
  c.blit(icon, 0, 0, 128, 128, 62, 468, 1);
  drawCenteredText(c, "ZERO-DEP PNG", 26, 612, 200, 18, 0x58d878, 2);
  drawCenteredText(c, "100% DETERMINISTIC", 26, 636, 200, 18, 0x98aecc, 1);

  // Right Showcase Panel: 512x256 spritesheet blitted at 2x (1024x512)!
  c.rect(238, 80, 1016, 610, 0x101a2e);
  c.border(238, 80, 1016, 610, 0xd6a244, 2);
  c.blit(sheet, 0, 0, 512, 256, 240, 86, 2);

  const legendY = 608;
  drawText(c, "R0: 12 ELEMENTAL/HIGH-GROUND TILES + OVERLAYS   R1: 5 SR HEROES + 6 STARDEW ENEMIES + NODES", 248, legendY, 0xffe478, 1);
  drawText(c, "R2: 12 RELICS + CHAMPION TROPHY + STAR TOKEN    R3: 5 RUNES + 4 SEASONS + HUD ICONS", 248, legendY + 18, 0x5be2ff, 1);
  drawText(c, "R4: 8 STATUS BADGES + CRT RIVET CORNERS         R5: 8 CARD ARTS + DIRECTIONS + DAILY LUCK", 248, legendY + 36, 0x98aecc, 1);
  drawText(c, "R6-7: 64X64 SHATTERED REALMS TREE / STAR COLOSSUS / ALCHEMY WHEEL + HERO PORTRAITS & DECALS", 248, legendY + 54, 0x58d878, 1);

  return encodePng(c.width, c.height, c.data);
}

/**
 * Preview 02: Mode 1 — 5-Hero Tactical Expedition 1.0 in live CRT Combat vs Star Colossus Boss!
 */
function renderPreview02(sheet) {
  const c = createCanvas(1280, 720);
  const { cx, cy, cw } = drawCrtCabinetFrame(c, sheet, 0, 7, 15, "340"); // Fall + VeryLucky!

  // Top combat telemetry strip
  blitCell(c, sheet, 13, 3, cx + 18, cy + 10, 1);
  drawText(c, "TURN 3 | ENERGY 3/4 | HIGH-GROUND +35% (FALL) | BOSS: STAR COLOSSUS", cx + 56, cy + 18, 0xffe478, 2);

  // 6x6 Sprite Board (64x64 integer cells = 384x384!)
  const bx = cx + 18;
  const by = cy + 48;
  const layout = [
    [0, 10, 1, 1, 0, 9],
    [0, 10, 1, 7, 2, 0],
    [0, 0, 0, 0, 0, 0],
    [0, 5, 6, 0, 11, 0],
    [0, 10, 3, 3, 0, 0],
    [0, 0, 0, 4, 0, 9],
  ];
  for (let gy = 0; gy < 6; gy++) {
    for (let gx = 0; gx < 6; gx++) {
      blitCell(c, sheet, layout[gy][gx], 0, bx + gx * 64, by + gy * 64, 2);
    }
  }
  // Move range highlights around selected hero.
  blitCell(c, sheet, 13, 0, bx + 2 * 64, by + 1 * 64, 2);
  blitCell(c, sheet, 13, 0, bx + 1 * 64, by + 2 * 64, 2);

  // Heroes: Hakuto on HighGround (1,1), Chiyan at (1,3), Cinder at (1,4)
  const heroes = [
    { col: 0, x: 1, y: 1, hp: 22, max: 22, shield: true },
    { col: 1, x: 1, y: 3, hp: 19, max: 24, shield: false },
    { col: 4, x: 1, y: 4, hp: 26, max: 26, shield: true },
  ];
  for (const h of heroes) {
    blitCell(c, sheet, h.col, 1, bx + h.x * 64, by + h.y * 64, 2);
    drawMiniBar(c, bx + h.x * 64 + 6, by + h.y * 64 + 54, 52, 7, h.hp, h.max, 0x5ce08c, h.shield);
  }
  blitCell(c, sheet, 15, 0, bx + 1 * 64 + 36, by + 1 * 64 + 2, 1); // High-Ground badge!
  blitCell(c, sheet, 6, 4, bx + 1 * 64 + 36, by + 4 * 64 + 2, 1);  // Phoenix Rebirth badge!

  // Enemies: Frost Slime (Frozen!) at (4,1), Star Colossus Boss Phase 2 at (4,2), Shadow Brute at (4,4)
  blitCell(c, sheet, 7, 1, bx + 4 * 64, by + 1 * 64, 2);
  blitCell(c, sheet, 2, 4, bx + 4 * 64 + 34, by + 1 * 64 + 2, 1); // Frozen badge!
  drawMiniBar(c, bx + 4 * 64 + 6, by + 1 * 64 + 54, 52, 7, 9, 14, 0xee5666, false);

  blitCell(c, sheet, 12, 1, bx + 4 * 64, by + 2 * 64, 2); // Boss aura!
  blitCell(c, sheet, 11, 1, bx + 4 * 64, by + 2 * 64, 2); // Star Colossus Boss!
  blitCell(c, sheet, 0, 4, bx + 4 * 64 + 34, by + 2 * 64 + 2, 1); // Burn badge!
  drawMiniBar(c, bx + 4 * 64 + 6, by + 2 * 64 + 54, 52, 7, 21, 46, 0xc75ce8, true);

  blitCell(c, sheet, 6, 1, bx + 4 * 64, by + 4 * 64, 2);
  blitCell(c, sheet, 5, 4, bx + 4 * 64 + 34, by + 4 * 64 + 2, 1); // Vulnerable badge!
  drawMiniBar(c, bx + 4 * 64 + 6, by + 4 * 64 + 54, 52, 7, 12, 18, 0xee5666, false);

  // Target reticle on Star Colossus Boss & Gold cursor on Hakuto!
  blitCell(c, sheet, 12, 0, bx + 1 * 64, by + 1 * 64, 2);
  blitCell(c, sheet, 14, 0, bx + 4 * 64, by + 2 * 64, 2);

  // Right Panel: Squad Roster (left sub-col) + 10-Node World Tree Constellation Mini-Map (right sub-col)
  const sx = bx + 402;
  const sw = cw - (sx - cx) - 18;
  const squadW = 350;
  const mapX = sx + squadW + 14;
  const mapW = sw - squadW - 14;

  const squadInfo = [
    { col: 0, name: "HAKUTO (BAITANG)", hp: "22/22", ult: 100, status: "HIGH-GROUND +35%" },
    { col: 1, name: "CHIYAN", hp: "19/24", ult: 80, status: "SOLAR FLARE 80%" },
    { col: 4, name: "CINDER", hp: "26/26", ult: 60, status: "PHOENIX REBIRTH" },
  ];
  for (let i = 0; i < 3; i++) {
    const ry = by + i * 74;
    c.rect(sx, ry, squadW, 66, i === 0 ? 0x223e62 : 0x141f36);
    c.border(sx, ry, squadW, 66, i === 0 ? 0xffe478 : 0x446285, 2);
    blitCell(c, sheet, 8 + squadInfo[i].col, 6, sx + 8, ry + 16, 1);
    drawText(c, `${squadInfo[i].name}  HP ${squadInfo[i].hp}`, sx + 48, ry + 10, 0xebf5ff, 1);
    drawText(c, squadInfo[i].status, sx + 48, ry + 26, i === 0 ? 0xffe478 : 0x5be2ff, 1);
    drawMiniBar(c, sx + 48, ry + 44, squadW - 60, 12, squadInfo[i].ult, 100, squadInfo[i].ult === 100 ? 0xffe478 : 0x5be2ff);
  }

  // Action buttons + active relics strip
  c.rect(sx, by + 230, 170, 42, 0xa27020);
  c.border(sx, by + 230, 170, 42, 0xffe478, 2);
  drawCenteredText(c, "ULTIMATE (U)", sx, by + 230, 170, 42, 0xfff8d6, 2);
  c.rect(sx + 180, by + 230, 170, 42, 0x80343e);
  c.border(sx + 180, by + 230, 170, 42, 0x5be2ff, 2);
  drawCenteredText(c, "END TURN (T)", sx + 180, by + 230, 170, 42, 0xebf5ff, 2);

  // Equipped Relics row
  c.rect(sx, by + 284, squadW, 98, 0x111c33);
  c.border(sx, by + 284, squadW, 98, 0xd6a244, 2);
  drawText(c, "ACTIVE RELICS (6/12)", sx + 12, by + 294, 0xffe478, 1);
  for (let r = 0; r < 6; r++) {
    blitCell(c, sheet, [0, 1, 4, 8, 10, 11][r], 2, sx + 14 + r * 54, by + 318, 1);
  }
  drawText(c, "HIGH-GROUND (+35%) SHATTER BURST READY!", sx + 12, by + 362, 0x5ce08c, 1);

  // 10-Node World Tree Constellation Mini-Map
  c.rect(mapX, by, mapW, 382, 0x10192e);
  c.border(mapX, by, mapW, 382, 0xd6a244, 2);
  drawCenteredText(c, "SHATTERED REALMS TREE", mapX, by + 8, mapW, 20, 0xffe478, 1);
  drawCenteredText(c, "10-NODE CONSTELLATION", mapX, by + 24, mapW, 18, 0x5be2ff, 1);
  const nodePts = [
    [50, 90], [26, 74], [74, 74], [18, 56], [50, 56], [82, 56], [32, 38], [68, 38], [50, 24], [50, 10],
  ];
  const edges = [[0, 1], [0, 2], [1, 3], [1, 4], [2, 4], [2, 5], [3, 6], [4, 6], [4, 7], [5, 7], [6, 8], [7, 8], [8, 9]];
  const pxOf = (n) => [mapX + Math.round((mapW - 40) * (nodePts[n][0] / 100)) + 20, by + 48 + Math.round(310 * (nodePts[n][1] / 100))];
  for (const [a, b] of edges) {
    const [ax, ay] = pxOf(a);
    const [bx2, by2] = pxOf(b);
    const lit = (a === 0 && b === 1) || (a === 1 && b === 4) || (a === 4 && b === 7) || (a === 7 && b === 8) || (a === 8 && b === 9);
    c.line(ax, ay, bx2, by2, lit ? 0xffe478 : 0x3b5275);
  }
  const nodeCols = [13, 13, 13, 15, 14, 15, 13, 14, 15, 14];
  const clearedSet = new Set([0, 1, 4, 7, 8]);
  for (let i = 0; i < 10; i++) {
    const [nx, ny] = pxOf(i);
    const isBoss = i === 9;
    c.circle(nx, ny, isBoss ? 18 : 14, isBoss ? 0xffe478 : clearedSet.has(i) ? 0x58d878 : 0x263859);
    c.circle(nx, ny, isBoss ? 15 : 11, 0x132038);
    if (i === 5) blitCell(c, sheet, 15, 2, nx - 16, ny - 16, 1);
    else blitCell(c, sheet, nodeCols[i], 1, nx - 16, ny - 16, 1);
  }

  // Bottom Hand: 5 Upgradeable Pixel-Art Cards!
  const hand = [
    { art: 1, name: "SHATTER SPIKE+", stat: "[1] E:1 P:6+9", sub: "SHATTER FROZEN", hi: true },
    { art: 0, name: "BLAZE SLASH+", stat: "[2] E:1 P:8", sub: "BURN +3", hi: false },
    { art: 7, name: "PHOENIX DIVE", stat: "[3] E:2 P:5", sub: "LEAP + AOE", hi: false },
    { art: 5, name: "RIFT PUSH+", stat: "[4] E:1 P:5", sub: "KNOCKBACK 3", hi: false },
    { art: 6, name: "SNOW VEIL", stat: "[5] E:1 SHD:5", sub: "CLEANSE ALLY", hi: false },
  ];
  const hy = by + 398;
  for (let i = 0; i < 5; i++) {
    const cardX = bx + i * 224;
    c.rect(cardX, hy, 214, 92, hand[i].hi ? 0x223e62 : 0x141f36);
    c.border(cardX, hy, 214, 92, hand[i].hi ? 0xffe478 : 0x5be2ff, hand[i].hi ? 3 : 2);
    blitCell(c, sheet, hand[i].art, 5, cardX + 10, hy + 14, 2);
    drawText(c, hand[i].name, cardX + 80, hy + 14, hand[i].hi ? 0xffe478 : 0xebf5ff, 1);
    drawText(c, hand[i].stat, cardX + 80, hy + 38, 0x5be2ff, 1);
    drawText(c, hand[i].sub, cardX + 80, hy + 60, 0x98aecc, 1);
  }

  return encodePng(c.width, c.height, c.data);
}

/**
 * Preview 03: Mode 2 — 8 Deterministic Par-Scored Alchemy Trials (24/24 Stars + Undo/Reset).
 */
function renderPreview03(sheet) {
  const c = createCanvas(1280, 720);
  const { cx, cy, cw } = drawCrtCabinetFrame(c, sheet, 1, 5, 14, "240"); // Spring + Lucky

  drawText(c, "TRIAL 7: CHAIN CONFLAGRATION  |  MOVES 1/3 (PAR 2)  |  DFS VERIFIED: ZERO SUB-PAR CHEESE", cx + 18, cy + 16, 0xffe478, 2);

  // 6x6 Sprite Board (64x64 integer cells) showing Trial 7 mid-combo after Vine(2,2)!
  const bx = cx + 18;
  const by = cy + 48;
  const tiles = [
    [0, 0, 0, 0, 0, 0],
    [0, 1, 5, 1, 1, 0],
    [0, 5, 5, 5, 0, 0],
    [0, 0, 5, 0, 0, 0],
    [0, 0, 0, 0, 0, 0],
    [0, 0, 0, 0, 0, 0],
  ];
  for (let gy = 0; gy < 6; gy++) {
    for (let gx = 0; gx < 6; gx++) {
      blitCell(c, sheet, tiles[gy][gx], 0, bx + gx * 64, by + gy * 64, 2);
    }
  }
  // Enemies on Trial 7: Briar Crow (4,1), Magma Sprite (2,3) VineBound, Frost Slime (3,3)
  blitCell(c, sheet, 8, 1, bx + 4 * 64, by + 1 * 64, 2);
  drawMiniBar(c, bx + 4 * 64 + 6, by + 1 * 64 + 54, 52, 7, 3, 3, 0xee5666);

  blitCell(c, sheet, 9, 1, bx + 2 * 64, by + 3 * 64, 2);
  blitCell(c, sheet, 4, 4, bx + 2 * 64 + 34, by + 3 * 64 + 2, 1); // VineBound Root badge!
  drawMiniBar(c, bx + 2 * 64 + 6, by + 3 * 64 + 54, 52, 7, 4, 5, 0xee5666);

  blitCell(c, sheet, 7, 1, bx + 3 * 64, by + 3 * 64, 2);
  drawMiniBar(c, bx + 3 * 64 + 6, by + 3 * 64 + 54, 52, 7, 4, 4, 0xee5666);

  // Target reticle on (2,2) ready to detonate Flame!
  blitCell(c, sheet, 14, 0, bx + 2 * 64, by + 2 * 64, 2);

  // Bottom Rune Palette + Direction / Undo / Reset buttons
  const py = by + 398;
  for (let i = 0; i < 5; i++) {
    const rx = bx + i * 78;
    const active = i === 0; // Flame selected!
    const avail = i === 0 || i === 3;
    c.rect(rx, py, 70, 88, active ? 0x223e62 : 0x141f36);
    c.border(rx, py, 70, 88, active ? 0xffe478 : avail ? 0x5be2ff : 0x334054, active ? 3 : 2);
    blitCell(c, sheet, i, 3, rx + 3, py + 4, 2);
    drawCenteredText(c, `${i + 1}:${["FLM", "FRS", "WAL", "VIN", "RFT"][i]}`, rx, py + 68, 70, 18, active ? 0xffe478 : avail ? 0xebf5ff : 0x5c6d85, 1);
  }

  // Right Panel: 24/24 Stars Mastery + All 8 Trial Cards + Undo/Reset Controls
  const sx = bx + 406;
  const sw = cw - (sx - cx) - 18;
  c.rect(sx, by, sw, 56, 0x1a2c4a);
  c.border(sx, by, sw, 56, 0xffe478, 2);
  blitCell(c, sheet, 11, 3, sx + 12, by + 12, 1);
  drawText(c, "ELEMENTAL ALCHEMY TRIALS // 24 / 24 STARS MASTERED", sx + 54, by + 20, 0xffe478, 2);

  const trialNames = [
    "T1 WILDFIRE FUSE", "T2 BRIAR DETONATION", "T3 GLACIAL SHATTER", "T4 SCALDING STEAM",
    "T5 ABYSSAL RIFT", "T6 BASTION SLAM", "T7 CHAIN CONFLAGRATION", "T8 STARLIGHT FINALE",
  ];
  const pars = [1, 2, 2, 1, 1, 2, 2, 3];
  const colW = Math.floor((sw - 14) / 2);
  for (let i = 0; i < 8; i++) {
    const col = i % 2;
    const row = Math.floor(i / 2);
    const tx = sx + col * (colW + 14);
    const ty = by + 70 + row * 72;
    const sel = i === 6;
    c.rect(tx, ty, colW, 62, sel ? 0x223e62 : 0x141f36);
    c.border(tx, ty, colW, 62, sel ? 0xffe478 : 0x446285, sel ? 3 : 2);
    drawText(c, trialNames[i], tx + 10, ty + 10, sel ? 0xffe478 : 0xebf5ff, 1);
    drawText(c, `PAR ${pars[i]} MOVES`, tx + 10, ty + 32, 0x5be2ff, 1);
    for (let s = 0; s < 3; s++) {
      blitCell(c, sheet, 11, 3, tx + colW - 106 + s * 32, ty + 15, 1);
    }
  }

  // Undo / Reset / Compass Control Bar
  const cy2 = by + 370;
  c.rect(sx, cy2, 220, 52, 0x223e62);
  c.border(sx, cy2, 220, 52, 0xffe478, 2);
  blitCell(c, sheet, 14, 3, sx + 10, cy2 + 10, 1);
  drawText(c, "UNDO MOVE (Z)", sx + 52, cy2 + 20, 0xffe478, 2);

  c.rect(sx + 234, cy2, 220, 52, 0x54362c);
  c.border(sx + 234, cy2, 220, 52, 0xd6a244, 2);
  blitCell(c, sheet, 15, 3, sx + 244, cy2 + 10, 1);
  drawText(c, "RESET (R)", sx + 286, cy2 + 20, 0xebf5ff, 2);

  c.rect(sx + 468, cy2, sw - 468, 52, 0x162945);
  c.border(sx + 468, cy2, sw - 468, 52, 0x5be2ff, 2);
  blitCell(c, sheet, 9, 5, sx + 478, cy2 + 10, 1);
  drawText(c, "RIFT: E (Q/E)", sx + 516, cy2 + 20, 0x5be2ff, 2);

  c.rect(sx, cy2 + 64, sw, 52, 0x101c33);
  c.border(sx, cy2 + 64, sw, 52, 0x58d878, 2);
  drawText(c, "COMBO: VINE DETONATION + WILDFIRE CHAIN -> 3/3 STARS!", sx + 14, cy2 + 82, 0x58d878, 2);

  return encodePng(c.width, c.height, c.data);
}

/**
 * Preview 04: Mode 3 — Endless Saloon Leaderboard, Gus's Champion Trophy, 12-Relic Draft & Codex/Links.
 */
function renderPreview04(sheet) {
  const c = createCanvas(1280, 720);
  const { cx, cy, cw } = drawCrtCabinetFrame(c, sheet, 2, 8, 15, "580"); // Winter + VeryLucky

  const halfW = Math.floor((cw - 48) / 2);
  const lx = cx + 18;
  const rx = lx + halfW + 14;
  const topY = cy + 16;

  // LEFT HALF: Gus's Saloon Champion Trophy + Top-5 Endless Leaderboard + 3-Pick-1 Relic Draft!
  c.rect(lx, topY, halfW, 134, 0x1b2b4a);
  c.border(lx, topY, halfW, 134, 0xffe478, 3);
  blitCell(c, sheet, 12, 2, lx + 14, topY + 26, 2); // 64x64 Champion Trophy!
  drawText(c, "GUS'S SALOON CHAMPION TROPHY", lx + 92, topY + 18, 0xffe478, 2);
  drawText(c, "STATUS: UNLOCKED (FARM-BALANCE SAFE)", lx + 92, topY + 46, 0x58d878, 1);
  drawText(c, "TRIALS 24/24*  |  BOSS CLEAR 1/1  |  STAR TOKENS 580", lx + 92, topY + 68, 0x5be2ff, 1);
  drawMiniBar(c, lx + 92, topY + 94, halfW - 110, 18, 100, 100, 0xffe478, true);

  // Top-5 Endless High Scores
  c.rect(lx, topY + 148, halfW, 178, 0x141f36);
  c.border(lx, topY + 148, halfW, 178, 0x5be2ff, 2);
  drawText(c, "ENDLESS SALOON TOP-5 LEADERBOARD", lx + 14, topY + 160, 0xffe478, 2);
  const rows = [
    "#1  2480 PTS   WAVE 7   COMBO 12   FALL   +0.092",
    "#2  1920 PTS   WAVE 6   COMBO 09   WINTER +0.068",
    "#3  1640 PTS   WAVE 5   COMBO 08   SUMMER +0.044",
    "#4  1210 PTS   WAVE 4   COMBO 06   SPRING +0.015",
    "#5   890 PTS   WAVE 3   COMBO 05   WINTER -0.020",
  ];
  for (let i = 0; i < 5; i++) {
    drawText(c, rows[i], lx + 16, topY + 194 + i * 24, i === 0 ? 0x58d878 : 0xebf5ff, 1);
  }

  // 12-Relic Draft Overlay Preview
  c.rect(lx, topY + 338, halfW, 178, 0x111a30);
  c.border(lx, topY + 338, halfW, 178, 0xd6a244, 2);
  drawText(c, "WAVE CLEARED! PICK 1 OF 12 RELICS", lx + 14, topY + 348, 0xffe478, 2);
  const relics = [
    { col: 4, name: "STARDROP CHARM", desc: "+4 HP / +15% MULT" },
    { col: 11, name: "PRISMATIC SHARD", desc: "+3 REACT / +25%" },
    { col: 10, name: "PHOENIX FEATHER", desc: "BURN IMMUNE +ULT" },
  ];
  const rw = Math.floor((halfW - 44) / 3);
  for (let i = 0; i < 3; i++) {
    const rcx = lx + 12 + i * (rw + 10);
    c.rect(rcx, topY + 378, rw, 126, 0x1c2f52);
    c.border(rcx, topY + 378, rw, 126, 0xffe478, 2);
    blitCell(c, sheet, relics[i].col, 2, rcx + Math.floor((rw - 64) / 2), topY + 386, 2);
    drawCenteredText(c, relics[i].name, rcx, topY + 456, rw, 18, 0xffe478, 1);
    drawCenteredText(c, relics[i].desc, rcx, topY + 476, rw, 18, 0x98aecc, 1);
  }

  // RIGHT HALF: 4-Season Modifiers + 6-Reaction Alchemy Wheel + Allowlisted Official Links!
  c.rect(rx, topY, halfW, 200, 0x141f36);
  c.border(rx, topY, halfW, 200, 0x5be2ff, 2);
  drawText(c, "STARDEW 4-SEASON SYNC (LIVE GAME1.SEASON)", rx + 14, topY + 12, 0xffe478, 2);
  const seasons = [
    { col: 5, txt: "SPRING: VINE/POISON +1 DMG, +2 START HEAL" },
    { col: 6, txt: "SUMMER: FLAME/BURN +1 DMG, +5% ULT CHARGE" },
    { col: 7, txt: "FALL:   HIGH-GROUND +35%, +15% SCORE YIELD" },
    { col: 8, txt: "WINTER: FROST/SHATTER +1, ICE WATER, CHILL -1" },
  ];
  for (let s = 0; s < 4; s++) {
    const sy = topY + 42 + s * 38;
    blitCell(c, sheet, seasons[s].col, 3, rx + 12, sy, 1);
    drawText(c, seasons[s].txt, rx + 50, sy + 12, s === 3 ? 0xffe478 : 0xebf5ff, 1);
  }

  // Alchemy Wheel & 6 Reactions compact panel
  c.rect(rx, topY + 212, halfW, 114, 0x141f36);
  c.border(rx, topY + 212, halfW, 114, 0xd6a244, 2);
  c.blit(sheet, 192, 192, 64, 64, rx + 14, topY + 236, 1);
  drawText(c, "6 ELEMENTAL REACTIONS CODEX", rx + 90, topY + 224, 0xffe478, 2);
  drawText(c, "WILDFIRE  |  VINE DETONATION  |  FROST SHATTER", rx + 90, topY + 254, 0x5be2ff, 1);
  drawText(c, "STEAM CLOUD  |  RIFT CHASM KILL  |  RIFT WALL SLAM", rx + 90, topY + 276, 0x58d878, 1);
  drawText(c, "3-STACK FREEZE + SHATTER + PHOENIX REBIRTH", rx + 90, topY + 298, 0x98aecc, 1);

  // Official Allowlisted HTTPS Links with two-step lock badge
  c.rect(rx, topY + 338, halfW, 178, 0x101c33);
  c.border(rx, topY + 338, halfW, 178, 0x58d878, 2);
  blitCell(c, sheet, 15, 4, rx + 12, topY + 346, 1);
  drawText(c, "ALLOWLISTED OFFICIAL LINKS (2-STEP CONFIRM)", rx + 52, topY + 354, 0x58d878, 1);
  const links = [
    "DEMO.SR.HOSHIVEL.COM",
    "SR.HOSHIVEL.COM",
    "HOSHIVEL.COM",
    "GITHUB.COM/HOSHIVEL/SR-STARDEW",
  ];
  for (let i = 0; i < 4; i++) {
    const ly = topY + 384 + i * 32;
    c.rect(rx + 14, ly, halfW - 28, 26, 0x1a2a47);
    c.border(rx + 14, ly, halfW - 28, 26, 0x5be2ff, 1);
    drawText(c, `HTTPS://${links[i]}`, rx + 24, ly + 8, 0xebf5ff, 1);
  }

  return encodePng(c.width, c.height, c.data);
}

function parseOutDir(argv) {
  let outDir = path.join(ROOT, "dist", "previews");
  for (let i = 2; i < argv.length; i++) {
    if (argv[i] === "--out" && i + 1 < argv.length) {
      outDir = path.resolve(argv[i + 1]);
      i++;
    } else if (argv[i].startsWith("--out=")) {
      outDir = path.resolve(argv[i].slice("--out=".length));
    }
  }
  return outDir;
}

function main() {
  const outDir = parseOutDir(process.argv);
  fs.mkdirSync(outDir, { recursive: true });

  const cabinet = generateCabinetCanvas();
  const icon = generateIconCanvas();
  const sheet = generateArcadeSheetCanvas();

  const outputs = [
    { name: "01-arcade-sheet-and-cabinet.png", buf: renderPreview01(cabinet, icon, sheet) },
    { name: "02-crt-expedition.png", buf: renderPreview02(sheet) },
    { name: "03-crt-trials.png", buf: renderPreview03(sheet) },
    { name: "04-crt-endless-and-codex.png", buf: renderPreview04(sheet) },
  ];

  for (const item of outputs) {
    const full = path.join(outDir, item.name);
    fs.writeFileSync(full, item.buf);
    console.log(`PREVIEW: ${item.name} (1280x720, ${item.buf.length} bytes)`);
  }
}

main();
