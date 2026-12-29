# Nexus Mods & ModDrop 上架素材包（v0.1.0）

本文件整理 `Hoshivel/sr-stardew`（**Shattered Realms Arcade / 碎界星盤**）上架至 Nexus Mods 與 ModDrop 時所需的文案、標籤、權限說明、安裝與本機編譯步驟，以及實機驗收清單。

> **誠實狀態聲明：** 目前 `SrStardew.Core`（.NET 8，相容 `net6.0` API，零外部相依）已完成建置與單元測試；`mod/SrStardew` 的清單、四語系鍵值一致性、像素資源完整性、外部連結白名單與公開邊界已通過自動化檢查。**使用本機 Stardew Valley 1.6 + SMAPI 4.x 遊戲 DLL 實編譯 `SrStardew.dll` 與遊戲內實機啟動試玩尚未執行（待驗收）。**

---

## 1. 基本欄位

- **Mod 名稱**：`Shattered Realms Arcade (碎界星盤)`
- **UniqueID**：`Hoshivel.SrStardew`
- **版本**：`0.1.0`
- **最低 SMAPI 版本**：`4.0.0`（Stardew Valley `1.6+`）
- **授權**：`Apache-2.0`
- **短摘要（Short Description，英文）**：
  `Adds a 3rd arcade cabinet (Shattered Astrolabe 6x6 elemental chain game) to the Stardrop Saloon with F8 hotkey, Daily Luck seeding, 6 puzzles, and Endless Relic Draft.`
- **短摘要（正體中文）**：
  `在星之果實餐吧新增第三台街機「碎界星盤」（6×6 元素連鎖小遊戲），支援 F8 熱鍵、每日運氣種子、6 道謎題與無盡遺物草案。`
- **建議標籤（Tags）**：`Arcade`, `Minigame`, `Puzzle`, `Roguelite`, `Saloon`, `Utility`, `Generic Mod Config Menu`, `Chinese`, `Japanese`, `English`, `Open Source`

---

## 2. 完整介紹文案（Markdown / 可直接改寫為 Nexus BBCode）

```markdown
### Shattered Realms Arcade (碎界星盤) v0.1.0

Drop a third glowing arcade cabinet into the Stardrop Saloon — **Shattered Astrolabe** — a compact, deterministic **6×6 elemental chain tactics** minigame inspired by Shattered Realms. Press **F8** anywhere (or interact with the cabinet inside the Saloon) to play!

#### Features
- **5 Runes**: Flame (`FLM`), Frost (`FRS`), Wall (`WAL`), Vine (`VIN`), and Rift (`RFT` directional push).
- **6 Elemental Reactions**: Wildfire Spread, Vine Detonation, Frost Shatter, Steam Cloud, Rift Chasm Kill, and Rift Wall Slam.
- **6 Handcrafted Puzzles (1–2 Moves)**: Each teaches one core reaction and tracks 1–3 star mastery.
- **Endless Saloon Arcade**: Wave progression, Action Points, and a 3-pick-1 **Relic Draft** (`Wildfire Boost`, `Permafrost Shatter`, `Swift Action`, `Deep Knockback`, `Lucky Star`, `Bonus Shard`).
- **Daily Luck Seeding**: Stardew's daily luck gently seeds Endless boards and adjusts bonus shard odds (never alters puzzle solvability).
- **CRT 3-Tab Arcade UI**: Play tab, Element Codex tab, and About & Links tab (with confirmation dialog and strict HTTPS allowlist).
- **GMCM Support & 4 Locales**: Optional Generic Mod Config Menu integration plus English (`default.json`), Simplified Chinese (`zh.json`), Traditional Chinese (`zh-TW.json`), and Japanese (`ja.json`).
- **Local High Scores**: Top 5 Endless leaderboard and puzzle stars saved safely via SMAPI save data (with global fallback on title screen / multiplayer farmhands).

#### Permissions & Source
- **License**: Apache-2.0
- **Source Code**: https://github.com/Hoshivel/sr-stardew
- **No Game Binaries Included**: Release archives are source-only and never redistribute copyrighted Stardew Valley or SMAPI assemblies.
```

---

## 3. 安裝與本機編譯說明

目前 GitHub Release 隨附的 `sr-stardew-0.1.0-source.zip` 為**純原始碼封裝**，不包含已編譯的 `SrStardew.dll`（亦不隨附任何遊戲／SMAPI 二進位檔）。

### 使用者／測試者本機編譯步驟

1. 確認已安裝 **Stardew Valley 1.6** 與 **SMAPI 4.0.0+**，以及 **.NET SDK**（可編譯 `net6.0` 目標）。
2. 解壓原始碼後執行：
   ```sh
   dotnet build mod/SrStardew/SrStardew.csproj -c Release
   ```
   若系統無法自動偵測遊戲安裝路徑，請補上 `-p:GamePath="/path/to/Stardew Valley"`。
3. 編譯完成後，`Pathoschild.Stardew.ModBuildConfig` 會自動部署至遊戲 `Mods/SrStardew/`（包含 `SrStardew.dll`、`manifest.json`、`assets/` 與 `i18n/`）。
4. 啟動 SMAPI 進入遊戲即可使用 `F8` 開啟，或前往星之果實餐吧（Saloon）互動。

---

## 4. 實機驗收清單（待驗收）

- [ ] 使用本機 Stardew Valley 1.6 + SMAPI 4.x 實編譯 `mod/SrStardew/SrStardew.csproj -c Release` 零錯誤。
- [ ] SMAPI 載入日誌無錯誤／警告，且 `Hoshivel.SrStardew` 正常註冊。
- [ ] 核對星之果實餐吧原版地圖的第三台街機座標（預設 `SaloonTileX = 37`、`SaloonTileY = 17`），確認無遮擋或與原版物件重疊；若有偏移請調整預設值或 GMCM 說明。
- [ ] **已知 v0.1.0 限制**：目前透過 SMAPI `Display.RenderedWorld`（`SpriteSortMode.Deferred`）繪製機台，尚未與正南方玩家／NPC 進行 Y 軸前後排序，也未加入地圖碰撞格；確認座標後列入後續版本改善。
- [ ] 驗證幸運日（`dailyLuck > 0.02`）機台上方金色星光閃爍顯示正常。
- [ ] 驗證右鍵點擊機台（含底座與上方 `Y - 1`）與 `F8` 熱鍵（遊戲內／標題畫面）皆可正確開啟 `ShatteredArcadeMenu`。
- [ ] 驗證 6 道謎題、無盡模式 3 選 1 遺物草案、音效開關與存檔高分重啟保留。
- [ ] 驗證 GMCM 選項介面與四語系（`default`／`zh`／`zh-TW`／`ja`）字體排版無溢出或裁切。
- [ ] 驗證「關於與導航」分頁的確認視窗與外部連結開啟行為。
