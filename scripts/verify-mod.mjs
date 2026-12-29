import crypto from "node:crypto";
import fs from "node:fs";
import path from "node:path";
import zlib from "node:zlib";
import { fileURLToPath } from "node:url";
import { crc32, getExpectedAssets } from "./gen-assets.mjs";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const ROOT = path.resolve(__dirname, "..");
const VERSION = "0.1.0";
const DIST_DIR = path.join(ROOT, "dist");
const BUNDLE_NAME = `sr-stardew-${VERSION}-source.zip`;

// Fixed DOS timestamp: 2026-01-01 00:00:00 (ensures byte-identical archives).
const FIXED_DOS_TIME = 0x0000;
const FIXED_DOS_DATE = ((2026 - 1980) << 9) | (1 << 5) | 1;

const errors = [];
function fail(msg) {
  errors.push(msg);
  console.error(`FAIL: ${msg}`);
}

function verifyPngIntegrity(buf, expectedW, expectedH, label) {
  const sig = Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]);
  if (buf.length < 33 || !buf.subarray(0, 8).equals(sig)) {
    fail(`${label}: invalid PNG signature.`);
    return;
  }
  let offset = 8;
  let sawIhdr = false;
  let sawIend = false;
  while (offset + 8 <= buf.length) {
    const length = buf.readUInt32BE(offset);
    const type = buf.subarray(offset + 4, offset + 8).toString("ascii");
    const dataStart = offset + 8;
    const dataEnd = dataStart + length;
    const crcEnd = dataEnd + 4;
    if (crcEnd > buf.length) {
      fail(`${label}: truncated PNG chunk '${type}'.`);
      return;
    }
    const storedCrc = buf.readUInt32BE(dataEnd);
    const calcCrc = crc32(buf.subarray(offset + 4, dataEnd));
    if (storedCrc !== calcCrc) {
      fail(`${label}: CRC mismatch in chunk '${type}'.`);
      return;
    }
    if (type === "IHDR") {
      sawIhdr = true;
      const w = buf.readUInt32BE(dataStart);
      const h = buf.readUInt32BE(dataStart + 4);
      if (w !== expectedW || h !== expectedH) {
        fail(`${label}: expected ${expectedW}x${expectedH}, got ${w}x${h}.`);
      }
    } else if (type === "IEND") {
      sawIend = true;
    }
    offset = crcEnd;
  }
  if (!sawIhdr || !sawIend) {
    fail(`${label}: missing IHDR or IEND chunk.`);
  }
}

function checkAssets() {
  const expected = getExpectedAssets();
  for (const asset of expected) {
    const rel = path.relative(ROOT, asset.file);
    if (!fs.existsSync(asset.file)) {
      fail(`Missing asset file: ${rel}`);
      continue;
    }
    const onDisk = fs.readFileSync(asset.file);
    verifyPngIntegrity(onDisk, asset.width, asset.height, rel);
    if (!onDisk.equals(asset.buffer)) {
      fail(`Asset ${rel} is not byte-identical to scripts/gen-assets.mjs output.`);
    }
  }
  return expected.length;
}

function checkManifest() {
  const manifestPath = path.join(ROOT, "mod", "SrStardew", "manifest.json");
  if (!fs.existsSync(manifestPath)) {
    fail("Missing mod/SrStardew/manifest.json.");
    return 0;
  }
  let manifest;
  try {
    manifest = JSON.parse(fs.readFileSync(manifestPath, "utf8"));
  } catch (err) {
    fail(`Invalid JSON in manifest.json: ${err.message}`);
    return 0;
  }

  const requiredStrings = [
    ["Name", null],
    ["Author", "Hoshivel"],
    ["Version", VERSION],
    ["Description", null],
    ["UniqueID", "Hoshivel.SrStardew"],
    ["EntryDll", "SrStardew.dll"],
    ["MinimumApiVersion", "4.0.0"],
  ];
  for (const [field, expected] of requiredStrings) {
    const val = manifest[field];
    if (typeof val !== "string" || val.trim().length === 0) {
      fail(`manifest.json field '${field}' must be a non-empty string.`);
    } else if (expected !== null && val !== expected) {
      fail(`manifest.json field '${field}' must equal '${expected}', got '${val}'.`);
    }
  }
  if (!Array.isArray(manifest.UpdateKeys) || !manifest.UpdateKeys.includes("GitHub:Hoshivel/sr-stardew")) {
    fail("manifest.json UpdateKeys must include 'GitHub:Hoshivel/sr-stardew'.");
  }
  return requiredStrings.length + 1;
}

