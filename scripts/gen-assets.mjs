import fs from "node:fs";
import path from "node:path";
import zlib from "node:zlib";
import { fileURLToPath } from "node:url";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const ROOT = path.resolve(__dirname, "..");
const ASSETS_DIR = path.join(ROOT, "mod", "SrStardew", "assets");

const CRC_TABLE = new Uint32Array(256);
for (let i = 0; i < 256; i++) {
  let c = i;
  for (let j = 0; j < 8; j++) {
    c = (c & 1) !== 0 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
  }
  CRC_TABLE[i] = c >>> 0;
}

export function crc32(buf) {
  let crc = 0xffffffff;
  for (let i = 0; i < buf.length; i++) {
    crc = CRC_TABLE[(crc ^ buf[i]) & 0xff] ^ (crc >>> 8);
  }
  return (crc ^ 0xffffffff) >>> 0;
}

function pngChunk(type, data) {
  const typeBuf = Buffer.from(type, "ascii");
  const lenBuf = Buffer.alloc(4);
  lenBuf.writeUInt32BE(data.length, 0);
  const crcInput = Buffer.concat([typeBuf, data]);
  const crcBuf = Buffer.alloc(4);
  crcBuf.writeUInt32BE(crc32(crcInput), 0);
  return Buffer.concat([lenBuf, typeBuf, data, crcBuf]);
}

export function encodePng(width, height, rgba) {
  const signature = Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]);
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(width, 0);
  ihdr.writeUInt32BE(height, 4);
  ihdr[8] = 8; // Bit depth
  ihdr[9] = 6; // RGBA
  ihdr[10] = 0;
  ihdr[11] = 0;
  ihdr[12] = 0;

  const stride = width * 4;
  const raw = Buffer.alloc((stride + 1) * height);
  for (let y = 0; y < height; y++) {
    const rowStart = y * (stride + 1);
    raw[rowStart] = 0;
    rgba.copy(raw, rowStart + 1, y * stride, (y + 1) * stride);
  }

  const compressed = zlib.deflateSync(raw, { level: 9, strategy: zlib.constants.Z_DEFAULT_STRATEGY });
  return Buffer.concat([
    signature,
    pngChunk("IHDR", ihdr),
    pngChunk("IDAT", compressed),
    pngChunk("IEND", Buffer.alloc(0)),
  ]);
}

export function createCanvas(width, height) {
  const data = Buffer.alloc(width * height * 4, 0);

  const set = (x, y, hex, alpha = 255) => {
    const ix = Math.floor(x);
    const iy = Math.floor(y);
    if (ix < 0 || ix >= width || iy < 0 || iy >= height) return;
    const off = (iy * width + ix) * 4;
    if (alpha >= 255 || data[off + 3] === 0) {
      data[off] = (hex >>> 16) & 0xff;
      data[off + 1] = (hex >>> 8) & 0xff;
      data[off + 2] = hex & 0xff;
      data[off + 3] = alpha;
    } else if (alpha > 0) {
      const a = alpha / 255;
      const inv = 1 - a;
      data[off] = Math.round(((hex >>> 16) & 0xff) * a + data[off] * inv);
      data[off + 1] = Math.round(((hex >>> 8) & 0xff) * a + data[off + 1] * inv);
      data[off + 2] = Math.round((hex & 0xff) * a + data[off + 2] * inv);
      data[off + 3] = Math.min(255, Math.round(alpha + data[off + 3] * inv));
    }
  };

  const rect = (x, y, w, h, hex, alpha = 255) => {
    for (let dy = 0; dy < h; dy++) {
      for (let dx = 0; dx < w; dx++) {
        set(x + dx, y + dy, hex, alpha);
      }
    }
  };

  const border = (x, y, w, h, hex, t = 1, alpha = 255) => {
    rect(x, y, w, t, hex, alpha);
    rect(x, y + h - t, w, t, hex, alpha);
    rect(x, y, t, h, hex, alpha);
    rect(x + w - t, y, t, h, hex, alpha);
  };

  const circle = (cx, cy, r, hex, alpha = 255) => {
    const r2 = r * r;
    for (let dy = Math.ceil(-r); dy <= Math.floor(r); dy++) {
      for (let dx = Math.ceil(-r); dx <= Math.floor(r); dx++) {
        if (dx * dx + dy * dy <= r2) {
          set(cx + dx, cy + dy, hex, alpha);
        }
      }
    }
  };

  const line = (x0, y0, x1, y1, hex, alpha = 255) => {
    let ix0 = Math.round(x0);
    let iy0 = Math.round(y0);
    const ix1 = Math.round(x1);
    const iy1 = Math.round(y1);
    const dx = Math.abs(ix1 - ix0);
    const dy = Math.abs(iy1 - iy0);
    const sx = ix0 < ix1 ? 1 : -1;
    const sy = iy0 < iy1 ? 1 : -1;
    let err = dx - dy;
    while (true) {
      set(ix0, iy0, hex, alpha);
      if (ix0 === ix1 && iy0 === iy1) break;
      const e2 = err * 2;
      if (e2 > -dy) { err -= dy; ix0 += sx; }
      if (e2 < dx) { err += dx; iy0 += sy; }
    }
  };

  const drawGrid = (ox, oy, rows, palette, scale = 2) => {
    for (let r = 0; r < rows.length; r++) {
      const row = rows[r];
      for (let c = 0; c < row.length; c++) {
        const ch = row[c];
        if (ch === "." || ch === " ") continue;
        const entry = palette[ch];
        if (entry === undefined) continue;
        const hex = Array.isArray(entry) ? entry[0] : entry;
        const alpha = Array.isArray(entry) ? entry[1] : 255;
        rect(ox + c * scale, oy + r * scale, scale, scale, hex, alpha);
      }
    }
  };

  const blit = (src, sx, sy, sw, sh, dx, dy, scale = 1) => {
    for (let y = 0; y < sh; y++) {
      for (let x = 0; x < sw; x++) {
        const off = ((sy + y) * src.width + (sx + x)) * 4;
        const a = src.data[off + 3];
        if (a === 0) continue;
        const hex = (src.data[off] << 16) | (src.data[off + 1] << 8) | src.data[off + 2];
        rect(dx + x * scale, dy + y * scale, scale, scale, hex, a);
      }
    }
  };

  return { width, height, data, set, rect, border, circle, line, drawGrid, blit };
}

/**
 * Generates the upgraded 16x32 Stardrop Saloon gilded walnut & brass CRT arcade cabinet.
 * Designed cleanly across two 16x16 tiles: top half (Front layer) + base half (Buildings layer).
 */
export function generateCabinetCanvas() {
  const c = createCanvas(16, 32);

  const P = {
    k: 0x1a1012, // warm dark outline
    w: 0x5c3422, // walnut mid
    d: 0x3b2016, // walnut shadow
    l: 0x824c31, // walnut highlight
    b: 0xd6a244, // gilded brass
    h: 0xf7d87c, // brass specular
    r: 0x9c6d28, // dark brass
    m: 0x13223b, // marquee midnight
    c: 0x0b152a, // CRT glass dark
    g: 0x17345a, // CRT phosphor glow
    y: 0x5be2ff, // frost cyan
    f: 0xff7a3c, // flame orange
    v: 0x58d97c, // emerald vine
    p: 0xc27bff, // void violet
    s: 0xffe885, // star gold
    e: 0xe64848, // ruby joystick ball
    i: 0xe6f8ff, // glass glint
    u: 0x261712, // recessed wood
    t: [0x0d080c, 128], // floor shadow
  };

  const rows = [
    "..kkkkkkkkkkkk..",
    ".khhbbbbbbbbhhk.",
    ".kbmmmmmmmmmmbk.",
    ".kbmvvyssyvvmbk.",
    ".kbmmysiiysmmbk.",
    ".krrbbbbbbbbrrk.",
    ".klddddddddddkk.",
    ".kldccccccccddk.",
    ".kldiigggggcddk.",
    ".kldgffyyggcddk.",
    ".kldffssyygcddk.",
    ".kldgvvppggcddk.",
    ".kldgggggggcddk.",
    ".klddddddddddkk.",
    ".kllwwwwwwwwddk.",
    "kkhbbbbbbbbbbhkk",
    "kllweewlllywswdk",
    "kllwkkwlllllwddk",
    "kkbbbbbbbbbbbbkk",
    ".kllwwwwwwwwddk.",
    ".klwddddddddwdk.",
    ".klwduuuuuudwdk.",
    ".klwdubbbbduwdk.",
    ".klwdubssbduwdk.",
    ".klwdubkkbduwdk.",
    ".klwduuuuuudwdk.",
    ".klwddddddddwdk.",
    ".krrbbbbbbbbrrk.",
    ".kllwwwwwwwwddk.",
    ".kkdkkkkkkkkd.k.",
    "..tttttttttttt..",
    "...tttttttttt...",
  ];

  // Fix row 29 cleanly for symmetrical feet.
  rows[29] = ".kkk..kkkk..kkk.";
  c.drawGrid(0, 0, rows, P, 1);
  // Subtle wood-grain dither & CRT scanlines.
  c.set(2, 20, 0x92593a);
  c.set(2, 24, 0x92593a);
  c.set(13, 21, 0x2c1710);
  c.set(13, 25, 0x2c1710);
  c.set(5, 16, 0xff9e9e); // joystick shine
  c.set(4, 16, 0xe64848);
  c.set(5, 17, 0xc8ced8); // metallic shaft
  return c;
}

