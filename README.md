# Shattered Realms Arcade (碎界星盤) for Stardew Valley (`sr-stardew`)

[✦ 碎界官網](https://sr.hoshivel.com/?utm_source=sr_stardew&utm_medium=readme) · [▶ 網頁免登入試玩](https://demo.sr.hoshivel.com/?utm_source=sr_stardew&utm_medium=readme) · [Hoshivel](https://hoshivel.com/?utm_source=sr_stardew&utm_medium=readme) · [Minecraft (sr-mc)](https://github.com/Hoshivel/sr-mc) · [2D 微縮版 (sr-mini)](https://github.com/Hoshivel/sr-mini) · [互動桌布 (sr-wallpaper)](https://github.com/Hoshivel/sr-wallpaper)

在 **Stardew Valley 1.6 / SMAPI 4.x** 的星之果實餐吧（Stardrop Saloon）新增第三台胡桃木黃銅 CRT 街機：**「碎界星盤」v1.0.0**——對標 Junimo Kart／Prairie King 質感打造的獨立街機大作，內建**《星途破局 1.0》五英雄戰術遠征**、**8 關元素煉金試煉（24/24★，窮舉 DFS 驗證零逃課解）**、**星露谷四季與每日運氣同步無盡高分榜**、**格斯酒館冠軍獎盃里程碑**與**全手繪像素圖集（`512×256`）**。

> **English Summary:** *Shattered Realms Arcade (`Hoshivel.SrStardew` v1.0.0)* adds a third interactive gilded walnut & brass CRT arcade cabinet (*Shattered Astrolabe*) to the Stardrop Saloon for Stardew Valley 1.6 / SMAPI 4.x. Features **Mode 1: 5-Hero Tactical Expedition** (pick 3 of 5 SR Heroes, manual positioning + High-Ground `+25%`, 0..100% Hero Ultimates, full status suite including 3-stack Freeze + Shatter & Phoenix Rebirth, 24 upgradeable cards, 12 relics, 10-node branching Shattered Realms Tree constellation & Star Colossus Boss), **Mode 2: 8 Elemental Alchemy Trials** (`24/24★` with Undo/Reset and exhaustive DFS zero-cheese proof), **Mode 3: Daily-Luck & 4-Season Endless Leaderboard** with Gus's Saloon Champion trophy, a bespoke `512×256` pixel-art spritesheet, mouse/keyboard/gamepad support, split-screen safe persistence, optional GMCM integration, and 4 locales (`default`, `zh`, `zh-TW`, `ja`). Source-only release under Apache-2.0.

---

## 核心特色（v1.0.0）

- **星之果實餐吧第三台互動街機 ＋ `F8` 熱鍵**：
  - 透過 SMAPI `AssetRequested`（`AssetEditPriority.Late`）安全修補 `Maps/Saloon`（自動檢查地圖邊界與既有 `Action` 屬性避免覆寫模組衝突），將 16×32 核桃木黃銅機台精準寫入 `Front`（`Y - 1`）與 `Buildings`（`Y`）圖層，搭配 `GameLocation.RegisterTileAction("Hoshivel.SrStardew_Arcade", ...)` 達成原生碰撞與 Y 軸前後排序；幸運日（`DailyLuck > 0.02`）機台上方會浮現像素星輝。
  - 在遊戲中互動機台或按下 `F8`（可於 **Generic Mod Config Menu** 調整熱鍵與座標）即可開啟；標題畫面亦支援 `F8` 獨立遊玩。
- **模式一：《星途破局 1.0》五英雄戰術遠征**：
  - 從五位碎界英雄（**白棠**、**赤炎**、**暗影**、**青蘿**、**灰燼**）中編組 3 人小隊，挑戰 **10 節點分支式「碎界樹」星圖**，最終迎戰雙階段首領**星辰巨像（Star Colossus）**。
  - 手動走位與**高地壓制（`+25%`，秋季提升至 `+35%`）**、**英雄終極技（`0..100%`）**、完整異常狀態系統（燃燒 Burn、寒霜 Frost、**3 層凍結與碎裂 Shatter**、劇毒 Poison、纏繞 Root、易傷 Vulnerable、**灰燼鳳凰涅槃 Phoenix Rebirth**）。
  - 收錄 **24 張可鍛造升級（`+`）戰術卡牌**、**12 件遺物**、6 種星露谷跨界敵人（暗影蠻徒、冰霜史萊姆、荊棘烏鴉、熔岩精靈、虛空飛蛇、星辰巨像）。
- **模式二：《元素煉金試煉（8 關）》**：
  - 8 道確定性標準步數（Par）解謎關卡（總計 `24/24★`），支援 **復原（`Z`）** 與 **重置（`R`）**。
  - 全部 8 關皆通過單元測試內建**窮舉 DFS 檢驗**，確保不存在低於 Par 步數的逃課捷徑。
- **模式三：《無盡高分榜、四季同步與生態導航》**：
  - 即時同步遊戲內 **Stardew 四季（春／夏／秋／冬）** 與夾限後的 **`DailyLuck`**（`[-0.1, +0.1]`）影響遠征與無盡種子、戰術加成與 12 件遺物三選一草案（且絕不影響 8 關試煉可解性）。
  - 完整記錄本機前五高分、遠征戰績、**星幣（Star Tokens）** 與 **格斯酒館冠軍獎盃（Gus's Saloon Champion）** 五項里程碑（純街機紀錄，絕不破壞星露谷原版金幣與農場數值平衡）。
  - 四分頁 CRT 介面完整支援滑鼠、鍵盤（`WASD`/方向鍵、`1-5`、`Space`/`Enter`、`U` 終極技、`T` 結束回合、`Q`/`E` 切換、`Z` 復原、`R` 重置、`Tab` 分頁、`Esc`）與手把操作；圖鑑頁內建不可變 HTTPS 白名單導航（含 `sr.hoshivel.com`、`demo.sr.hoshivel.com`、`hoshivel.com`、`github.com/Hoshivel/sr-stardew`）與二段確認視窗。
- **全手繪像素圖集與四語系 100% 對齊**：
  - 零相依決定性產生器輸出 `assets/arcade-cabinet.png`（`16×32`）、`assets/icon.png`（`128×128`）與 `assets/sr-arcade-sheet.png`（`512×256` 完整像素圖集），遊戲內所有地形、英雄、敵人、遺物、符印、四季徽章、狀態圖示、卡牌插畫與 CRT 黃銅鉚釘邊框皆以真實像素精靈繪製。
  - 透過 `PerScreen<HighScoreStore>` 安全支援單人存檔、多人客端與分割畫面，並相容升級 v0.1.0（SchemaVersion 1）舊存檔紀錄；`default.json`、`zh.json`、`zh-TW.json`、`ja.json` 四語系鍵值與 `{{token}}` 佔位符 100% 對齊。

---

## 目前驗證狀態（誠實聲明）

| 元件 | 狀態 | 說明 |
| --- | --- | --- |
| `src/SrStardew.Core`（.NET 8 測試，嚴格相容 `net6.0` API） | **已編譯並通過單元測試（0 警告）** | 零外部相依，涵蓋 5 英雄遠征、24 張可升級卡牌、12 件遺物、10 節點星圖與首領、全部 8 關試煉 `24/24★` 與窮舉 DFS 零逃課驗證、四季／運氣同步、v1→v2 存檔遷移與白名單測試。 |
| `scripts/gen-assets.mjs`、`scripts/render-previews.mjs`、`scripts/verify-mod.mjs` | **已通過** | 三份像素資產 byte-for-byte 可重現、PNG CRC 完整性、4 張 `1280×720` 預覽圖、SMAPI `manifest.json`、四語系鍵值與 `{{token}}` 對齊、`net6.0` 靜態 API 檢查、URL 衛生、公開邊界掃描與雙重確定性封裝驗證。 |
| `mod/SrStardew`（SMAPI 4.x / Stardew 1.6 模組原始碼） | **待驗收（尚未實機編譯／啟動）** | 原始碼結構與 API 契約已檢查；本環境未含受著作權保護的 Stardew Valley / SMAPI DLL，**使用本機遊戲 DLL 編譯 `SrStardew.dll`、確認 `Maps/Saloon` 實際機台座標與實機試玩留待本機驗收**。 |

---

## 本機建置與驗證

### 1. 建置與測試核心邏輯（免遊戲 DLL）

```sh
dotnet build SrStardew.sln --configuration Release
dotnet test SrStardew.sln --configuration Release --no-build --verbosity normal
npm run assets
npm test
node scripts/render-previews.mjs
```

### 2. 在本機編譯 SMAPI 模組（需已安裝 Stardew Valley 1.6 + SMAPI 4.x）

`mod/SrStardew/SrStardew.csproj` 刻意不包含在 `SrStardew.sln` 內，並透過遞迴連結 `src/SrStardew.Core/**/*.cs` 維持單一原始碼真相與 `net6.0` 相容性。本機安裝遊戲與 SMAPI 後執行：

```sh
dotnet build mod/SrStardew/SrStardew.csproj -c Release
```

若 `Pathoschild.Stardew.ModBuildConfig` 未自動偵測遊戲目錄，請指定 `-p:GamePath="/path/to/Stardew Valley"`。

---

## 目錄結構

- `SrStardew.sln`：核心與測試解決方案。
- `src/SrStardew.Core/`：`ArcadeBoard.cs`、`ExpeditionModels.cs`、`ExpeditionEngine.cs`、`StardewModifiers.cs`、`HighScoreStore.cs`、`SrLinks.cs`。
- `tests/SrStardew.Core.Tests/`：xUnit 單元測試套件（含 8 關試煉窮舉 DFS 反逃課測試）。
- `mod/SrStardew/`：SMAPI 4.x 模組原始碼、`Menus/ArcadeSpriteAtlas.cs`、`Menus/ShatteredArcadeMenu.cs`、`assets/` 與四語系 `i18n/`。
- `scripts/`：零相依像素圖產生器（`gen-assets.mjs`）、`1280×720` 預覽圖渲染器（`render-previews.mjs`）與驗證／封裝工具（`verify-mod.mjs`）。
- `docs/publishing.md`：Nexus Mods / ModDrop 上架文案與待驗收清單。

---

## 碎界衍生生態導航

| 倉庫 | 定位與連結 |
| --- | --- |
| `sr-demo` | 瀏覽器免登入試玩離線戰術 Demo（<https://demo.sr.hoshivel.com/?utm_source=sr_stardew&utm_medium=readme> · <https://github.com/Hoshivel/sr-demo>） |
| `sr-mini` | 2D 微縮版輕量戰術體驗（<https://github.com/Hoshivel/sr-mini>） |
| `sr-wallpaper` | 碎界互動桌布專案（<https://github.com/Hoshivel/sr-wallpaper>） |
| `sr-mc` | Minecraft Java Edition 衍生模組（<https://github.com/Hoshivel/sr-mc>） |
| `sr-dst` | Don't Starve Together 衍生模組（<https://github.com/Hoshivel/sr-dst>） |
| `sr-balatro` | Balatro 衍生模組（<https://github.com/Hoshivel/sr-balatro>） |
| `sr-mindustry` | Mindustry 衍生模組（<https://github.com/Hoshivel/sr-mindustry>） |
| `sr-terraria` | Terraria 衍生模組（<https://github.com/Hoshivel/sr-terraria>） |
| `sr-stardew` | Stardew Valley 衍生模組（<https://github.com/Hoshivel/sr-stardew>） |
| `sr-sts` | Slay the Spire 衍生模組（<https://github.com/Hoshivel/sr-sts>） |

---

## 相關連結與授權

- 官方網站：<https://sr.hoshivel.com/?utm_source=sr_stardew&utm_medium=readme> · <https://hoshivel.com/?utm_source=sr_stardew&utm_medium=readme>
- 問題回報：<https://github.com/Hoshivel/sr-stardew/issues>
- 上架素材與驗收清單：[`docs/publishing.md`](./docs/publishing.md)
- 授權條款：[Apache License 2.0](./LICENSE)
