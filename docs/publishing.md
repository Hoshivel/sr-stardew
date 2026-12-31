# Nexus Mods & ModDrop 上架素材包（v1.0.0）

本文件整理 `Hoshivel/sr-stardew`（**Shattered Realms Arcade / 碎界星盤**）v1.0.0 上架至 Nexus Mods 與 ModDrop 時所需的文案、標籤、權限說明、安裝與本機編譯步驟，以及實機驗收清單。

> **誠實狀態聲明：** 目前 `SrStardew.Core`（.NET 8 測試、嚴格相容 `net6.0` API、零外部相依）已完成建置與完整 xUnit 測試（含 8 關試煉窮舉 DFS 反逃課驗證與 5 英雄遠征全流程）；`mod/SrStardew` 的清單、四語系鍵值與 `{{token}}` 對齊、三份像素資源完整性、URL 白名單、公開邊界與雙重確定性封裝均已通過自動化檢查。**使用本機 Stardew Valley 1.6 + SMAPI 4.x 遊戲 DLL 實編譯 `SrStardew.dll` 與遊戲內實機啟動試玩尚未執行（待驗收）。**

---

## 1. 基本欄位

- **Mod 名稱**：`Shattered Realms Arcade (碎界星盤)`
- **UniqueID**：`Hoshivel.SrStardew`
- **版本**：`1.0.0`
- **最低 SMAPI 版本**：`4.0.0`（Stardew Valley `1.6+`）
- **授權**：`Apache-2.0`
- **短摘要（Short Description，英文）**：
  `Adds a 3rd interactive gilded CRT arcade cabinet to the Stardrop Saloon featuring a 5-Hero Tactical Expedition (24 upgradeable cards, 12 relics, 10-node Shattered Realms Tree & Star Colossus Boss), 8 Par-scored Alchemy Trials (24 stars), and 4-Season Daily-Luck Endless Leaderboard.`
- **短摘要（正體中文）**：
  `在星之果實餐吧新增第三台互動街機「碎界星盤 v1.0」，收錄五英雄戰術遠征（24 卡、12 遺物、碎界樹 10 節點與星辰巨像首領）、8 關 24 星元素煉金試煉、四季與每日運氣同步無盡高分榜。`
- **建議標籤（Tags）**：`Arcade`, `Minigame`, `Tactics`, `Puzzle`, `Roguelite`, `Saloon`, `Utility`, `Generic Mod Config Menu`, `Chinese`, `Japanese`, `English`, `Open Source`

---

## 2. 完整介紹文案（Markdown / 可直接改寫為 Nexus BBCode）

```markdown
### Shattered Realms Arcade (碎界星盤) v1.0.0

Step up to the third gilded walnut & brass CRT cabinet in the Stardrop Saloon — **Shattered Astrolabe** — a full Junimo Kart / Prairie King–caliber tactical roguelite & elemental puzzle arcade built natively for Stardew Valley 1.6 / SMAPI 4.x. Interact with the Saloon cabinet or press **F8** anywhere!

#### Three Complete Arcade Modes
- **Mode 1 — Starpath Breakthrough 1.0 (5-Hero Tactical Expedition)**:
  Draft 3 of 5 Shattered Realms Heroes (**Hakuto**, **Chiyan**, **Shadow**, **Aoiro**, **Cinder**) and climb the 10-node branching **Shattered Realms Tree** constellation to vanquish the two-phase **Star Colossus** Boss! Features manual movement, **High-Ground (+25% / +35% Fall)**, **0..100% Hero Ultimates**, full status suite (Burn, Frost, 3-stack Freeze + Shatter, Poison, Root, Vulnerable, Phoenix Rebirth), **24 upgradeable cards**, **12 relics**, and 6 Stardew-crossover enemies.
- **Mode 2 — 8 Elemental Alchemy Trials (24/24 Stars)**:
  8 handcrafted deterministic Par-scored puzzles covering all 6 elemental reactions with **Undo (Z)** and **Reset (R)**, mathematically verified via exhaustive DFS to have zero sub-par shortcuts.
- **Mode 3 — Endless Saloon Leaderboard & Gus's Champion Trophy**:
  Seeded by Stardew's live **Season** (`Spring`/`Summer`/`Fall`/`Winter`) and clamped **Daily Luck**, featuring 12-Relic Drafts, Top-5 leaderboard, Star Tokens, and Gus's Saloon Champion trophy milestones (100% farm-balance safe).

#### Technical Polish
- **Bespoke Hand-Crafted Pixel Art**: Custom `512x256` CRT arcade spritesheet (`assets/sr-arcade-sheet.png`), `16x32` two-tile Saloon cabinet (`Front` + `Buildings` layers with native tile collision & Y-sorting via `Maps/Saloon` edit), and `128x128` icon.
- **Full Controls & Persistence**: Mouse, keyboard (`WASD`/Arrows, `1-5`, `Space`/`Enter`, `U`, `T`, `Q`/`E`, `Z`, `R`, `Tab`, `Esc`), and full Stardew gamepad support; split-screen safe `PerScreen` persistence with automatic v0.1.0 save migration.
- **GMCM & 4 Locales**: English (`default.json`), Traditional Chinese (`zh-TW.json`), Simplified Chinese (`zh.json`), and Japanese (`ja.json`) with 100% key and placeholder parity.

#### Permissions & Source
- **License**: Apache-2.0
- **Source Code**: https://github.com/Hoshivel/sr-stardew
- **No Game Binaries Included**: Release archives are source-only and never redistribute copyrighted Stardew Valley or SMAPI assemblies.
```

