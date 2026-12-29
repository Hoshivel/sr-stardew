# AGENTS.md — sr-stardew

本倉庫為公開專案（Apache-2.0），提供 **Stardew Valley 1.6 / SMAPI 4.x** 的「酒館第三台街機：碎界星盤」（`Hoshivel.SrStardew`）。

## 1. 目錄結構

- `SrStardew.sln`：僅包含 `src/SrStardew.Core` 與 `tests/SrStardew.Core.Tests`（刻意排除 `mod/SrStardew`，讓 CI 在無遊戲 DLL 的環境也能建置並測試核心邏輯）。
- `src/SrStardew.Core/`：零外部相依、確定性、相容 `net6.0` API 的 6×6 元素連鎖核心、高分紀錄與外部連結白名單。
- `tests/SrStardew.Core.Tests/`：xUnit 單元測試（涵蓋六道謎題解法、六大反應、無盡模式遺物草案、每日運氣種子、JSON 序列化與 URL 白名單）。
- `mod/SrStardew/`：SMAPI 4.x 模組原始碼、GMCM 介面與四語系 `i18n/`（`default.json`、`zh.json`、`zh-TW.json`、`ja.json`）。
- `scripts/`：零相依 Node.js 腳本，負責產生決定性像素圖並驗證清單、語系鍵值一致性、安全邊界與封裝原始碼壓縮包。
- `docs/publishing.md`：Nexus Mods 與 ModDrop 上架文案、標籤與待實機驗收清單。

## 2. 驗證指令

修改後請依序執行：

```sh
dotnet build SrStardew.sln --configuration Release
dotnet test SrStardew.sln --configuration Release --no-build --verbosity normal
node scripts/gen-assets.mjs --check
node scripts/verify-mod.mjs
git diff --check
```

## 3. 開發與安全規範

- **禁止打包遊戲二進位檔**：不得提交或隨附 Stardew Valley 或 SMAPI 的受著作權保護 DLL。
- **零相依核心**：`src/SrStardew.Core/` 不得新增 NuGet 套件，並維持 C# 10 / `net6.0` API 相容性（`mod/SrStardew/SrStardew.csproj` 直接連結同一份 `.cs` 原始碼）。
- **外部連結安全**：所有瀏覽器開啟操作必須先通過 `SrLinks.IsAllowedUrl` 精確 HTTPS 白名單驗證，且需於選單內顯示完整網址供玩家確認。
- **公開倉庫邊界**：不得寫入私密金鑰、憑證、本機絕對路徑或內部私有專案資訊。
- **誠實記錄狀態**：尚未在真實 Stardew Valley 1.6 + SMAPI 4.x 環境完成本機編譯與實機啟動的項目，必須明確標記為「待驗收」，不得寫為已通過。
- **語言慣例**：文件使用正體中文，程式碼註解使用英文。