function findDuplicateJsonKeys(text) {
  const seen = new Set();
  const duplicates = [];
  const keyRegex = /^\s*"((?:\\.|[^"\\])*)"\s*:/gm;
  let match;
  while ((match = keyRegex.exec(text)) !== null) {
    const key = JSON.parse(`"${match[1]}"`);
    if (seen.has(key)) duplicates.push(key);
    seen.add(key);
  }
  return duplicates;
}

function checkI18n() {
  const locales = ["default.json", "zh.json", "zh-TW.json", "ja.json"];
  const dir = path.join(ROOT, "mod", "SrStardew", "i18n");
  const maps = new Map();

  for (const file of locales) {
    const full = path.join(dir, file);
    if (!fs.existsSync(full)) {
      fail(`Missing i18n file: mod/SrStardew/i18n/${file}`);
      continue;
    }
    const raw = fs.readFileSync(full, "utf8");
    const dupes = findDuplicateJsonKeys(raw);
    if (dupes.length > 0) {
      fail(`Duplicate keys in i18n/${file}: ${dupes.join(", ")}`);
    }
    let parsed;
    try {
      parsed = JSON.parse(raw);
    } catch (err) {
      fail(`Invalid JSON in i18n/${file}: ${err.message}`);
      continue;
    }
    if (typeof parsed !== "object" || parsed === null || Array.isArray(parsed)) {
      fail(`i18n/${file} must be a JSON object.`);
      continue;
    }
    for (const [k, v] of Object.entries(parsed)) {
      if (typeof v !== "string" || v.trim().length === 0) {
        fail(`i18n/${file} key '${k}' must be a non-empty string.`);
      }
    }
    maps.set(file, new Set(Object.keys(parsed)));
  }

  const base = maps.get("default.json");
  if (!base) return 0;

  for (const [file, keys] of maps.entries()) {
    if (file === "default.json") continue;
    for (const k of base) {
      if (!keys.has(k)) fail(`i18n/${file} missing key '${k}'.`);
    }
    for (const k of keys) {
      if (!base.has(k)) fail(`i18n/${file} has extra key '${k}' not in default.json.`);
    }
  }
  return base.size;
}

function walkFiles(dir, out = []) {
  if (!fs.existsSync(dir)) return out;
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    if (["dist", "bin", "obj", "node_modules", ".git"].includes(entry.name)) continue;
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      walkFiles(full, out);
    } else if (entry.isFile()) {
      out.push(full);
    }
  }
  return out;
}

function checkSolutionBoundary() {
  const slnPath = path.join(ROOT, "SrStardew.sln");
  if (!fs.existsSync(slnPath)) {
    fail("Missing SrStardew.sln.");
    return;
  }
  const sln = fs.readFileSync(slnPath, "utf8");
  if (sln.includes("mod/SrStardew") || sln.includes("mod\\SrStardew")) {
    fail("SrStardew.sln must NOT include mod/SrStardew so CI builds without game DLLs.");
  }
  if (!sln.includes("SrStardew.Core.csproj") || !sln.includes("SrStardew.Core.Tests.csproj")) {
    fail("SrStardew.sln must include both SrStardew.Core.csproj and SrStardew.Core.Tests.csproj.");
  }
}