---

## 3. 安裝與本機編譯說明

目前 GitHub Release 隨附的 `sr-stardew-1.0.0-source.zip` 為**純原始碼封裝**，不包含已編譯的 `SrStardew.dll`（亦不隨附任何遊戲／SMAPI 二進位檔）。

### 使用者／測試者本機編譯步驟

1. 確認已安裝 **Stardew Valley 1.6** 與 **SMAPI 4.0.0+**，以及 **.NET SDK**（可編譯 `net6.0` 目標）。
2. 解壓原始碼後執行：
   ```sh
   dotnet build mod/SrStardew/SrStardew.csproj -c Release
   ```
   若系統無法自動偵測遊戲安裝路徑，請補上 `-p:GamePath="/path/to/Stardew Valley"`。
3. 編譯完成後，`Pathoschild.Stardew.ModBuildConfig` 會自動部署至遊戲 `Mods/SrStardew/`（包含 `SrStardew.dll`、`manifest.json`、`assets/` 與 `i18n/`）。
4. 啟動 SMAPI 進入遊戲即可使用 `F8` 開啟，或前往星之果實餐吧（Saloon）與第三台街機互動。

---

## 4. 實機驗收清單（待驗收）

- [ ] 使用本機 Stardew Valley 1.6 + SMAPI 4.x 實編譯 `mod/SrStardew/SrStardew.csproj -c Release` 零錯誤零警告。
- [ ] SMAPI 載入日誌無錯誤／警告，且 `Hoshivel.SrStardew` v1.0.0 與 `Hoshivel.SrStardew_Arcade` TileAction 正常註冊。
- [ ] 核對星之果實餐吧 `Maps/Saloon` 原版地圖座標（預設 `SaloonTileX = 37`、`SaloonTileY = 17`），確認 `Front`（`Y - 1`）與 `Buildings`（`Y`）圖層 Y 軸前後排序與碰撞正確，且在既有 `Action` 衝突時安全跳過。
- [ ] 驗證幸運日（`DailyLuck > 0.02`）機台上方星光精靈閃爍顯示正常。
- [ ] 驗證 `assets/sr-arcade-sheet.png` 在四分頁 CRT 介面內渲染銳利無毛邊，且調整視窗大小（`gameWindowSizeChanged`）與分割畫面（`PerScreen`）均無崩潰。
- [ ] 驗證模式一（5 英雄選 3、10 節點星圖、高地 `+25%`、終極技、狀態與首領）、模式二（8 關試煉 `24/24★` 與 Undo/Reset）、模式三（無盡 12 遺物與冠軍獎盃）及滑鼠／鍵盤／手把操控。
- [ ] 驗證 GMCM 選項（含四季修正與座標變更即時重載 `Maps/Saloon`）與四語系（`default`／`zh`／`zh-TW`／`ja`）無文字溢出。
- [ ] 驗證「圖鑑與導航」分頁二段確認視窗與官方 HTTPS 白名單開啟行為。
