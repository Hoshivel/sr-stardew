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

function encodePng(width, height, rgba) {
  const signature = Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]);
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(width, 0);
  ihdr.writeUInt32BE(height, 4);
  ihdr[8] = 8; // Bit depth
  ihdr[9] = 6; // RGBA
  ihdr[10] = 0; // Compression
  ihdr[11] = 0; // Filter
  ihdr[12] = 0; // Interlace

  const stride = width * 4;
  const raw = Buffer.alloc((stride + 1) * height);
  for (let y = 0; y < height; y++) {
    const rowStart = y * (stride + 1);
    raw[rowStart] = 0; // Filter type: None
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

function createCanvas(width, height) {
  const data = Buffer.alloc(width * height * 4, 0);
  const set = (x, y, hex, alpha = 255) => {
    const ix = Math.floor(x);
    const iy = Math.floor(y);
    if (ix < 0 || ix >= width || iy < 0 || iy >= height) return;
    const offset = (iy * width + ix) * 4;
    data[offset] = (hex >>> 16) & 0xff;
    data[offset + 1] = (hex >>> 8) & 0xff;
    data[offset + 2] = hex & 0xff;
    data[offset + 3] = alpha;
  };
  const rect = (x, y, w, h, hex, alpha = 255) => {
    for (let dy = 0; dy < h; dy++) {
      for (let dx = 0; dx < w; dx++) {
        set(x + dx, y + dy, hex, alpha);
      }
    }
  };
  return { width, height, data, set, rect };
}

/**
 * Generates the 16x32 Stardrop Saloon third arcade cabinet sprite.
 */
export function generateCabinetPng() {
  const c = createCanvas(16, 32);

  // Palette inspired by warm Stardrop Saloon walnut wood, brass trim, and glowing CRT phosphor.
  const OUTLINE = 0x1b1210;
  const WOOD_DARK = 0x3b2218;
  const WOOD_MID = 0x5c3624;
  const WOOD_LIGHT = 0x7c4b32;
  const BRASS = 0xd6a64c;
  const BRASS_HI = 0xf4cf76;
  const MARQUEE_BG = 0x16243d;
  const CRT_BG = 0x0d172c;
  const CRT_GLOW = 0x173154;
  const CYAN = 0x55d8ff;
  const FLAME = 0xff7b3d;
  const VINE = 0x5cd675;
  const RIFT = 0xc27bff;
  const GOLD = 0xffe27a;
  const RED = 0xe84848;
  const SHADOW = 0x0d090c;

  // Ground shadow.
  c.rect(2, 30, 12, 2, SHADOW, 110);

  // Outer silhouette & wooden frame.
  c.rect(1, 2, 14, 28, OUTLINE);
  c.rect(2, 1, 12, 29, OUTLINE);
  c.rect(2, 2, 12, 27, WOOD_MID);
  c.rect(2, 2, 1, 27, WOOD_LIGHT);
  c.rect(13, 2, 1, 27, WOOD_DARK);

  // Top marquee header with brass trim and cyan/gold pixels.
  c.rect(2, 2, 12, 5, BRASS);
  c.rect(3, 3, 10, 3, MARQUEE_BG);
  c.set(4, 4, CYAN);
  c.set(5, 4, CYAN);
  c.set(7, 3, GOLD);
  c.set(8, 3, GOLD);
  c.set(7, 4, BRASS_HI);
  c.set(8, 4, GOLD);
  c.set(10, 4, CYAN);
  c.set(11, 4, CYAN);

  // CRT monitor bezel and deep indigo screen.
  c.rect(2, 7, 12, 10, WOOD_DARK);
  c.rect(3, 8, 10, 8, CRT_BG);
  c.rect(4, 9, 8, 6, CRT_GLOW);

  // Tiny Shattered Astrolabe diamond emblem inside the CRT screen.
  c.set(7, 9, CYAN);
  c.set(8, 9, CYAN);
  c.set(6, 10, FLAME);
  c.set(7, 10, FLAME);
  c.set(8, 10, CYAN);
  c.set(9, 10, CYAN);
  c.set(5, 11, FLAME);
  c.set(6, 11, GOLD);
  c.set(7, 11, GOLD);
  c.set(8, 11, GOLD);
  c.set(9, 11, CYAN);
  c.set(10, 11, CYAN);
  c.set(6, 12, VINE);
  c.set(7, 12, VINE);
  c.set(8, 12, RIFT);
  c.set(9, 12, RIFT);
  c.set(7, 13, VINE);
  c.set(8, 13, RIFT);
  c.set(4, 14, CYAN, 150);
  c.set(11, 14, CYAN, 150);

  // Subtle CRT reflection pixel.
  c.set(4, 9, 0xe8f8ff, 210);
  c.set(5, 9, 0xe8f8ff, 120);

  // Brass control deck divider.
  c.rect(1, 17, 14, 3, OUTLINE);
  c.rect(2, 17, 12, 1, BRASS_HI);
  c.rect(2, 18, 12, 2, WOOD_LIGHT);

  // Joystick and two glowing arcade buttons.
  c.set(5, 16, RED);
  c.set(4, 16, 0xff8c8c);
  c.set(5, 17, 0xb8bcc8);
  c.set(5, 18, OUTLINE);
  c.set(9, 18, CYAN);
  c.set(11, 18, GOLD);

  // Front lower cabinet panel with recessed trim and coin door.
  c.rect(2, 20, 12, 1, BRASS);
  c.rect(3, 22, 10, 6, WOOD_DARK);
  c.rect(4, 23, 8, 4, 0x261712);

  // Coin door and glowing amber return slot.
  c.rect(6, 23, 4, 4, BRASS);
  c.rect(7, 24, 2, 1, GOLD);
  c.rect(7, 26, 2, 1, OUTLINE);

  // Cabinet feet.
  c.rect(2, 29, 3, 1, OUTLINE);
  c.rect(11, 29, 3, 1, OUTLINE);

  return encodePng(c.width, c.height, c.data);
}

/**
 * Generates the 64x64 Shattered Astrolabe emblem icon.
 */
export function generateIconPng() {
  const c = createCanvas(64, 64);

  const OUTLINE = 0x181014;
  const BEZEL_WOOD = 0x5c3624;
  const BEZEL_BRASS = 0xd6a64c;
  const BEZEL_HI = 0xf8d984;
  const BG_DARK = 0x0d152a;
  const BG_MID = 0x152544;
  const CYAN = 0x52dcff;
  const FLAME = 0xff7b3d;
  const VINE = 0x5cd675;
  const RIFT = 0xb978ff;
  const GOLD = 0xffe484;
  const WHITE = 0xf6fbff;

  // Rounded outer frame.
  for (let y = 0; y < 64; y++) {
    for (let x = 0; x < 64; x++) {
      const dx = Math.max(0, 6 - x, x - 57);
      const dy = Math.max(0, 6 - y, y - 57);
      const dist = Math.hypot(dx, dy);
      if (dist > 6.2) continue;

      if (dist > 4.9) {
        c.set(x, y, OUTLINE);
      } else if (x < 3 || y < 3 || x > 60 || y > 60) {
        c.set(x, y, BEZEL_WOOD);
      } else if (x < 6 || y < 6 || x > 57 || y > 57) {
        c.set(x, y, x + y < 64 ? BEZEL_HI : BEZEL_BRASS);
      } else if (x < 8 || y < 8 || x > 55 || y > 55) {
        c.set(x, y, OUTLINE);
      } else {
        const radial = Math.hypot(x - 31.5, y - 31.5);
        c.set(x, y, radial < 20 ? BG_MID : BG_DARK);
      }
    }
  }

  // Subtle CRT scanlines inside the screen.
  for (let y = 10; y < 54; y += 4) {
    for (let x = 8; x < 56; x++) {
      const offset = (y * 64 + x) * 4;
      c.data[offset] = Math.floor(c.data[offset] * 0.86);
      c.data[offset + 1] = Math.floor(c.data[offset + 1] * 0.86);
      c.data[offset + 2] = Math.floor(c.data[offset + 2] * 0.86);
    }
  }

  // Astrolabe brass ring.
  for (let y = 8; y < 56; y++) {
    for (let x = 8; x < 56; x++) {
      const d = Math.hypot(x - 31.5, y - 31.5);
      if (d >= 17.6 && d <= 19.6) {
        c.set(x, y, BEZEL_BRASS);
      } else if (d >= 17.0 && d < 17.6) {
        c.set(x, y, OUTLINE);
      }
    }
  }

  // 4-quadrant elemental diamond emblem (Flame / Frost / Vine / Rift).
  for (let y = 14; y < 50; y++) {
    for (let x = 14; x < 50; x++) {
      const lx = x - 31.5;
      const ly = y - 31.5;
      const manhattan = Math.abs(lx) + Math.abs(ly);
      if (manhattan > 15.5) continue;

      if (manhattan > 13.6) {
        c.set(x, y, GOLD);
      } else if (Math.abs(lx) < 1.2 || Math.abs(ly) < 1.2) {
        c.set(x, y, BG_DARK);
      } else if (lx < 0 && ly < 0) {
        c.set(x, y, manhattan < 8 ? 0xffb36b : FLAME);
      } else if (lx > 0 && ly < 0) {
        c.set(x, y, manhattan < 8 ? 0xaef0ff : CYAN);
      } else if (lx < 0 && ly > 0) {
        c.set(x, y, manhattan < 8 ? 0xa8f2b2 : VINE);
      } else {
        c.set(x, y, manhattan < 8 ? 0xe0baff : RIFT);
      }
    }
  }

  // Golden star core in the center.
  for (let y = 26; y <= 37; y++) {
    for (let x = 26; x <= 37; x++) {
      const lx = Math.abs(x - 31.5);
      const ly = Math.abs(y - 31.5);
      if (lx + ly <= 4.5 || (lx <= 1.2 && ly <= 5.5) || (ly <= 1.2 && lx <= 5.5)) {
        c.set(x, y, lx + ly <= 1.8 ? WHITE : GOLD);
      }
    }
  }

  // Corner starlight glints.
  const glints = [
    [13, 13],
    [50, 14],
    [14, 50],
    [50, 49],
  ];
  for (const [gx, gy] of glints) {
    c.set(gx, gy, GOLD);
    c.set(gx - 1, gy, CYAN, 150);
    c.set(gx + 1, gy, CYAN, 150);
    c.set(gx, gy - 1, CYAN, 150);
    c.set(gx, gy + 1, CYAN, 150);
  }

  return encodePng(c.width, c.height, c.data);
}

export function getExpectedAssets() {
  return [
    { file: path.join(ASSETS_DIR, "arcade-cabinet.png"), width: 16, height: 32, buffer: generateCabinetPng() },
    { file: path.join(ASSETS_DIR, "icon.png"), width: 64, height: 64, buffer: generateIconPng() },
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