function stripCSharpComments(source) {
  let out = "";
  let i = 0;
  while (i < source.length) {
    const ch = source[i];
    const next = source[i + 1];

    // Verbatim string literal @"..." (preserving doubled quotes).
    if (ch === "@" && next === "\"") {
      out += "@\"";
      i += 2;
      while (i < source.length) {
        if (source[i] === "\"" && source[i + 1] === "\"") {
          out += "\"\"";
          i += 2;
        } else if (source[i] === "\"") {
          out += "\"";
          i++;
          break;
        } else {
          out += source[i++];
        }
      }
      continue;
    }

    // Standard string literal "...".
    if (ch === "\"") {
      out += "\"";
      i++;
      while (i < source.length) {
        if (source[i] === "\\" && i + 1 < source.length) {
          out += source[i] + source[i + 1];
          i += 2;
        } else if (source[i] === "\"") {
          out += "\"";
          i++;
          break;
        } else {
          out += source[i++];
        }
      }
      continue;
    }

    // Character literal '...'.
    if (ch === "'") {
      out += "'";
      i++;
      while (i < source.length) {
        if (source[i] === "\\" && i + 1 < source.length) {
          out += source[i] + source[i + 1];
          i += 2;
        } else if (source[i] === "'") {
          out += "'";
          i++;
          break;
        } else {
          out += source[i++];
        }
      }
      continue;
    }

    // Line comment //...
    if (ch === "/" && next === "/") {
      while (i < source.length && source[i] !== "\n") {
        i++;
      }
      continue;
    }

    // Block comment /*...*/
    if (ch === "/" && next === "*") {
      i += 2;
      while (i < source.length && !(source[i] === "*" && source[i + 1] === "/")) {
        if (source[i] === "\n") out += "\n";
        i++;
      }
      i += 2;
      continue;
    }

    out += ch;
    i++;
  }
  return out;
}

function findEnclosingBlockStart(code, pos) {
  let depth = 0;
  for (let i = pos - 1; i >= 0; i--) {
    if (code[i] === "}") {
      depth++;
    } else if (code[i] === "{") {
      if (depth === 0) {
        // Walk up one level if inside a nested try/if block so method-top guard is visible.
        depth = -1;
      } else if (depth === -1) {
        return i;
      } else {
        depth--;
      }
    }
  }
  return 0;
}