export function generateCabinetPng() {
  const c = generateCabinetCanvas();
  return encodePng(c.width, c.height, c.data);
}

/**
 * Generates the upgraded 128x128 gilded walnut & brass CRT medallion icon.
 */
export function generateIconCanvas() {
  const c = createCanvas(128, 128);

  const OUTLINE = 0x160e14;
  const WOOD_DARK = 0x3b2016;
  const WOOD_MID = 0x5d3523;
  const WOOD_HI = 0x844e32;
  const BRASS_DARK = 0x996b27;
  const BRASS = 0xd8a648;
  const BRASS_HI = 0xfae08e;
  const BG_DEEP = 0x0b1326;
  const BG_MID = 0x142748;
  const BG_GLOW = 0x1e3f6e;
  const CYAN = 0x5ce0ff;
  const CYAN_HI = 0xc9f6ff;
  const FLAME = 0xff7b3d;
  const FLAME_HI = 0xffbe6b;
  const VINE = 0x58d878;
  const VINE_HI = 0xb4f7be;
  const RIFT = 0xbe78ff;
  const RIFT_HI = 0xe4c2ff;
  const GOLD = 0xffe478;
  const WHITE = 0xf8fcff;

  // Rounded walnut & gilded brass arcade bezel.
  for (let y = 0; y < 128; y++) {
    for (let x = 0; x < 128; x++) {
      const dx = Math.max(0, 12 - x, x - 115);
      const dy = Math.max(0, 12 - y, y - 115);
      const d = Math.hypot(dx, dy);
      if (d > 12.2) continue;

      if (d > 10.4) {
        c.set(x, y, OUTLINE);
      } else if (x < 6 || y < 6 || x > 121 || y > 121) {
        c.set(x, y, x + y < 128 ? WOOD_HI : WOOD_DARK);
      } else if (x < 10 || y < 10 || x > 117 || y > 117) {
        c.set(x, y, WOOD_MID);
      } else if (x < 14 || y < 14 || x > 113 || y > 113) {
        c.set(x, y, x + y < 126 ? BRASS_HI : x + y > 136 ? BRASS_DARK : BRASS);
      } else if (x < 16 || y < 16 || x > 111 || y > 111) {
        c.set(x, y, OUTLINE);
      } else {
        const radial = Math.hypot(x - 63.5, y - 63.5);
        c.set(x, y, radial < 26 ? BG_GLOW : radial < 46 ? BG_MID : BG_DEEP);
      }
    }
  }

  // Brass corner rivets.
  for (const [rx, ry] of [[11, 11], [116, 11], [11, 116], [116, 116]]) {
    c.circle(rx, ry, 3.2, OUTLINE);
    c.circle(rx, ry, 2.2, BRASS);
    c.set(rx - 1, ry - 1, BRASS_HI);
  }

  // Subtle CRT scanlines.
  for (let y = 18; y < 110; y += 4) {
    for (let x = 16; x < 112; x++) {
      const off = (y * 128 + x) * 4;
      c.data[off] = Math.floor(c.data[off] * 0.84);
      c.data[off + 1] = Math.floor(c.data[off + 1] * 0.84);
      c.data[off + 2] = Math.floor(c.data[off + 2] * 0.84);
    }
  }

  // Dual ornate brass astrolabe rings with 12 clock ticks.
  for (let y = 16; y < 112; y++) {
    for (let x = 16; x < 112; x++) {
      const r = Math.hypot(x - 63.5, y - 63.5);
      if (r >= 38.5 && r <= 42.5) {
        c.set(x, y, x + y < 128 ? BRASS_HI : BRASS);
      } else if ((r >= 37.2 && r < 38.5) || (r > 42.5 && r <= 43.8)) {
        c.set(x, y, OUTLINE);
      } else if (r >= 31.5 && r <= 33.2) {
        c.set(x, y, CYAN, 150);
      }
    }
  }

  // 4 elemental diamonds arranged around the World Tree.
  const drawGem = (cx, cy, main, hi) => {
    for (let dy = -9; dy <= 9; dy++) {
      for (let dx = -9; dx <= 9; dx++) {
        const m = Math.abs(dx) + Math.abs(dy);
        if (m > 9) continue;
        if (m === 9) c.set(cx + dx, cy + dy, OUTLINE);
        else if (m >= 7) c.set(cx + dx, cy + dy, GOLD);
        else c.set(cx + dx, cy + dy, dx + dy < 0 ? hi : main);
      }
    }
  };
  drawGem(64, 24, CYAN, CYAN_HI);    // North: Frost
  drawGem(104, 64, FLAME, FLAME_HI); // East: Flame
  drawGem(64, 104, VINE, VINE_HI);   // South: Vine
  drawGem(24, 64, RIFT, RIFT_HI);    // West: Shadow/Rift

  // Luminous Shattered Realms Tree silhouette in the center.
  // Roots & trunk.
  c.rect(60, 62, 8, 28, BRASS_DARK);
  c.rect(62, 62, 4, 26, BRASS);
  c.rect(63, 64, 2, 20, GOLD);
  c.line(60, 86, 48, 94, BRASS);
  c.line(67, 86, 79, 94, BRASS);
  c.line(61, 88, 54, 96, GOLD);
  c.line(66, 88, 73, 96, GOLD);
  // Branches & crystalline canopy.
  c.circle(64, 52, 18, CYAN, 120);
  c.circle(52, 56, 12, VINE, 175);
  c.circle(76, 56, 12, CYAN, 175);
  c.circle(64, 44, 13, CYAN_HI, 210);
  c.circle(64, 54, 9, GOLD, 235);
  c.circle(64, 54, 4, WHITE, 255);
  // Starlight blossoms in canopy.
  for (const [bx, by, col] of [
    [52, 50, FLAME_HI], [76, 50, RIFT_HI], [58, 40, WHITE],
    [70, 40, GOLD], [46, 58, VINE_HI], [82, 58, CYAN_HI],
  ]) {
    c.rect(bx - 1, by - 1, 3, 3, col);
    c.set(bx, by, WHITE);
  }

  // CRT glass corner highlights.
  c.line(20, 22, 34, 22, WHITE, 120);
  c.line(20, 23, 28, 23, CYAN_HI, 90);
  return c;
}

export function generateIconPng() {
  const c = generateIconCanvas();
  return encodePng(c.width, c.height, c.data);
}

/**
 * Generates the master 512x256 pixel-art spritesheet (16 cols x 8 rows of 32x32 cells).
 * Row 0: 10 elemental tiles + HighGround + ShadowZone + 4 tactical overlays
 * Row 1: 5 SR Heroes + World Tree Mini + 6 Stardew-Crossover Enemies + Boss Aura + 3 Constellation Nodes
 * Row 2: 12 Relics + Saloon Champion Trophy + Star Token + Upgrade Forge + Treasure Chest
 * Row 3: 5 Elemental Runes + 4 Stardew Seasons + 7 HUD Icons (Heart/Shield/Star/Ult/Energy/Undo/Reset)
 * Row 4: 8 Status Badges + 8 CRT Frame Corners / Brass Rivet Plaques
 * Row 5: 8 Card Art Illustrations + 4 Direction Arrows + 4 Daily Luck Tier Emblems
 * Rows 6-7: Four 64x64 showcase pixel emblems (World Tree, Star Colossus, Saloon Marquee, Alchemy Wheel) + 16 Saloon/Hero decals
 */
