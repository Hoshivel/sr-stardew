# Shattered Realms Arcade (碎界星盤) for Stardew Valley (`sr-stardew`)

[✦ 碎界官網](https://sr.hoshivel.com/?utm_source=sr_stardew&utm_medium=readme) · [▶ 網頁免登入試玩](https://demo.sr.hoshivel.com/?utm_source=sr_stardew&utm_medium=readme) · [Minecraft (sr-mc)](https://github.com/Hoshivel/sr-mc) · [2D 微縮版 (sr-mini)](https://github.com/Hoshivel/sr-mini) · [互動桌布 (sr-wallpaper)](https://github.com/Hoshivel/sr-wallpaper)

在 **Stardew Valley 1.6 / SMAPI 4.x** 的星之果實餐吧（Stardrop Saloon）新增第三台街機：**「碎界星盤」**——獨立、零外部相依、確定性的 **6×6 元素連鎖戰術**小遊戲，支援 **`F8` 熱鍵隨開即玩**、**每日運氣種子**、**6 道 1–2 步解謎關卡**、**無盡模式 3 選 1 遺物草案**與 **CRT 三分頁復古介面**。

> **English Summary:** *Shattered Realms Arcade (`Hoshivel.SrStardew` v0.1.0)* adds a third arcade cabinet (*Shattered Astrolabe*) to the Stardrop Saloon for Stardew Valley 1.6 / SMAPI 4.x. Play via the Saloon cabinet or press `F8` to enjoy a standalone, deterministic 6×6 elemental chain game featuring 5 runes, 6 elemental reactions, 6 handcrafted 1–2 move puzzles, Endless Relic Draft mode, Daily Luck seeding, local Top-5 high scores, optional GMCM settings, and 4 locales (`default`, `zh`, `zh-TW`, `ja`). Source-only release under Apache-2.0.

---

## 核心特色（v0.1.0）

- **酒館第三台街機 ＋ `F8` 熱鍵**：
  - 於星之果實餐吧（預設座標 `(37, 17)`，可透過 `config.json` 或 **Generic Mod Config Menu** 調整）繪製 16×32 核桃木黃銅 CRT 機台（4× 縮放為 64×128 像素），幸運日（`dailyLuck > 0.02`）機台上方會浮現金色星光提示。
  - 在遊戲中按下 `F8`（預設熱鍵）或右鍵互動機台即可開啟；亦可於標題畫面透過 `F8` 獨立遊玩。
- **5 枚元素符印 × 6 大連鎖反應**：
  - 符印：**烈焰** (`Flame`)、**寒霜** (`Frost`)、**築牆** (`Wall`)、**藤蔓** (`Vine`)、**界躍** (`Rift`，支援四方向旋轉）。
  - 反應：`WildfireSpread`（野火蔓延）、`VineBurnDetonation`（藤蔓燃爆）、`FrostFreezeShatter`（寒霜碎裂）、`SteamCloud`（蒸氣雲霧）、`RiftChasmKill`（界躍墜淵）、`RiftWallSlam`（界躍撞牆）。
- **6 道手工解謎 ＋ 無盡模式遺物草案**：
  - 內建 6 道嚴格可在 1–2 步內解開的教學型謎題（完整涵蓋全部 6 大反應），每關記錄 1–3 星最佳成績。
  - 無盡模式（Endless Saloon Arcade）依波次擴展敵人與行動點，清空波次觸發 3 選 1 遺物草案（`WildfireBoost`、`PermafrostShatter`、`SwiftAction`、`DeepKnockback`、`LuckyStar`、`BonusShard`）。
- **每日運氣種子（Daily Luck Seeding）**：
  - 讀取 Stardew Valley 當日運氣值（夾限於 `[-0.1, +0.1]`，忽略 `NaN`／`Infinity`），確定性影響無盡模式種子與額外星屑掉落機率，且絕不破壞謎題關卡可解性。
- **CRT 三分頁介面與安全外部導航**：
  - `碎界星盤`（互動 6×6 棋盤、符印、遺物草案、高分榜）、`元素圖鑑`（反應與符印速查）、`關於與導航`（需手動確認且嚴格經 `SrLinks.IsAllowedUrl` HTTPS 白名單驗證）。
- **本機高分紀錄與四語系**：
  - 主機玩家存檔時透過 SMAPI `SaveData` 保存前 5 名無盡成績與謎題星數；標題畫面與多人客端安全回退至 `GlobalData`。
  - 完整提供 `default.json`（英文）、`zh.json`（簡體中文）、`zh-TW.json`（正體中文）與 `ja.json`（日文），四語系鍵值 100% 一致。

---

## 目前驗證狀態（誠實聲明）

| 元件 | 狀態 | 說明 |
| --- | --- | --- |
| `src/SrStardew.Core`（.NET 8，相容 `net6.0` API） | **已編譯並通過單元測試** | 零外部相依，涵蓋全部 6 道謎題、6 大反應、無盡草案、每日運氣、JSON 高分紀錄與 URL 白名單測試。 |
| `scripts/gen-assets.mjs` & `scripts/verify-mod.mjs` | **已通過** | 像素圖 byte-for-byte 可重現、PNG CRC 完整性、SMAPI `manifest.json`、四語系鍵值對齊、URL 衛生與公開邊界掃描，並產生決定性原始碼封裝。 |
| `mod/SrStardew`（SMAPI 4.x / Stardew 1.6 模組原始碼） | **待驗收（尚未實機編譯／啟動）** | 原始碼結構已驗證；本環境未含受著作權保護的 Stardew Valley / SMAPI DLL，**使用本機遊戲 DLL 編譯 `SrStardew.dll`、核對餐吧地圖實際座標與遊戲內實機啟動試玩留待本機驗收**。 |

> **已知 v0.1.0 限制（M1）：** 酒館機台目前透過 SMAPI `Display.RenderedWorld` 繪製（採用 `SpriteSortMode.Deferred`），因此 `layerDepth` 無法與站在機台正南方的玩家或 NPC 正確進行 Y 軸前後排序，且暫未注入地圖碰撞格。待本機實測確認原版 `Maps/Saloon` 座標後再以 TileSheet / 地圖屬性方案補齊。

---

## 本機建置與驗證

### 1. 建置與測試核心邏輯（免遊戲 DLL）

```sh
dotnet build SrStardew.sln --configuration Release
dotnet test SrStardew.sln --configuration Release --no-build --verbosity normal
node scripts/gen-assets.mjs --check
node scripts/verify-mod.mjs
```

### 2. 在本機編譯 SMAPI 模組（需已安裝 Stardew Valley 1.6 + SMAPI 4.x）

`mod/SrStardew/SrStardew.csproj` 刻意不包含在 `SrStardew.sln` 內，並直接連結 `src/SrStardew.Core/*.cs` 以維持單一原始碼真相與 `net6.0` 相容性。本機安裝遊戲與 SMAPI 後執行：

```sh
dotnet build mod/SrStardew/SrStardew.csproj -c Release
```

若 `Pathoschild.Stardew.ModBuildConfig` 未自動偵測遊戲目錄，請指定 `-p:GamePath="/path/to/Stardew Valley"`。

---

## 目錄結構

- `SrStardew.sln`：核心與測試解決方案。
- `src/SrStardew.Core/`：`ArcadeBoard.cs`、`HighScoreStore.cs`、`SrLinks.cs`。
- `tests/SrStardew.Core.Tests/`：xUnit 單元測試套件。
- `mod/SrStardew/`：SMAPI 4.x 模組原始碼、`Menus/ShatteredArcadeMenu.cs`、`assets/` 與 `i18n/`。
- `scripts/`：零相依像素圖產生器與驗證／封裝工具。
- `docs/publishing.md`：Nexus Mods / ModDrop 上架文案與待驗收清單。

---

## 碎界衍生生態導航

| 倉庫 | 定位與連結 |
| --- | --- |
| `sr-demo` | 瀏覽器免登入試玩離線戰術 Demo（<https://demo.sr.hoshivel.com/?utm_source=sr_stardew&utm_medium=readme> · <https://github.com/Hoshivel/sr-demo>） |
| `sr-mini` | 2D 微縮版輕量戰術體驗（<https://github.com/Hoshivel/sr-mini>） |
| `sr-wallpaper` | 碎界互動桌布專案（<https://github.com/Hoshivel/sr-wallpaper>） |
| `sr-mc` | Minecraft Java Edition `1.7.10`／`1.12.2`／`1.16.5–26.4`（<https://github.com/Hoshivel/sr-mc>） |
| `sr-dst` | Don't Starve Together 衍生模組（<https://github.com/Hoshivel/sr-dst>） |
| `sr-balatro` | Balatro 衍生模組（<https://github.com/Hoshivel/sr-balatro>） |
| `sr-mindustry` | Mindustry 衍生模組（<https://github.com/Hoshivel/sr-mindustry>） |
| `sr-terraria` | Terraria 衍生模組（<https://github.com/Hoshivel/sr-terraria>） |
| `sr-stardew` | Stardew Valley 衍生模組（<https://github.com/Hoshivel/sr-stardew>） |
| `sr-sts` | Slay the Spire 衍生模組（<https://github.com/Hoshivel/sr-sts>） |

---

## 相關連結與授權

- 官方網站：<https://sr.hoshivel.com/?utm_source=sr_stardew&utm_medium=readme>
- 問題回報：<https://github.com/Hoshivel/sr-stardew/issues>
- 上架素材與驗收清單：[`docs/publishing.md`](./docs/publishing.md)
- 授權條款：[Apache License 2.0](./LICENSE)
