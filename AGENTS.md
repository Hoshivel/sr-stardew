<!-- hoshivel:agent-rules v1 -> https://github.com/Hoshivel/workspace -->

# AGENTS.md — sr-stardew

> 共通流程以 [workspace](https://github.com/Hoshivel/workspace) 的 `AGENTS.md`
> 為準；本檔只列本倉庫規則。外部貢獻者不需要 workspace，可略過 §0。

本倉庫為公開專案（Apache-2.0），提供 **Stardew Valley 1.6 / SMAPI 4.x** 的「酒館第三台街機：碎界星盤」（`Hoshivel.SrStardew` v1.0.0）。

## 0. 開工前

1. 把 [workspace](https://github.com/Hoshivel/workspace) clone 到本倉庫的相鄰目錄，
   先讀其中的 `focus.md` 與 `AGENTS.md`；取不到就停止並說明。
2. 待辦與日誌寫在那個倉庫，不得在本倉庫另建副本。

## 1. 目錄結構

- `SrStardew.sln`：僅包含 `src/SrStardew.Core` 與 `tests/SrStardew.Core.Tests`（刻意排除 `mod/SrStardew`，讓 CI 在無遊戲 DLL 的環境也能建置並測試核心邏輯）。
- `src/SrStardew.Core/`：零外部相依、確定性、嚴格相容 `net6.0` API 的核心層，包含《星途破局 1.0》五英雄遠征（`ExpeditionModels.cs`、`ExpeditionEngine.cs`）、8 關試煉與無盡棋盤（`ArcadeBoard.cs`）、四季與運氣修正（`StardewModifiers.cs`）、向後相容高分與里程碑（`HighScoreStore.cs`）及不可變外部連結白名單（`SrLinks.cs`）。
- `tests/SrStardew.Core.Tests/`：xUnit 單元測試（涵蓋 8 關試煉 `24/24★` 與窮舉 DFS 反逃課驗證、5 英雄遠征全流程、四季／每日運氣、v1→v2 存檔遷移與 URL 白名單）。
- `mod/SrStardew/`：SMAPI 4.x 模組原始碼（含 `Maps/Saloon` 安全修補、`PerScreen` 狀態、手繪 `512×256` 像素圖集 `assets/sr-arcade-sheet.png`、`ArcadeSpriteAtlas.cs`、`ShatteredArcadeMenu.cs`）、GMCM 介面與四語系 `i18n/`（`default.json`、`zh.json`、`zh-TW.json`、`ja.json`）。
- `scripts/`：零相依 Node.js 腳本，負責產生決定性像素圖（`gen-assets.mjs`）、渲染 4 張 `1280×720` 預覽圖（`render-previews.mjs`）並驗證清單、語系鍵值與 `{{token}}` 對齊、`net6.0` API 邊界、安全邊界與雙重確定性原始碼封裝（`verify-mod.mjs`）。
- `docs/publishing.md`：Nexus Mods 與 ModDrop 上架文案、標籤與待實機驗收清單。

## 2. 驗證指令

修改後請依序執行：

```sh
dotnet test SrStardew.sln --configuration Release
npm run assets && npm test
git diff --check
```

## 3. 開發與安全規範

- **禁止打包遊戲二進位檔**：不得提交或隨附 Stardew Valley 或 SMAPI 的受著作權保護 DLL。
- **零相依與 `net6.0` 核心**：`src/SrStardew.Core/` 不得新增 NuGet 套件，不得引用 SMAPI/MonoGame，並嚴格禁止 .NET 7/8 專屬 BCL API（`mod/SrStardew/SrStardew.csproj` 遞迴連結同一份 `.cs` 原始碼）。
- **外部連結安全**：所有瀏覽器開啟操作必須先通過 `SrLinks.TryGetCanonicalUrl`（或 `SrLinks.IsAllowedUrl`）取得編譯期常數白名單網址，並於選單內二段確認。
- **公開倉庫邊界**：不得寫入私密金鑰、憑證、本機絕對路徑或內部私有專案資訊；預設預覽輸出必須位於 `dist/previews`。
- **誠實記錄狀態**：尚未在真實 Stardew Valley 1.6 + SMAPI 4.x 環境完成本機編譯與實機啟動的項目，必須明確標記為「待驗收」，不得寫為已通過。
- **語言慣例**：文件使用正體中文，程式碼註解使用英文；世界中樞固定為正體「碎界樹」、簡體「碎界树」、英文 `Shattered Realms Tree`、日文「碎界樹」。