export function generateArcadeSheetCanvas() {
  const c = createCanvas(512, 256);

  // Common pixel-art outline & utility colors.
  const K = 0x161018;

  // =========================================================================
  // ROW 0 (y = 0): 12 Terrain Tiles + 4 Tactical Overlays (each 32x32)
  // =========================================================================
  const drawTileBase = (col, fill, hi, lo, bevel) => {
    const ox = col * 32;
    c.rect(ox + 1, 1, 30, 30, fill);
    c.rect(ox + 1, 1, 30, 2, hi);
    c.rect(ox + 1, 1, 2, 30, hi);
    c.rect(ox + 1, 29, 30, 2, lo);
    c.rect(ox + 29, 1, 2, 30, lo);
    c.border(ox, 0, 32, 32, bevel, 1);
  };

  // (0,0) Floor — carved starlight slate stone
  drawTileBase(0, 0x26324d, 0x35466b, 0x1a2338, 0x121828);
  c.rect(4, 15, 24, 1, 0x1d273f);
  c.rect(16, 4, 1, 11, 0x1d273f);
  c.rect(10, 16, 1, 12, 0x1d273f);
  c.set(7, 8, 0x5670a6);
  c.set(22, 22, 0x5670a6);
  c.set(25, 7, 0x86a8dc);

  // (1,0) Grass — lush Stardew meadow
  drawTileBase(1, 0x327a44, 0x4ba15b, 0x215730, 0x163c22);
  for (const [gx, gy] of [[6, 8], [18, 6], [10, 20], [22, 18], [14, 13]]) {
    c.rect(32 + gx, gy, 2, 5, 0x62c46c);
    c.rect(32 + gx - 2, gy + 2, 2, 3, 0x4ba15b);
    c.rect(32 + gx + 2, gy + 1, 2, 4, 0x235e32);
  }
  c.rect(32 + 23, 9, 2, 2, 0xffe878); // tiny meadow flower
  c.rect(32 + 8, 24, 2, 2, 0xfff5d6);

  // (2,0) Water — cobalt sparkling pool
  drawTileBase(2, 0x215a9e, 0x347ec9, 0x163e73, 0x0e2a52);
  for (const [wx, wy, ww] of [[5, 7, 9], [16, 11, 10], [6, 19, 12], [17, 24, 8]]) {
    c.rect(64 + wx, wy, ww, 2, 0x64b8ff);
    c.rect(64 + wx + 2, wy - 1, Math.max(2, ww - 4), 1, 0xc2ecff);
  }

  // (3,0) Ice — glacial crystalline slab
  drawTileBase(3, 0x6ecae8, 0xbaf3ff, 0x3f96bd, 0x29688a);
  c.line(96 + 5, 22, 96 + 22, 5, 0xe8fbff);
  c.line(96 + 6, 23, 96 + 23, 6, 0xe8fbff);
  c.line(96 + 13, 27, 96 + 27, 13, 0xc6f6ff);
  c.line(96 + 8, 9, 96 + 15, 16, 0x3984ab);
  c.line(96 + 15, 16, 96 + 12, 22, 0x3984ab);

  // (4,0) Wall — obsidian-brass rune pillar (3D isometric block)
  drawTileBase(4, 0x4b4c63, 0x767896, 0x2c2d3d, K);
  c.rect(128 + 3, 3, 26, 12, 0x6a6c8a);
  c.rect(128 + 5, 5, 22, 8, 0x8284a6);
  c.rect(128 + 3, 15, 26, 3, 0xd6a244); // brass band
  c.rect(128 + 13, 14, 6, 5, 0x5be2ff); // glowing rune core
  c.rect(128 + 14, 15, 4, 3, 0xd8faff);
  c.rect(128 + 4, 19, 24, 10, 0x35364a);
  c.rect(128 + 8, 21, 3, 6, 0x4b4c63);
  c.rect(128 + 21, 21, 3, 6, 0x4b4c63);

  // (5,0) Vine — tangled emerald briar over stone
  drawTileBase(5, 0x2a4536, 0x3c634d, 0x1a2e23, 0x122119);
  c.line(160 + 4, 6, 160 + 27, 25, 0x338f48);
  c.line(160 + 5, 6, 160 + 27, 24, 0x58d878);
  c.line(160 + 26, 6, 160 + 5, 26, 0x338f48);
  c.line(160 + 25, 6, 160 + 6, 26, 0x58d878);
  for (const [lx, ly] of [[8, 9], [22, 9], [15, 15], [9, 22], [22, 22]]) {
    c.rect(160 + lx - 2, ly - 1, 5, 3, 0x7ef28d);
    c.set(160 + lx, ly, 0x236932);
  }

  // (6,0) BurningVine — ember-lit blazing vines
  drawTileBase(6, 0x4f2318, 0x753520, 0x2e120d, 0x1d0b08);
  c.line(192 + 4, 6, 192 + 27, 25, 0xd45622);
  c.line(192 + 26, 6, 192 + 5, 26, 0xff8533);
  for (const [fx, fy] of [[8, 8], [22, 9], [15, 14], [9, 21], [21, 21]]) {
    c.circle(192 + fx, fy, 4, 0xff5a26);
    c.circle(192 + fx, fy - 1, 2.5, 0xffb83d);
    c.set(192 + fx, fy - 1, 0xfff5b8);
  }

  // (7,0) Fire — roaring multi-layer flame tile
  drawTileBase(7, 0x471a14, 0x6b281c, 0x280d0a, 0x1a0806);
  c.circle(224 + 16, 20, 10, 0xd93c1e);
  c.circle(224 + 11, 17, 7, 0xff6e2b);
  c.circle(224 + 21, 18, 6, 0xff6e2b);
  c.circle(224 + 16, 14, 7, 0xffa933);
  c.circle(224 + 16, 16, 4, 0xffe970);
  c.rect(224 + 15, 6, 2, 5, 0xfff7bd);
  c.rect(224 + 9, 9, 2, 4, 0xffbe42);
  c.rect(224 + 22, 10, 2, 4, 0xffbe42);

  // (8,0) Steam — billowing cyan-white cloud puffs
  drawTileBase(8, 0x3b4d5e, 0x526b82, 0x273542, 0x1a2530);
  c.circle(256 + 11, 17, 7, 0x9ab8c9);
  c.circle(256 + 20, 18, 6, 0x9ab8c9);
  c.circle(256 + 16, 13, 8, 0xd2e8f2);
  c.circle(256 + 15, 11, 5, 0xf2fbff);
  c.circle(256 + 22, 14, 4, 0xe2f3fa);

  // (9,0) Chasm — abyssal starfield void pit
  drawTileBase(9, 0x090814, 0x3e2d5c, 0x05040a, 0x1f1633);
  c.border(288 + 2, 2, 28, 28, 0x5e3b94, 2);
  c.rect(288 + 5, 5, 22, 22, 0x070512);
  c.circle(288 + 16, 16, 8, 0x1c1038);
  c.circle(288 + 16, 16, 4, 0x0a0617);
  for (const [sx, sy, col] of [[8, 9, 0xb878ff], [23, 10, 0x62d9ff], [11, 22, 0xffe478], [22, 22, 0xb878ff]]) {
    c.set(288 + sx, sy, col);
  }

  // (10,0) HighGround — gilded elevated stone terrace (+25% bonus!)
  drawTileBase(10, 0x5c4c38, 0x8a7554, 0x382c1f, K);
  c.rect(320 + 2, 2, 28, 22, 0x7a684e);
  c.rect(320 + 4, 4, 24, 18, 0x968262);
  c.border(320 + 2, 2, 28, 22, 0xe6b850, 2);
  c.rect(320 + 2, 24, 28, 6, 0x3d3023); // cliff vertical face
  c.rect(320 + 6, 25, 4, 4, 0x524130);
  c.rect(320 + 22, 25, 4, 4, 0x524130);
  // Crisp gold upward chevron.
  c.line(320 + 11, 15, 320 + 16, 10, 0xffe885);
  c.line(320 + 16, 10, 320 + 21, 15, 0xffe885);
  c.line(320 + 11, 16, 320 + 16, 11, 0xd69a2c);
  c.line(320 + 16, 11, 320 + 21, 16, 0xd69a2c);

  // (11,0) ShadowZone — umbral rune vortex
  drawTileBase(11, 0x1e1433, 0x3c2763, 0x110a1f, 0x0d0718);
  c.circle(352 + 16, 16, 11, 0x3d1e6d);
  c.circle(352 + 16, 16, 8, 0x221040);
  c.circle(352 + 16, 16, 4, 0x994dff);
  c.circle(352 + 16, 16, 2, 0xe6ccff);

  // (12,0) Tactical Select Cursor (Gold brackets)
  const drawBrackets = (col, hex, hi) => {
    const ox = col * 32;
    for (const [bx, by, dx, dy] of [[2, 2, 1, 1], [29, 2, -1, 1], [2, 29, 1, -1], [29, 29, -1, -1]]) {
      for (let i = 0; i < 8; i++) {
        c.rect(ox + bx + dx * i, by, 2, 2, i < 3 ? hi : hex);
        c.rect(ox + bx, by + dy * i, 2, 2, i < 3 ? hi : hex);
      }
    }
  };
  drawBrackets(12, 0xf2be42, 0xfff3ad);

  // (13,0) Move Range Highlight (Cyan tactical diamond)
  c.border(416 + 2, 2, 28, 28, 0x5be2ff, 2, 200);
  c.rect(416 + 4, 4, 24, 24, 0x38b6ff, 68);
  for (let d = -6; d <= 6; d++) {
    c.set(416 + 16 + d, 16 - (6 - Math.abs(d)), 0xbdf4ff, 220);
    c.set(416 + 16 + d, 16 + (6 - Math.abs(d)), 0xbdf4ff, 220);
  }

  // (14,0) Target Attack Reticle (Crimson crosshair)
  drawBrackets(14, 0xe84855, 0xffb3ba);
  c.rect(448 + 15, 6, 2, 6, 0xff6b78);
  c.rect(448 + 15, 20, 2, 6, 0xff6b78);
  c.rect(448 + 6, 15, 6, 2, 0xff6b78);
  c.rect(448 + 20, 15, 6, 2, 0xff6b78);

  // (15,0) High-Ground Crown Emblem
  c.circle(480 + 16, 16, 12, 0x382814);
  c.circle(480 + 16, 16, 10, 0xd6a244);
  c.circle(480 + 16, 16, 8, 0x261c14);
  c.line(480 + 10, 19, 480 + 16, 11, 0xffe885);
  c.line(480 + 16, 11, 480 + 22, 19, 0xffe885);
  c.line(480 + 10, 20, 480 + 16, 12, 0xffe885);
  c.line(480 + 16, 12, 480 + 22, 20, 0xffe885);

  // =========================================================================
  // ROW 1 (y = 32): 5 SR Heroes + World Tree Mini + 6 Enemies + Boss Aura + 3 Nodes
  // Each hero/enemy is a crisp 16x16 pixel-art sprite scaled 2x into 32x32!
  // =========================================================================

  // (0,1) Hero 0: 白棠 (Hakuto) — Snow-white hair, frost-blue floral cloak, ice crystal staff
  c.drawGrid(0, 32, [
    ".....kkkkkk.....",
    "....kwwwwwwk..k.",
    "...kwwiwwiwwkkyk",
    "...kwwkkkkwwkkyk",
    "...kwksssskwk.k.",
    "...kwkeksbkwk.k.",
    "....kksssskk..k.",
    "...kbbccccbbkkbk",
    "..kbbcciiiccbkbk",
    "..kbbcbbbbcbk.k.",
    "...kkbbbbbbk..k.",
    "...kbbwwwwbbk.k.",
    "...kbwwbbwwbk.k.",
    "....kbbkkbbk..k.",
    "....kddkkddk....",
    "....kkkkkkkk....",
  ], {
    k: K, w: 0xeef6ff, i: 0xffffff, s: 0xffdfc4, e: 0x3b86cc, b: 0x4ca6e8,
    c: 0x9ce2ff, y: 0x5ceeff, d: 0x2a568a,
  }, 2);

  // (1,1) Hero 1: 赤炎 (Chiyan) — Crimson hair, gold pauldron, red scarf, blazing blade
  c.drawGrid(32, 32, [
    ".....kkkkkk...k.",
    "...kkrfrfrkk.kfk",
    "..krrfrrrfrrkfyk",
    "...krrkkkkrrkfy.",
    "...krksssskrkfk.",
    "...krkekrekrkfk.",
    "....kksssskkkgk.",
    "..kgggrrrrgggkk.",
    ".kgrrgrgggrggk..",
    ".krr.krrrrkrrk..",
    ".....kddddk.....",
    "....kddggddk....",
    "....kddkkddk....",
    "....krrkkrrk....",
    "....kbbkkbbk....",
    "....kkkkkkkk....",
  ], {
    k: K, r: 0xd93829, f: 0xff7b2e, y: 0xffe46b, s: 0xfad2b4, e: 0x6b1812,
    g: 0xf2bf49, d: 0x4a2420, b: 0x2b1714,
  }, 2);

  // (2,1) Hero 2: 暗影 (Shadow) — Midnight hood, glowing violet eyes, twin shadow daggers
  c.drawGrid(64, 32, [
    ".....kkkkkk.....",
    "....kppppppk....",
    "...kppddddppk...",
    "...kpddkkddpk...",
    "...kpdkvkvkpk...",
    "...kpddddddpk...",
    "....kkddddkk....",
    ".k..kppvvppk..k.",
    "klk.kppddppk.klk",
    "klkkppddddppkklk",
    ".kk.kpddddpk.kk.",
    "....kpddpppk....",
    "...kppddddppk...",
    "...kpdkkkkdpk...",
    "....kk....kk....",
    "................",
  ], {
    k: K, p: 0x45276b, d: 0x211436, v: 0xd485ff, l: 0xb6c8e0,
  }, 2);

  // (3,1) Hero 3: 青蘿 (Aoiro) — Jade hood, thorny vine longbow, emerald venom arrow
  c.drawGrid(96, 32, [
    ".....kkkkkk.....",
    "....kggggggk..k.",
    "...kggllllggkkbk",
    "...kggkkkkggk.kb",
    "...kgksssskgk.kb",
    "...kgkekgekgk.kb",
    "....kksssskk..kb",
    "...kggddddggkkvk",
    "..kggdlllldggvv.",
    "..kg.kggggk.kkb.",
    ".....kddddk..kb.",
    "....kdgkkdgk.kb.",
    "....kggkkggk.kb.",
    "....kbbkkbbkkbk.",
    "....kkkkkkkk.k..",
    "................",
  ], {
    k: K, g: 0x2e8f4e, l: 0x72e088, s: 0xfad8be, e: 0x1b4d2a, d: 0x1d4f30,
    b: 0x7c4c2b, v: 0x9cff5e,
  }, 2);

  // (4,1) Hero 4: 灰燼 (Cinder) — Ash-silver hair, phoenix wing plume, gilded crimson coat
  c.drawGrid(128, 32, [
    ".kk..kkkkkk..kk.",
    "kffkkiaaaaiikkfk",
    "kfykaiaaaaiakyfk",
    ".kfkaakkkkaakfk.",
    "..kkaksssskakk..",
    "...kakekrekak...",
    "....kksssskk....",
    "..kccggrrggcck..",
    ".kcccgrffrgccck.",
    ".kcc.krrrrk.cck.",
    ".....krrrrk.....",
    "....krrggrrk....",
    "....kcckkcck....",
    "....kddkkddk....",
    "....kkkkkkkk....",
    "................",
  ], {
    k: K, a: 0xbcc4d4, i: 0xeaf0fa, f: 0xff6e2b, y: 0xffe670, s: 0xf5d0b5,
    e: 0xa6281c, c: 0x4b4654, r: 0xb82e2e, g: 0xe8b648, d: 0x2a2530,
  }, 2);

  // (5,1) World Tree Miniature Crest
  c.circle(160 + 16, 48, 13, 0x13263d);
  c.circle(160 + 16, 48, 11, 0x1c3d5e);
  c.rect(160 + 14, 48, 4, 11, 0xd6a244);
  c.circle(160 + 16, 44, 7, 0x58d878);
  c.circle(160 + 16, 42, 5, 0x62e5ff);
  c.circle(160 + 16, 43, 2, 0xfff7b8);

  // (6,1) Enemy 0: Shadow Brute (Stardew Mines crossover)
  c.drawGrid(192, 32, [
    "....kkkkkkkk....",
    "...kddddddddk...",
    "..kddppppppddk..",
    "..kdppddddppdk..",
    "..kdpdyddydpdk..",
    "..kdpddddddpdk..",
    ".kkddddddddddkk.",
    "kddpddddddddpddk",
    "kddpddddddddpddk",
    "kdddppddddppdddk",
    ".kkddddddddddkk.",
    "..kddddddddddk..",
    "..kddddkkddddk..",
    "..kdddk..kdddk..",
    "..kkkk....kkkk..",
    "................",
  ], {
    k: 0x0b0812, d: 0x1e182e, p: 0x3b2c59, y: 0xffe85c,
  }, 2);

  // (7,1) Enemy 1: Frost Slime (Stardew Frost Jelly crossover)
  c.drawGrid(224, 32, [
    ".......kk.......",
    "......kcck......",
    ".......kk.......",
    ".....k.kk.k.....",
    "....kckcckck....",
    "...kcciiiicck...",
    "..kcciiiccccck..",
    "..kcciccccccck..",
    ".kcccckcckcccck.",
    ".kcccckcckcccck.",
    ".kcccccccccccck.",
    ".kbbccccccccbbk.",
    ".kbbbbbbbbbbbbk.",
    "..kddddddddddk..",
    "...kkkkkkkkkk...",
    "................",
  ], {
    k: 0x102840, c: 0x5cd8ff, i: 0xdffaff, b: 0x2f99cf, d: 0x1e6b9c,
  }, 2);

  // (8,1) Enemy 2: Briar Crow (Stardew Crow crossover)
  c.drawGrid(256, 32, [
    ".....kkkkk......",
    "....kdddddkn....",
    "...kdddrddk.....",
    "..kdddddddkyyk..",
    "..kdddddddkyk...",
    ".kkggggggggkk...",
    "kddgllggllgddk..",
    "kdddggggggdddk..",
    "kddddddddddddk..",
    ".kkddddddddkk...",
    "...kddddddk.....",
    "....kddddk......",
    "....k.kk.k......",
    "...kyk..kyk.....",
    "...kkk..kkk.....",
    "................",
  ], {
    k: 0x0c0b12, d: 0x282636, r: 0xf04848, y: 0xf5c442, g: 0x2e8f4e, l: 0x76e88a,
    n: 0x181624,
  }, 2);

  // (9,1) Enemy 3: Magma Sprite (Ginger Island Volcano crossover)
  c.drawGrid(288, 32, [
    ".......kk.......",
    "......kffk......",
    "....kkfyyfkk....",
    "...kffyyyyffk...",
    "..kffyyiiyyffk..",
    "..kfyyikkiyffk..",
    ".kffyyikkiyffk..",
    ".kffyyyyyyyyffk.",
    ".krrffyyyyffrrk.",
    "..krrffffffrrk..",
    "..krrrffffrrrk..",
    "...krrrrrrrrk...",
    "....krrkkrrk....",
    ".....kk..kk.....",
    "................",
    "................",
  ], {
    k: 0x3b0f0a, r: 0xc92e1c, f: 0xff6e2b, y: 0xffc83d, i: 0xfff8c4,
  }, 2);

  // (10,1) Enemy 4: Void Serpent (Skull Cavern Royal Serpent crossover)
  c.drawGrid(320, 32, [
    "....kkkk........",
    "...kvvvvk..kk...",
    "..kvvmmvvkkmmk..",
    "..kvyvvvvkmmmk..",
    "..kvvvwwvkmmk...",
    "...kkkkvvvkk....",
    "......kvvvvk....",
    "..kk.kvvmmvvk...",
    ".kmmkkvvmmvvk...",
    ".kmmmkvvvvk.....",
    "..kkkvvvvk......",
    "....kvvmmvk.....",
    ".....kvvvvkk....",
    "......kkvvvvk...",
    "........kkkk....",
    "................",
  ], {
    k: 0x170b24, v: 0x62309e, m: 0xc75ce8, y: 0xffe45c, w: 0xf5f7ff,
  }, 2);

  // (11,1) Enemy 5: Star Colossus Boss (Stardrop & Starlight Golem Titan)
  c.drawGrid(352, 32, [
    "....kkggggkk....",
    "...kgvvvvvvgk...",
    "..kgvvyvvyyvgk..",
    "..kgvvvvvvvvgk..",
    ".kggkkkkkkkkggk.",
    "kggbvvvvvvvvbgkk",
    "kgbbvvvssvvvbbgk",
    "kgbbvvssssvvbbgk",
    "kgbbvvvssvvvbbgk",
    "kggbvvvvvvvvbgkk",
    ".kkkggggggggkkk.",
    "..kbbbbbbbbbkk..",
    "..kbbbgkkggbbk..",
    "..kbbbk..kbbbk..",
    "..kgggk..kgggk..",
    "..kkkkk..kkkkk..",
  ], {
    k: 0x120c21, g: 0xf0be48, v: 0x452d78, b: 0x2a1d4d, y: 0x62ecff, s: 0xd966ff,
  }, 2);

  // (12,1) Boss Phase 2 Crown Aura
  c.circle(384 + 16, 48, 13, 0xc75ce8, 95);
  c.circle(384 + 16, 48, 9, 0xffe478, 140);
  c.drawGrid(384, 32, [
    "................",
    "................",
    "....k..kk..k....",
    "...kgkkggkkgk...",
    "...kggggggggk...",
    "...kgyggggygk...",
    "...kggggggggk...",
    "...kkkkkkkkkk...",
    "................",
  ], { k: K, g: 0xf2c249, y: 0xd966ff }, 2);

  // (13,1) Constellation Node: Battle (Crossed Swords)
  c.circle(416 + 16, 48, 13, 0x2b3b59);
  c.circle(416 + 16, 48, 11, 0x172236);
  c.line(416 + 8, 40, 416 + 24, 56, 0xd8e4f5);
  c.line(416 + 24, 40, 416 + 8, 56, 0xd8e4f5);
  c.line(416 + 9, 40, 416 + 24, 55, 0xffffff);
  c.line(416 + 23, 40, 416 + 8, 55, 0xffffff);
  c.rect(416 + 8, 53, 4, 4, 0xd6a244);
  c.rect(416 + 20, 53, 4, 4, 0xd6a244);

  // (14,1) Constellation Node: Elite / Boss (Horned Star Skull)
  c.circle(448 + 16, 48, 13, 0x5c1f30);
  c.circle(448 + 16, 48, 11, 0x29111d);
  c.circle(448 + 16, 46, 7, 0xf2e4d8);
  c.rect(448 + 12, 44, 3, 3, 0xe84855);
  c.rect(448 + 17, 44, 3, 3, 0xe84855);
  c.rect(448 + 12, 51, 8, 4, 0xf2e4d8);
  c.rect(448 + 14, 53, 1, 2, K);
  c.rect(448 + 17, 53, 1, 2, K);

  // (15,1) Constellation Node: Rest/Sanctuary (Warm Campfire)
  c.circle(480 + 16, 48, 13, 0x244a38);
  c.circle(480 + 16, 48, 11, 0x132b22);
  c.line(480 + 9, 55, 480 + 23, 52, 0x7c4b32);
  c.line(480 + 9, 52, 480 + 23, 55, 0x7c4b32);
  c.circle(480 + 16, 48, 6, 0xff6e2b);
  c.circle(480 + 16, 47, 4, 0xffc83d);
  c.circle(480 + 16, 46, 2, 0xfff8c4);

  // =========================================================================
  // ROW 2 (y = 64): 12 Relics + Saloon Champion Trophy + Star Token + Anvil + Chest
  // =========================================================================
  const drawRelicBg = (col, rim, inner) => {
    const ox = col * 32;
    c.circle(ox + 16, 80, 14, K);
    c.circle(ox + 16, 80, 13, rim);
    c.circle(ox + 16, 80, 11, inner);
  };

  // Relic 0: Wildfire Core
  drawRelicBg(0, 0xd6a244, 0x3b1714);
  c.circle(16, 80, 7, 0xff5a26);
  c.circle(15, 79, 4, 0xffc23d);
  c.circle(14, 78, 2, 0xfff8c4);

  // Relic 1: Permafrost Prism
  drawRelicBg(1, 0x78d8ff, 0x152c47);
  for (let d = -8; d <= 8; d++) {
    const w = 8 - Math.abs(d);
    c.rect(32 + 16 - w, 80 + d, w * 2 + 1, 1, d < 0 ? 0xaef4ff : 0x4db8f0);
  }
  c.rect(32 + 15, 75, 2, 8, 0xffffff);

  // Relic 2: Swift Hourglass
  drawRelicBg(2, 0xd6a244, 0x1b2740);
  c.rect(64 + 10, 71, 12, 2, 0xf2c85b);
  c.rect(64 + 10, 87, 12, 2, 0xf2c85b);
  c.rect(64 + 12, 73, 8, 4, 0x5be2ff);
  c.rect(64 + 14, 77, 4, 6, 0xffe478);
  c.rect(64 + 12, 83, 8, 4, 0x5be2ff);

  // Relic 3: Rift Gauntlet
  drawRelicBg(3, 0xb878ff, 0x24163d);
  c.rect(96 + 11, 74, 10, 12, 0x7848b8);
  c.rect(96 + 10, 72, 3, 5, 0xd6a244);
  c.rect(96 + 14, 71, 3, 5, 0xd6a244);
  c.rect(96 + 18, 72, 3, 5, 0xd6a244);
  c.circle(96 + 16, 80, 3, 0x5be2ff);

  // Relic 4: Stardrop Charm (Iconic purple Stardew Stardrop!)
  drawRelicBg(4, 0xf2c85b, 0x28173d);
  c.circle(128 + 16, 80, 7, 0xb548e8);
  c.circle(128 + 16, 72, 3, 0xd478ff);
  c.circle(128 + 9, 78, 3, 0xb548e8);
  c.circle(128 + 23, 78, 3, 0xb548e8);
  c.circle(128 + 12, 86, 3, 0x8e30bd);
  c.circle(128 + 20, 86, 3, 0x8e30bd);
  c.rect(128 + 15, 69, 2, 4, 0x58d878);
  c.circle(128 + 14, 78, 2, 0xf2baff);

  // Relic 5: Saloon Lucky Coin (Bonus Shard)
  drawRelicBg(5, 0xffe478, 0x3b2a12);
  c.circle(160 + 16, 80, 8, 0xf0b83c);
  c.circle(160 + 16, 80, 6, 0xffe478);
  c.rect(160 + 15, 76, 2, 8, 0xb87b1e);
  c.rect(160 + 12, 79, 8, 2, 0xb87b1e);

  // Relic 6: Gus's Spice Flask
  drawRelicBg(6, 0xff8c42, 0x331c14);
  c.rect(192 + 14, 70, 4, 4, 0xd6a244);
  c.circle(192 + 16, 82, 7, 0xd94826);
  c.circle(192 + 15, 81, 4, 0xff9e3d);
  c.set(192 + 13, 79, 0xfff4c2);

  // Relic 7: Thornguard Brooch
  drawRelicBg(7, 0x58d878, 0x183324);
  c.circle(224 + 16, 80, 8, 0x2e8f4e);
  c.circle(224 + 16, 80, 5, 0x72e88a);
  c.circle(224 + 16, 80, 2, 0xf0485c);

  // Relic 8: Highland Compass
  drawRelicBg(8, 0xf2c85b, 0x212c42);
  c.circle(256 + 16, 80, 8, 0xd6a244);
  c.circle(256 + 16, 80, 6, 0x162238);
  c.line(256 + 16, 74, 256 + 16, 80, 0xff5a5a);
  c.line(256 + 16, 80, 256 + 16, 86, 0x80d8ff);

  // Relic 9: Shadow Veil Cloak
  drawRelicBg(9, 0x9958e8, 0x181029);
  c.circle(288 + 16, 78, 7, 0x4b2a7a);
  c.rect(288 + 10, 78, 12, 9, 0x321a54);
  c.circle(288 + 16, 75, 2, 0xffe478);

  // Relic 10: Phoenix Feather
  drawRelicBg(10, 0xff9438, 0x331512);
  c.line(320 + 10, 87, 320 + 22, 72, 0xffe478);
  c.line(320 + 11, 86, 320 + 21, 73, 0xff6e2b);
  c.circle(320 + 19, 75, 4, 0xff5a26);
  c.circle(320 + 20, 74, 2, 0xfff5a8);

  // Relic 11: Prismatic Shard (Stardew Rainbow Crossover!)
  drawRelicBg(11, 0xe8f4ff, 0x1b2442);
  const rainbow = [0xff5c77, 0xffa842, 0xffe85c, 0x5ce07a, 0x5cc8ff, 0xb878ff];
  for (let i = 0; i < 6; i++) {
    c.rect(352 + 10 + i * 2, 74 + Math.abs(i - 2), 2, 12 - Math.abs(i - 2) * 2, rainbow[i]);
  }
  c.set(352 + 15, 77, 0xffffff);

  // (12,2) Gus's Saloon Champion Trophy
  c.rect(384 + 10, 89, 12, 3, 0x9c6d28);
  c.rect(384 + 14, 84, 4, 5, 0xd6a244);
  c.rect(384 + 9, 72, 14, 12, 0xf2c249);
  c.rect(384 + 11, 74, 10, 8, 0xffe885);
  c.border(384 + 6, 74, 4, 6, 0xd6a244, 1);
  c.border(384 + 22, 74, 4, 6, 0xd6a244, 1);
  c.circle(384 + 16, 77, 3, 0xc25cf2); // Stardrop gem on trophy!

  // (13,2) Star Token Coin
  c.circle(416 + 16, 80, 11, K);
  c.circle(416 + 16, 80, 9, 0x5be2ff);
  c.circle(416 + 16, 80, 7, 0x1c4a75);
  c.rect(416 + 15, 75, 2, 10, 0xffe878);
  c.rect(416 + 11, 79, 10, 2, 0xffe878);

  // (14,2) Card Upgrade Forge Anvil + Star
  c.rect(448 + 7, 84, 18, 4, 0x6a728a);
  c.rect(448 + 11, 80, 10, 4, 0x8b95b2);
  c.rect(448 + 15, 70, 2, 8, 0xffe878);
  c.rect(448 + 12, 73, 8, 2, 0xffe878);

  // (15,2) Treasure Chest
  c.rect(480 + 6, 74, 20, 14, 0x6e3d24);
  c.border(480 + 6, 74, 20, 14, 0xd6a244, 2);
  c.rect(480 + 6, 80, 20, 2, 0xd6a244);
  c.rect(480 + 14, 79, 4, 4, 0xffe878);

  // =========================================================================
  // ROW 3 (y = 96): 5 Elemental Runes + 4 Stardew Seasons + 7 HUD Icons
  // =========================================================================
  const drawRuneStone = (col, borderCol, bgCol) => {
    const ox = col * 32;
    c.rect(ox + 4, 98, 24, 28, K);
    c.rect(ox + 5, 99, 22, 26, borderCol);
    c.rect(ox + 7, 101, 18, 22, bgCol);
  };
  // Rune 0: Flame
  drawRuneStone(0, 0xff823c, 0x3b1714);
  c.circle(16, 114, 6, 0xff5a26);
  c.circle(16, 112, 4, 0xffbe3d);
  c.rect(15, 105, 2, 6, 0xfff5b8);

  // Rune 1: Frost
  drawRuneStone(1, 0x6be0ff, 0x132b47);
  c.line(32 + 16, 104, 32 + 16, 120, 0xbef5ff);
  c.line(32 + 9, 112, 32 + 23, 112, 0xbef5ff);
  c.line(32 + 11, 107, 32 + 21, 117, 0x6be0ff);
  c.line(32 + 21, 107, 32 + 11, 117, 0x6be0ff);

  // Rune 2: Wall
  drawRuneStone(2, 0xc9ccd9, 0x2b2d3d);
  c.rect(64 + 9, 106, 14, 12, 0x8e92ab);
  c.rect(64 + 9, 111, 14, 2, 0x3a3c52);
  c.rect(64 + 15, 106, 2, 5, 0x3a3c52);
  c.rect(64 + 12, 113, 2, 5, 0x3a3c52);

  // Rune 3: Vine
  drawRuneStone(3, 0x68e080, 0x173624);
  c.line(96 + 10, 119, 96 + 22, 105, 0x58d878);
  c.circle(96 + 12, 110, 3, 0x7ef296);
  c.circle(96 + 20, 115, 3, 0x7ef296);

  // Rune 4: Rift
  drawRuneStone(4, 0xc27bff, 0x23133d);
  c.circle(128 + 16, 112, 7, 0x9c4dff);
  c.circle(128 + 16, 112, 4, 0x1b0e30);
  c.line(128 + 12, 112, 128 + 22, 112, 0xffe478);
  c.line(128 + 19, 109, 128 + 22, 112, 0xffe478);
  c.line(128 + 19, 115, 128 + 22, 112, 0xffe478);

  // Season 0: Spring (Cherry Blossom)
  c.circle(160 + 16, 112, 13, 0x2b593b);
  c.circle(160 + 16, 112, 11, 0x1a3829);
  for (const [px, py] of [[16, 105], [22, 110], [19, 118], [13, 118], [10, 110]]) {
    c.circle(160 + px, py, 4, 0xffa6c9);
  }
  c.circle(160 + 16, 112, 3, 0xffe478);

  // Season 1: Summer (Radiant Sun)
  c.circle(192 + 16, 112, 13, 0x8f4c16);
  c.circle(192 + 16, 112, 11, 0x3b2110);
  c.circle(192 + 16, 112, 6, 0xffd242);
  for (const [dx, dy] of [[0, -9], [0, 9], [-9, 0], [9, 0], [-6, -6], [6, -6], [-6, 6], [6, 6]]) {
    c.rect(192 + 15 + dx, 111 + dy, 2, 2, 0xff8c2b);
  }

  // Season 2: Fall (Harvest Pumpkin & Maple Leaf)
  c.circle(224 + 16, 112, 13, 0x7a3818);
  c.circle(224 + 16, 112, 11, 0x33180c);
  c.circle(224 + 16, 114, 7, 0xf27d24);
  c.circle(224 + 16, 114, 4, 0xffa838);
  c.rect(224 + 15, 104, 2, 4, 0x58b848);

  // Season 3: Winter (Crystalline Snowflake)
  c.circle(256 + 16, 112, 13, 0x2f688a);
  c.circle(256 + 16, 112, 11, 0x132a40);
  c.line(256 + 16, 103, 256 + 16, 121, 0xd8faff);
  c.line(256 + 7, 112, 256 + 25, 112, 0xd8faff);
  c.line(256 + 10, 106, 256 + 22, 118, 0x6be0ff);
  c.line(256 + 22, 106, 256 + 10, 118, 0x6be0ff);

  // HUD 9: Heart
  c.drawGrid(288, 96, [
    "................",
    "................",
    "...kkk....kkk...",
    "..krrrk..krrrk..",
    ".krirrrkkrrrrrk.",
    ".krirrrrrrrrrrk.",
    ".krrrrrrrrrrrrk.",
    ".krrrrrrrrrrrrk.",
    "..krrrrrrrrrrk..",
    "...krrrrrrrrk...",
    "....krrrrrrk....",
    ".....krrrrk.....",
    "......krrk......",
    ".......kk.......",
  ], { k: K, r: 0xe83b4c, i: 0xffa8b4 }, 2);

  // HUD 10: Shield
  c.drawGrid(320, 96, [
    "................",
    "...kkkkkkkkkk...",
    "..kggggggggggk..",
    "..kgbbbbbbbbgk..",
    "..kgbiibbbbbgk..",
    "..kgbibbbbbbgk..",
    "..kgbbbbbbbbgk..",
    "...kgbbbbbbgk...",
    "...kgbbbbbbgk...",
    "....kgbbbbgk....",
    ".....kgbbgk.....",
    "......kggk......",
    ".......kk.......",
  ], { k: K, g: 0xe6b84c, b: 0x4b94d9, i: 0xbce6ff }, 2);

  // HUD 11: Star
  c.drawGrid(352, 96, [
    ".......kk.......",
    "......kggk......",
    "......kggk......",
    ".....kgiigk.....",
    ".kkkkkggggkkkkk.",
    "kggggggggggggggk",
    ".kggggiiiiggggk.",
    "..kggggggggggk..",
    "...kggggggggk...",
    "...kggggggggk...",
    "..kggggkkggggk..",
    "..kgggk..kgggk..",
    ".kggkk....kkggk.",
    ".kkk........kkk.",
  ], { k: 0x5c3a0e, g: 0xffd84d, i: 0xfff8c4 }, 2);

  // HUD 12: Ult Orb (Lightning/Sunburst)
  c.circle(384 + 16, 112, 12, K);
  c.circle(384 + 16, 112, 10, 0x3b86ff);
  c.circle(384 + 16, 112, 7, 0x62f0ff);
  c.line(384 + 18, 104, 384 + 13, 112, 0xffe870);
  c.line(384 + 13, 112, 384 + 19, 112, 0xffe870);
  c.line(384 + 19, 112, 384 + 14, 120, 0xffe870);

  // HUD 13: Energy Crystal
  for (let d = -10; d <= 10; d++) {
    const w = Math.max(0, 8 - Math.floor(Math.abs(d) * 0.8));
    c.rect(416 + 16 - w, 112 + d, w * 2 + 1, 1, d < 0 ? 0x9cf0ff : 0x2ea4eb);
  }
  c.rect(416 + 15, 106, 2, 10, 0xffffff);

  // HUD 14: Undo Curved Arrow
  c.circle(448 + 16, 112, 12, 0x263452);
  c.line(448 + 10, 110, 448 + 20, 110, 0xffe478);
  c.line(448 + 20, 110, 448 + 20, 118, 0xffe478);
  c.line(448 + 10, 110, 448 + 14, 106, 0xffe478);
  c.line(448 + 10, 110, 448 + 14, 114, 0xffe478);

  // HUD 15: Reset Circular Arrow
  c.circle(480 + 16, 112, 12, 0x3b2824);
  c.border(480 + 10, 106, 12, 12, 0xffa65c, 2);
  c.rect(480 + 18, 103, 5, 5, 0xffe478);

  // =========================================================================
  // ROW 4 (y = 128): 8 Status Badges + 8 CRT Frame Rivets / Corner Badges
  // =========================================================================
  const drawBadge = (col, bg, ring) => {
    const ox = col * 32;
    c.circle(ox + 16, 144, 12, K);
    c.circle(ox + 16, 144, 10, ring);
    c.circle(ox + 16, 144, 8, bg);
  };
  // Status 0: Burn
  drawBadge(0, 0x471710, 0xff6e2b);
  c.circle(16, 146, 5, 0xff7b2e);
  c.circle(16, 143, 3, 0xffe870);
  // Status 1: Frost
  drawBadge(1, 0x122b45, 0x6be0ff);
  c.line(32 + 16, 138, 32 + 16, 150, 0xd8faff);
  c.line(32 + 10, 144, 32 + 22, 144, 0xd8faff);
  // Status 2: Frozen
  drawBadge(2, 0x1c4a6b, 0xbef5ff);
  c.rect(64 + 10, 138, 12, 12, 0x70deff);
  c.border(64 + 10, 138, 12, 12, 0xffffff, 2);
  // Status 3: Poison
  drawBadge(3, 0x163820, 0x68e868);
  c.circle(96 + 16, 146, 5, 0x58e068);
  c.circle(96 + 16, 141, 3, 0xa8ff9c);
  // Status 4: Root
  drawBadge(4, 0x26381c, 0x8cc752);
  c.line(128 + 10, 139, 128 + 22, 149, 0x7ef28d);
  c.line(128 + 22, 139, 128 + 10, 149, 0x7ef28d);
  // Status 5: Vulnerable
  drawBadge(5, 0x45121d, 0xf2485c);
  c.line(160 + 11, 139, 160 + 21, 149, 0xff8093);
  c.line(160 + 21, 139, 160 + 11, 149, 0xff8093);
  c.circle(160 + 16, 144, 3, 0xffe478);
  // Status 6: Phoenix Rebirth
  drawBadge(6, 0x471d10, 0xffe478);
  c.line(192 + 9, 142, 192 + 16, 147, 0xff8533);
  c.line(192 + 23, 142, 192 + 16, 147, 0xff8533);
  c.circle(192 + 16, 142, 3, 0xfff7b8);
  // Status 7: Stunned
  drawBadge(7, 0x332b12, 0xffe478);
  c.rect(224 + 11, 140, 3, 3, 0xffe870);
  c.rect(224 + 18, 144, 3, 3, 0xffe870);
  c.rect(224 + 12, 146, 2, 2, 0xffffff);

  // CRT Frame Corners (8..11): Gilded walnut + brass rivet corner brackets!
  const drawCrtCorner = (col, flipX, flipY) => {
    const ox = col * 32;
    c.rect(ox, 128, 32, 32, 0x47281b);
    c.border(ox, 128, 32, 32, 0x1b1010, 2);
    const bx = flipX ? 2 : 2;
    const by = flipY ? 130 : 130;
    c.rect(ox + (flipX ? 0 : 2), 128 + (flipY ? 20 : 2), 30, 10, 0xd6a244);
    c.rect(ox + (flipX ? 20 : 2), 128 + (flipY ? 0 : 2), 10, 30, 0xd6a244);
    c.rect(ox + (flipX ? 22 : 4), 128 + (flipY ? 22 : 4), 6, 6, 0xfae08e);
    const rx = ox + (flipX ? 24 : 7);
    const ry = 128 + (flipY ? 24 : 7);
    c.circle(rx, ry, 3, K);
    c.circle(rx, ry, 2, 0xffe885);
    void bx;
    void by;
  };
  drawCrtCorner(8, false, false);
  drawCrtCorner(9, true, false);
  drawCrtCorner(10, false, true);
  drawCrtCorner(11, true, true);

  // (12,4) Brass Rivet Plaque
  c.rect(384, 136, 32, 16, 0x5c3422);
  c.border(384, 136, 32, 16, 0xd6a244, 2);
  c.circle(384 + 6, 144, 2, 0xfae08e);
  c.circle(384 + 26, 144, 2, 0xfae08e);
  c.rect(384 + 11, 142, 10, 4, 0x9c6d28);

  // (13,4) CRT Power LED & Coin Slot
  c.rect(416 + 4, 132, 24, 24, 0x261712);
  c.border(416 + 4, 132, 24, 24, 0xd6a244, 2);
  c.circle(416 + 10, 140, 3, 0x58e878);
  c.rect(416 + 17, 137, 4, 12, 0x0b0810);
  c.rect(416 + 18, 138, 2, 10, 0xffb83d);

  // (14,4) Star-Tree Corner Medallion
  c.circle(448 + 16, 144, 13, 0xd6a244);
  c.circle(448 + 16, 144, 10, 0x13263d);
  c.circle(448 + 16, 144, 5, 0x5be2ff);
  c.rect(448 + 15, 137, 2, 14, 0xffe878);
  c.rect(448 + 9, 143, 14, 2, 0xffe878);

  // (15,4) HTTPS Allowlist Lock Badge
  c.circle(480 + 16, 144, 12, 0x1b4d38);
  c.border(480 + 12, 136, 8, 8, 0x9cffb8, 2);
  c.rect(480 + 10, 142, 12, 9, 0x58d878);
  c.rect(480 + 15, 145, 2, 4, 0x122b1e);

  // =========================================================================
  // ROW 5 (y = 160): 8 Card Art Emblems + 4 Direction Arrows + 4 Daily Luck Emblems
  // =========================================================================
  const drawCardArtBox = (col, bg, rim) => {
    const ox = col * 32;
    c.rect(ox + 2, 162, 28, 28, bg);
    c.border(ox + 2, 162, 28, 28, rim, 2);
  };
  // 0: Slash Strike
  drawCardArtBox(0, 0x3b1b1e, 0xff7b42);
  c.line(8, 184, 24, 168, 0xffe885);
  c.line(9, 184, 24, 169, 0xffffff);
  c.line(10, 185, 25, 170, 0xff6e2b);
  // 1: Frost Nova
  drawCardArtBox(1, 0x132b47, 0x6be0ff);
  c.circle(32 + 16, 176, 8, 0x4db8f0);
  c.line(32 + 16, 166, 32 + 16, 186, 0xe8fbff);
  c.line(32 + 6, 176, 32 + 26, 176, 0xe8fbff);
  // 2: Flame Meteor
  drawCardArtBox(2, 0x421712, 0xffa838);
  c.circle(64 + 16, 176, 8, 0xff5a26);
  c.circle(64 + 15, 175, 5, 0xffc83d);
  c.circle(64 + 14, 174, 2, 0xfff8c4);
  // 3: Shadow Strike
  drawCardArtBox(3, 0x221238, 0xc27bff);
  c.line(96 + 8, 184, 96 + 24, 168, 0xd485ff);
  c.line(96 + 24, 184, 96 + 8, 168, 0x994dff);
  c.circle(96 + 16, 176, 4, 0xf2d9ff);
  // 4: Briar Vine
  drawCardArtBox(4, 0x163824, 0x68e880);
  c.line(128 + 8, 184, 128 + 24, 168, 0x58d878);
  c.circle(128 + 12, 173, 4, 0x82f598);
  c.circle(128 + 20, 179, 4, 0x82f598);
  // 5: Rift Warp
  drawCardArtBox(5, 0x1b143b, 0x8f78ff);
  c.circle(160 + 16, 176, 9, 0x6e4dff);
  c.circle(160 + 16, 176, 5, 0x130d2b);
  c.circle(160 + 16, 176, 2, 0x62ecff);
  // 6: Aegis Guard
  drawCardArtBox(6, 0x1b2c47, 0xf2c85b);
  c.rect(192 + 10, 168, 12, 14, 0x4b94d9);
  c.border(192 + 10, 168, 12, 14, 0xffe478, 2);
  // 7: Phoenix Surge
  drawCardArtBox(7, 0x421810, 0xffe478);
  c.line(224 + 7, 174, 224 + 16, 182, 0xff7b2e);
  c.line(224 + 25, 174, 224 + 16, 182, 0xff7b2e);
  c.circle(224 + 16, 174, 4, 0xfff5a8);

  // Direction Arrows (cols 8..11: N, E, S, W)
  const drawDirArrow = (col, dir) => {
    const ox = col * 32;
    c.circle(ox + 16, 176, 12, 0x1d2b47);
    c.circle(ox + 16, 176, 10, 0x2d446e);
    const colArrow = 0xffe478;
    if (dir === 0) { // N
      c.line(ox + 16, 169, ox + 16, 183, colArrow);
      c.line(ox + 16, 169, ox + 10, 175, colArrow);
      c.line(ox + 16, 169, ox + 22, 175, colArrow);
    } else if (dir === 1) { // E
      c.line(ox + 9, 176, ox + 23, 176, colArrow);
      c.line(ox + 23, 176, ox + 17, 170, colArrow);
      c.line(ox + 23, 176, ox + 17, 182, colArrow);
    } else if (dir === 2) { // S
      c.line(ox + 16, 169, ox + 16, 183, colArrow);
      c.line(ox + 16, 183, ox + 10, 177, colArrow);
      c.line(ox + 16, 183, ox + 22, 177, colArrow);
    } else { // W
      c.line(ox + 9, 176, ox + 23, 176, colArrow);
      c.line(ox + 9, 176, ox + 15, 170, colArrow);
      c.line(ox + 9, 176, ox + 15, 182, colArrow);
    }
  };
  drawDirArrow(8, 0);
  drawDirArrow(9, 1);
  drawDirArrow(10, 2);
  drawDirArrow(11, 3);

  // Daily Luck Emblems (cols 12..15: Unlucky, Neutral, Lucky, VeryLucky)
  c.circle(384 + 16, 176, 12, K);
  c.circle(384 + 16, 176, 10, 0xd44c6a);
  c.circle(384 + 16, 176, 8, 0x2e1624);
  c.circle(384 + 16, 175, 5, 0xd9cdd4);
  c.set(384 + 14, 174, 0x1a0b12);
  c.set(384 + 18, 174, 0x1a0b12);

  c.circle(416 + 16, 176, 12, K);
  c.circle(416 + 16, 176, 10, 0x5c7294);
  c.circle(416 + 16, 176, 8, 0x1d2b42);
  c.line(416 + 10, 176, 416 + 22, 176, 0xb8d4f2);

  c.circle(448 + 16, 176, 12, K);
  c.circle(448 + 16, 176, 10, 0x58d878);
  c.circle(448 + 16, 176, 8, 0x183824);
  c.circle(448 + 13, 173, 3, 0x82f598);
  c.circle(448 + 19, 173, 3, 0x82f598);
  c.circle(448 + 13, 179, 3, 0x82f598);
  c.circle(448 + 19, 179, 3, 0x82f598);

  c.circle(480 + 16, 176, 12, K);
  c.circle(480 + 16, 176, 11, 0xffe478);
  c.circle(480 + 16, 176, 9, 0x361a4f);
  c.circle(480 + 16, 176, 5, 0xd46eff);
  c.rect(480 + 15, 169, 2, 14, 0xfff8c4);
  c.rect(480 + 9, 175, 14, 2, 0xfff8c4);

  // =========================================================================
  // ROWS 6-7 (y = 192..255): Four 64x64 Pixel Emblems + 16 32x32 Decals
  // =========================================================================
  // (0, 192, 64x64): Luminous Shattered Realms Tree (World Tree)
  c.rect(2, 194, 60, 60, 0x0e1a33);
  c.border(2, 194, 60, 60, 0xd6a244, 2);
  c.circle(32, 218, 20, 0x1a4263);
  c.rect(29, 224, 6, 22, 0x9c6d28);
  c.rect(31, 224, 2, 20, 0xffe478);
  c.line(29, 244, 18, 250, 0xd6a244);
  c.line(34, 244, 46, 250, 0xd6a244);
  c.circle(23, 219, 9, 0x58d878);
  c.circle(41, 219, 9, 0x5be2ff);
  c.circle(32, 210, 11, 0x8ef5ff);
  c.circle(32, 216, 6, 0xffe885);
  c.circle(32, 216, 3, 0xffffff);

  // (64, 192, 64x64): Star Colossus Boss Bust Portrait
  c.rect(66, 194, 60, 60, 0x1c102e);
  c.border(66, 194, 60, 60, 0xc75ce8, 2);
  c.rect(68, 196, 56, 56, 0x1a0e2e);
  for (let y = 0; y < 28; y++) {
    for (let x = 0; x < 28; x++) {
      const off = ((32 + y + 2) * c.width + (352 + x + 2)) * 4;
      const a = c.data[off + 3];
      if (a === 0) continue;
      const hex = (c.data[off] << 16) | (c.data[off + 1] << 8) | c.data[off + 2];
      c.rect(68 + x * 2, 196 + y * 2, 2, 2, hex, a);
    }
  }

  // (128, 192, 64x64): Saloon Arcade Marquee Crest
  c.rect(130, 194, 60, 60, 0x3b2016);
  c.border(130, 194, 60, 60, 0xf2c249, 3);
  c.rect(136, 200, 48, 48, 0x11203b);
  c.border(136, 200, 48, 48, 0x5be2ff, 2);
  c.circle(160, 224, 15, 0xd6a244);
  c.circle(160, 224, 12, 0x183259);
  c.circle(160, 224, 5, 0xffe885);

  // (192, 192, 64x64): 5-Element Alchemy Wheel
  c.rect(194, 194, 60, 60, 0x101c33);
  c.border(194, 194, 60, 60, 0x5be2ff, 2);
  const wheelColors = [0xff6e2b, 0x5be2ff, 0x58d878, 0xc27bff, 0xffe478];
  for (let i = 0; i < 5; i++) {
    const ang = -Math.PI / 2 + (i * 2 * Math.PI) / 5;
    const wx = Math.round(224 + Math.cos(ang) * 18);
    const wy = Math.round(224 + Math.sin(ang) * 18);
    const nextAng = -Math.PI / 2 + (((i + 2) % 5) * 2 * Math.PI) / 5;
    c.line(wx, wy, Math.round(224 + Math.cos(nextAng) * 18), Math.round(224 + Math.sin(nextAng) * 18), 0xd6a244);
    c.circle(wx, wy, 6, K);
    c.circle(wx, wy, 5, wheelColors[i]);
  }
  c.circle(224, 224, 4, 0xffffff);

  // Row 6 cols 8..12: 5 Hero Portrait Medallions with elemental rims!
  const heroRims = [0x5be2ff, 0xff7a3c, 0xb878ff, 0x58d878, 0xffe478];
  for (let h = 0; h < 5; h++) {
    const ox = (8 + h) * 32;
    c.rect(ox + 1, 193, 30, 30, 0x132038);
    c.border(ox + 1, 193, 30, 30, heroRims[h], 2);
    c.blit(c, h * 32 + 3, 34, 26, 26, ox + 3, 195, 1);
  }
  // (13,6) Saloon Frothy Root Beer Mug
  c.rect(416 + 9, 200, 12, 16, 0xd68c32);
  c.border(416 + 9, 200, 12, 16, 0x3b2016, 2);
  c.rect(416 + 8, 197, 14, 5, 0xfff8e6);
  c.border(416 + 21, 203, 5, 9, 0xd6a244, 2);
  // (14,6) Stardrop Saloon Emerald Junimo Silhouette
  c.circle(448 + 16, 210, 8, 0x5ce07a);
  c.rect(448 + 15, 199, 2, 4, 0x2e8f4e);
  c.rect(448 + 13, 208, 2, 2, K);
  c.rect(448 + 17, 208, 2, 2, K);
  // (15,6) Golden Arcade Joystick Icon
  c.rect(480 + 8, 215, 16, 5, 0x5c3422);
  c.rect(480 + 15, 206, 2, 9, 0xc8ced8);
  c.circle(480 + 16, 204, 4, 0xe84848);
  c.set(480 + 14, 202, 0xffb3b3);

  // Row 7 cols 8..15: 8 Distinct Stardew-Saloon Decals
  // (8,7) Golden Starfruit
  c.circle(256 + 16, 240, 9, 0xf0be3c);
  c.circle(256 + 16, 240, 6, 0xffe878);
  c.rect(256 + 15, 229, 2, 4, 0x58c44e);
  // (9,7) Brass Saloon Lantern
  c.rect(288 + 11, 232, 10, 14, 0xffe070);
  c.border(288 + 10, 231, 12, 16, 0xd6a244, 2);
  c.rect(288 + 14, 228, 4, 3, 0x9c6d28);
  // (10,7) Arcane Spell Tome
  c.rect(320 + 8, 231, 16, 18, 0x4b2a7a);
  c.border(320 + 8, 231, 16, 18, 0xd6a244, 2);
  c.rect(320 + 14, 236, 4, 8, 0x5be2ff);
  // (11,7) Saloon Gold Key
  c.circle(352 + 12, 240, 5, 0xf2c249);
  c.circle(352 + 12, 240, 2, 0x132038);
  c.rect(352 + 16, 239, 9, 3, 0xf2c249);
  c.rect(352 + 21, 242, 2, 3, 0xf2c249);
  // (12,7) Starlight Elixir
  c.rect(384 + 14, 230, 4, 4, 0xd6a244);
  c.circle(384 + 16, 242, 7, 0x3b86ff);
  c.circle(384 + 15, 241, 4, 0x7ae8ff);
  // (13,7) Crystal Spire
  for (let d = 0; d < 14; d++) {
    const w = Math.max(1, Math.floor((14 - Math.abs(d - 7)) * 0.6));
    c.rect(416 + 16 - w, 233 + d, w * 2, 1, d < 7 ? 0xd485ff : 0x7848b8);
  }
  // (14,7) Champion Ribbon
  c.circle(448 + 16, 237, 7, 0xe84855);
  c.circle(448 + 16, 237, 4, 0xffe478);
  c.rect(448 + 12, 243, 3, 7, 0xd93848);
  c.rect(448 + 17, 243, 3, 7, 0xd93848);
  // (15,7) World Tree Seed
  c.circle(480 + 16, 241, 7, 0x3d8f58);
  c.circle(480 + 16, 240, 4, 0x8ef5a8);
  c.rect(480 + 15, 231, 2, 4, 0xffe478);

  return c;
}