function checkCSharpUrlHygiene(allFiles) {
  const csFiles = allFiles.filter((f) => f.endsWith(".cs"));
  const httpPattern = new RegExp("ht" + "tp://", "i");
  const jsScheme = new RegExp("java" + "script:", "i");
  const fileScheme = new RegExp("fi" + "le://", "i");
  const processStartRegex = /\bProcess\s*\.\s*Start\b/g;

  for (const file of csFiles) {
    const rel = path.relative(ROOT, file).replace(/\\/g, "/");
    const isTest = rel.startsWith("tests/");
    const content = fs.readFileSync(file, "utf8");
    const codeOnly = stripCSharpComments(content);

    let match;
    processStartRegex.lastIndex = 0;
    while ((match = processStartRegex.exec(codeOnly)) !== null) {
      const idx = match.index;
      const scopeStart = findEnclosingBlockStart(codeOnly, idx);
      const preceding = codeOnly.slice(Math.max(scopeStart, idx - 600), idx);
      if (!/SrLinks\s*\.\s*IsAllowedUrl\s*\(/.test(preceding)) {
        fail(`${rel}: Process.Start at offset ${idx} must be guarded by SrLinks.IsAllowedUrl(...) in the same method.`);
      }
    }

    if (!isTest) {
      if (httpPattern.test(content)) fail(`${rel}: contains disallowed plaintext HTTP URL.`);
      if (jsScheme.test(content)) fail(`${rel}: contains disallowed script URL scheme.`);
      if (fileScheme.test(content)) fail(`${rel}: contains disallowed local file URL scheme.`);
    }
  }
  return csFiles.length;
}

function checkPublicRepoBoundaries(allFiles) {
  const textExts = new Set([".cs", ".csproj", ".sln", ".json", ".md", ".yml", ".yaml", ".mjs", ".toml", ".gitignore"]);
  const forbiddenTokens = [
    ["gh" + "p_", "GitHub classic token prefix"],
    ["github_" + "pat_", "GitHub fine-grained token prefix"],
    ["AK" + "IA", "AWS access key prefix"],
    ["BEGIN " + "RSA PRIVATE KEY", "RSA private key header"],
    ["BEGIN " + "OPENSSH PRIVATE KEY", "OpenSSH private key header"],
    ["/ho" + "me/", "local Linux absolute home path"],
    ["C:\\Us" + "ers\\", "local Windows user path"],
    ["work" + "space", "private hub repository name"],
    ["hoshi-" + "deploy", "private deploy repository name"],
    ["hoshi-" + "data", "private data repository name"],
    ["hoshi-" + "identity", "private identity repository name"],
    ["hoshi-" + "mail", "private mail repository name"],
    ["hoshi-" + "admin", "private admin repository name"],
    ["hoshi-" + "svc", "private service repository name"],
    ["hoshi-" + "platform-", "private platform repository prefix"],
    ["Shattered" + "Realms", "private main game repository identifier"],
  ];

  // Note: 'ShatteredRealms' check applies strictly to GitHub repo URLs / paths to avoid flagging product title.
  // Require all 4 octets for RFC1918 IPv4 addresses (avoids false hits like 10.0.1).
  const privateIpRegex = /\b(?:10(?:\.\d{1,3}){3}|192\.168\.\d{1,3}\.\d{1,3}|172\.(?:1[6-9]|2\d|3[01])\.\d{1,3}\.\d{1,3})\b/;

  let scanned = 0;
  for (const file of allFiles) {
    const ext = path.extname(file);
    if (!textExts.has(ext) && path.basename(file) !== ".gitignore") continue;
    const rel = path.relative(ROOT, file).replace(/\\/g, "/");
    if (rel === "scripts/verify-mod.mjs") continue;

    const text = fs.readFileSync(file, "utf8");
    scanned++;

    for (const [token, desc] of forbiddenTokens) {
      if (token === "ShatteredRealms") {
        if (text.includes("Hoshivel/" + token) || text.includes("/" + token + "/")) {
          fail(`${rel}: contains ${desc}.`);
        }
      } else if (text.includes(token)) {
        fail(`${rel}: contains ${desc}.`);
      }
    }

    if (privateIpRegex.test(text)) {
      fail(`${rel}: contains private RFC1918 IP address.`);
    }
  }
  return scanned;
}

function buildZipBuffer(entries) {
  const normalized = entries
    .map((entry) => ({
      path: entry.path.replace(/\\/g, "/").replace(/^\/+/, ""),
      data: Buffer.isBuffer(entry.data) ? entry.data : Buffer.from(entry.data, "utf8"),
    }))
    .sort((a, b) => (a.path < b.path ? -1 : a.path > b.path ? 1 : 0));

  const seen = new Set();
  const localParts = [];
  const centralParts = [];
  let offset = 0;

  for (const entry of normalized) {
    const segments = entry.path.split("/");
    if (entry.path.length === 0 || segments.some((seg) => seg === ".." || seg === ".")) {
      throw new Error(`Unsafe ZIP entry path: ${entry.path}`);
    }
    if (seen.has(entry.path)) {
      throw new Error(`Duplicate ZIP entry: ${entry.path}`);
    }
    seen.add(entry.path);

    const nameBuf = Buffer.from(entry.path, "utf8");
    const raw = entry.data;
    const checksum = crc32(raw);
    const deflated = zlib.deflateRawSync(raw, { level: 9 });
    const useDeflate = deflated.length < raw.length;
    const method = useDeflate ? 8 : 0;
    const payload = useDeflate ? deflated : raw;

    const lfh = Buffer.alloc(30);
    lfh.writeUInt32LE(0x04034b50, 0);
    lfh.writeUInt16LE(20, 4);
    lfh.writeUInt16LE(0x0800, 6);
    lfh.writeUInt16LE(method, 8);
    lfh.writeUInt16LE(FIXED_DOS_TIME, 10);
    lfh.writeUInt16LE(FIXED_DOS_DATE, 12);
    lfh.writeUInt32LE(checksum, 14);
    lfh.writeUInt32LE(payload.length, 18);
    lfh.writeUInt32LE(raw.length, 22);
    lfh.writeUInt16LE(nameBuf.length, 26);
    lfh.writeUInt16LE(0, 28);
    localParts.push(lfh, nameBuf, payload);

    const cdh = Buffer.alloc(46);
    cdh.writeUInt32LE(0x02014b50, 0);
    cdh.writeUInt16LE(0x0314, 4);
    cdh.writeUInt16LE(20, 6);
    cdh.writeUInt16LE(0x0800, 8);
    cdh.writeUInt16LE(method, 10);
    cdh.writeUInt16LE(FIXED_DOS_TIME, 12);
    cdh.writeUInt16LE(FIXED_DOS_DATE, 14);
    cdh.writeUInt32LE(checksum, 16);
    cdh.writeUInt32LE(payload.length, 20);
    cdh.writeUInt32LE(raw.length, 24);
    cdh.writeUInt16LE(nameBuf.length, 28);
    cdh.writeUInt16LE(0, 30);
    cdh.writeUInt16LE(0, 32);
    cdh.writeUInt16LE(0, 34);
    cdh.writeUInt16LE(0, 36);
    cdh.writeUInt32LE((0o100644 << 16) >>> 0, 38);
    cdh.writeUInt32LE(offset, 42);
    centralParts.push(cdh, nameBuf);

    offset += lfh.length + nameBuf.length + payload.length;
  }

  const centralDir = Buffer.concat(centralParts);
  const eocd = Buffer.alloc(22);
  eocd.writeUInt32LE(0x06054b50, 0);
  eocd.writeUInt16LE(0, 4);
  eocd.writeUInt16LE(0, 6);
  eocd.writeUInt16LE(normalized.length, 8);
  eocd.writeUInt16LE(normalized.length, 10);
  eocd.writeUInt32LE(centralDir.length, 12);
  eocd.writeUInt32LE(offset, 16);
  eocd.writeUInt16LE(0, 20);

  return Buffer.concat([...localParts, centralDir, eocd]);
}

function verifyZipRoundTrip(buf) {
  let eocdOffset = -1;
  const minOffset = Math.max(0, buf.length - 65557);
  for (let i = buf.length - 22; i >= minOffset; i--) {
    if (buf.readUInt32LE(i) === 0x06054b50) {
      eocdOffset = i;
      break;
    }
  }
  if (eocdOffset < 0) {
    fail("Generated ZIP is missing EOCD record.");
    return 0;
  }
  const entryCount = buf.readUInt16LE(eocdOffset + 10);
  let cdOffset = buf.readUInt32LE(eocdOffset + 16);
  for (let i = 0; i < entryCount; i++) {
    if (buf.readUInt32LE(cdOffset) !== 0x02014b50) {
      fail(`Generated ZIP has corrupt CD header at entry ${i}.`);
      return i;
    }
    const method = buf.readUInt16LE(cdOffset + 10);
    const expectedCrc = buf.readUInt32LE(cdOffset + 16);
    const compSize = buf.readUInt32LE(cdOffset + 20);
    const nameLen = buf.readUInt16LE(cdOffset + 28);
    const extraLen = buf.readUInt16LE(cdOffset + 30);
    const commentLen = buf.readUInt16LE(cdOffset + 32);
    const lfhOffset = buf.readUInt32LE(cdOffset + 42);
    const entryName = buf.subarray(cdOffset + 46, cdOffset + 46 + nameLen).toString("utf8");

    const lfhNameLen = buf.readUInt16LE(lfhOffset + 26);
    const lfhExtraLen = buf.readUInt16LE(lfhOffset + 28);
    const dataStart = lfhOffset + 30 + lfhNameLen + lfhExtraLen;
    const compData = buf.subarray(dataStart, dataStart + compSize);
    const raw = method === 8 ? zlib.inflateRawSync(compData) : compData;
    if (crc32(raw) !== expectedCrc) {
      fail(`Generated ZIP CRC mismatch for '${entryName}'.`);
    }
    cdOffset += 46 + nameLen + extraLen + commentLen;
  }
  return entryCount;
}

function packageSourceBundle() {
  const includeRoots = ["LICENSE", "README.md", "SrStardew.sln", "src", "tests", "mod", "docs"];
  const entries = [];
  for (const item of includeRoots) {
    const full = path.join(ROOT, item);
    if (!fs.existsSync(full)) {
      fail(`Missing bundle root path: ${item}`);
      continue;
    }
    const stat = fs.statSync(full);
    if (stat.isFile()) {
      entries.push({ path: item, data: fs.readFileSync(full) });
    } else if (stat.isDirectory()) {
      for (const file of walkFiles(full)) {
        const lower = file.toLowerCase();
        if (lower.endsWith(".user") || lower.endsWith(".log")) {
          continue;
        }
        if ([".dll", ".exe", ".pdb", ".so", ".dylib"].some((ext) => lower.endsWith(ext))) {
          fail(`Forbidden binary found in source tree: ${path.relative(ROOT, file)}`);
          continue;
        }
        entries.push({
          path: path.relative(ROOT, file).replace(/\\/g, "/"),
          data: fs.readFileSync(file),
        });
      }
    }
  }

  const zipBuf = buildZipBuffer(entries);
  const verifiedCount = verifyZipRoundTrip(zipBuf);
  const sha256 = crypto.createHash("sha256").update(zipBuf).digest("hex");

  fs.mkdirSync(DIST_DIR, { recursive: true });
  fs.writeFileSync(path.join(DIST_DIR, BUNDLE_NAME), zipBuf);
  fs.writeFileSync(path.join(DIST_DIR, "SHA256SUMS.txt"), `${sha256}  ${BUNDLE_NAME}\n`, "utf8");

  return { entryCount: verifiedCount, bytes: zipBuf.length, sha256 };
}

function main() {
  const allFiles = walkFiles(ROOT);
  const assetCount = checkAssets();
  const manifestFields = checkManifest();
  const i18nKeys = checkI18n();
  checkSolutionBoundary();
  const csCount = checkCSharpUrlHygiene(allFiles);
  const scannedCount = checkPublicRepoBoundaries(allFiles);

  if (errors.length > 0) {
    console.error(`\nVerification FAILED with ${errors.length} error(s).`);
    process.exit(1);
  }

  const bundle = packageSourceBundle();
  if (errors.length > 0) {
    console.error(`\nPackaging FAILED with ${errors.length} error(s).`);
    process.exit(1);
  }

  console.log("VERIFICATION PASSED");
  console.log(`- Assets verified: ${assetCount}`);
  console.log(`- Manifest fields verified: ${manifestFields}`);
  console.log(`- i18n keys verified (4 locales exact parity): ${i18nKeys}`);
  console.log(`- C# files URL-hygiene checked: ${csCount}`);
  console.log(`- Files boundary-scanned: ${scannedCount}`);
  console.log(`- Bundle: dist/${BUNDLE_NAME} (${bundle.entryCount} entries, ${bundle.bytes} bytes)`);
  console.log(`- SHA-256: ${bundle.sha256}`);
}

main();