export function generateArcadeSheetPng() {
  const c = generateArcadeSheetCanvas();
  return encodePng(c.width, c.height, c.data);
}

export function getExpectedAssets() {
  return [
    { file: path.join(ASSETS_DIR, "arcade-cabinet.png"), width: 16, height: 32, buffer: generateCabinetPng() },
    { file: path.join(ASSETS_DIR, "icon.png"), width: 128, height: 128, buffer: generateIconPng() },
    { file: path.join(ASSETS_DIR, "sr-arcade-sheet.png"), width: 512, height: 256, buffer: generateArcadeSheetPng() },
  ];
}

function main() {
  const checkOnly = process.argv.includes("--check");
  const assets = getExpectedAssets();

  if (checkOnly) {
    let ok = true;
    for (const asset of assets) {
      if (!fs.existsSync(asset.file)) {
        console.error(`MISSING: ${path.relative(ROOT, asset.file)}`);
        ok = false;
        continue;
      }
      const current = fs.readFileSync(asset.file);
      if (!current.equals(asset.buffer)) {
        console.error(`MISMATCH: ${path.relative(ROOT, asset.file)} differs from deterministic generator output.`);
        ok = false;
      } else {
        console.log(`OK asset: ${path.relative(ROOT, asset.file)} (${asset.width}x${asset.height}, ${current.length} bytes)`);
      }
    }
    if (!ok) {
      process.exit(1);
    }
    return;
  }

  fs.mkdirSync(ASSETS_DIR, { recursive: true });
  for (const asset of assets) {
    fs.writeFileSync(asset.file, asset.buffer);
    console.log(`GENERATED: ${path.relative(ROOT, asset.file)} (${asset.width}x${asset.height}, ${asset.buffer.length} bytes)`);
  }
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  main();
}
