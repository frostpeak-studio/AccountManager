# AccountManager

[English](README.md) | [Español](README_ES.md) | [Deutsch](README_DE.md) | [Français](README_FR.md) | [Русский](README_RU.md) | [简体中文](README_CN.md) | **繁體中文** | [日本語](README_JP.md) | [한국어](README_KR.md)

自託管、可白標化的 **OAuth 2.0 / OpenID Connect (OIDC)** 統一身分驗證與單一登入（SSO）服務，基於 **.NET 10** 與 **SQLite** 建置，提供 **Docker 容器版** 與 **Windows 桌面版**，開箱即用、零外部資料庫依賴。

## 核心特色

- **現代身分驗證與帳戶安全**
  - 支援電子郵件 / 使用者名稱密碼登入、註冊信箱驗證碼
  - 支援 **Passkeys（WebAuthn 通行密鑰）**、**驗證器應用程式（TOTP）** 與 **兩步驟驗證（2FA）**
  - 登入裝置管理（依裝置分組檢視與遠端登出）、近期安全性活動稽核紀錄
- **標準 OAuth 2.0 / OIDC 單一登入**
  - 內建標準 OIDC Discovery、JWKS、Authorize、Token、UserInfo、Revocation 端點
  - 支援機密用戶端與 **PKCE 公開用戶端**，原生相容 RFC 8252 迴環位址（`127.0.0.1` / `localhost`）動態連接埠回呼
- **實體雙連接埠隔離 & 可安裝 PWA 管理後台**
  - **訪客面板（預設 `50000`）** 與 **管理面板（預設 `50001`）** 實體分連接埠監聽，訪客端不暴露任何管理介面
  - 管理後台透過內建 `admindashboard` 應用進行 OAuth 登入，自動校驗管理員權限，並支援作為 **SSO Dashboard** PWA 安裝
  - 內建權限防護：管理員無法自行降級，管理員帳戶須先由其他管理員降級後方可刪除
- **深度白標化與多語言**
  - 自訂品牌名稱、網站圖示（Favicon，支援 `.ico` / `.png`）
  - 即時調整網頁深淺色配色（支援 6/8 位 `#Hex` 透明度與 `rgb/rgba`）與全域圓角，修改後同步套用於訪客端與管理後台
  - 自訂 SMTP 寄件伺服器、HTML 郵件外觀配色、分類型安全通知郵件與直達路徑
  - 內建 9 國語言介面及可編輯 Markdown 隱私權政策與使用者條款
- **核心與桌面端分離**
  - Windows 下 `FrostPeak-AccountManager-core.exe` 靜默常駐執行，`FrostPeak-AccountManager.exe` 僅作為選用桌面視窗與系統匣控制器；Linux / Docker 直接執行輕量無頭核心

---

## 快速開始

### 方式一：Docker 一鍵安裝腳本（推薦）

支援 `linux/amd64` 與 `linux/arm64` 多架構：

```bash
curl -fsSL https://raw.githubusercontent.com/frostpeak-studio/AccountManager/main/install.sh | bash
```

### 方式二：Docker Compose

```yaml
services:
  accountmanager:
    image: ghcr.io/frostpeak-studio/accountmanager:latest
    container_name: accountmanager
    restart: unless-stopped
    ports:
      - "50000:50000"
      - "50001:50001"
    volumes:
      - ./data:/data
    environment:
      - TZ=Asia/Taipei
      - AM_DATA_DIR=/data
      # - AM_PUBLIC_BASE_URL=https://account.example.com
      # - AM_ADMIN_BASE_URL=https://admin.example.com
```

```bash
docker compose up -d
```

### 方式三：`docker run`

```bash
docker run -d \
  --name accountmanager \
  --restart unless-stopped \
  -p 50000:50000 \
  -p 50001:50001 \
  -v $(pwd)/data:/data \
  -e TZ=Asia/Taipei \
  -e AM_ADMIN_BASE_URL=http://<伺服器IP或網域>:50001 \
  ghcr.io/frostpeak-studio/accountmanager:latest
```

### 方式四：Windows 桌面版 / Windows Server Core

1. 前往 [Releases](https://github.com/frostpeak-studio/AccountManager/releases) 下載 Windows 發佈壓縮檔並解壓。
2. **Windows 桌面版**：執行 `FrostPeak-AccountManager.exe`（自動啟動同目錄的 `FrostPeak-AccountManager-core.exe`）。預設同時啟用訪客面板（`50000`）與網頁管理後台（`50001`），如不需要可在桌面端「設定」頁取消勾選 **啟用管理員面板**。
3. **Windows Server Core（無桌面環境）**：`FrostPeak-AccountManager-core.exe` 無任何圖形介面相依，不需桌面視窗即可直接獨立執行，開箱即用訪客面板（`50000`）與網頁管理後台（`50001`）。

---

## 首次初始化與公網存取規則

- **務必先設定 HTTPS 再存取**：程式本身不做強制 HTTPS 檢查（方便內網與反代部署），但**公網部署請務必先設定好反向代理與 HTTPS 再進行首次存取**——瀏覽器使用 Passkeys 強制要求 HTTPS，且首次存取協議也會決定自動登記的回呼位址協議。
- **建立首位管理員帳戶**（公網部署後請儘快完成，避免被他人搶先註冊）：
  - **方式 A（推薦）**：直接開啟管理面板公網位址（如 `https://admin.example.com`），當系統為 0 帳戶時將自動進入初始化頁面建立首位管理員並登入（完成後初始化入口自動關閉）。
  - **方式 B**：先於訪客面板註冊第一位帳戶（**第一位註冊的帳戶自動成為管理員**），再開啟管理面板透過 OAuth 登入。
- **管理面板回呼自動登記規則（`admindashboard`）**：
  - 首次透過非迴環位址存取管理面板發起 OAuth 登入時，程式會自動將該回呼位址（`/api/admin/v1/auth/oauth/callback`）加入 `admindashboard` 清單並**鎖定**，後續不再自動新增。
  - 僅在已開啟 **允許公網存取** 且清單中**僅剩迴環位址（`127.0.0.1` / `localhost` / `::1`）**時才會再次觸發自動登記；亦可透過 `AM_ADMIN_BASE_URL` 預先指定。

---

## 環境變數（Docker / 首次初始化）

| 變數名稱 | 預設值 | 說明 |
| :--- | :--- | :--- |
| `AM_DATA_DIR` | Docker: `/data`<br>本機: `./data` | 持久化資料目錄（SQLite 資料庫、設定、OIDC 金鑰、自訂圖示、隱私權政策） |
| `AM_PORT` | `50000` | 首次初始化的訪客面板連接埠 |
| `AM_ADMIN_PORT` | `50001` | 首次初始化的管理面板連接埠 |
| `AM_PUBLIC_BASE_URL` | 空（自動推導） | 訪客端對外公網位址（OIDC Issuer） |
| `AM_ADMIN_BASE_URL` | 空 | 管理面板對外位址，自動追加至內建 `admindashboard` OAuth 回呼白名單（逗號分隔） |
| `AM_LANGUAGE` | 自動偵測 / `en-US` | 首次初始化的伺服器預設語言（如 `zh-TW`、`en-US`） |
| `AM_BRAND_NAME` | `FrostPeak` | 首次初始化的預設品牌名稱 |
| `TZ` | `UTC` | 容器時區 |

---

## OIDC / OAuth 2.0 端點

| 用途 | 路徑 |
| :--- | :--- |
| OpenID Connect Discovery | `/.well-known/openid-configuration` |
| JWKS 公鑰集 | `/.well-known/jwks.json` |
| 授權頁（Authorize） | `/oauth/authorize` |
| 權杖端點（Token） | `/api/v1/oauth/token` |
| 使用者資訊（UserInfo） | `/api/v1/oauth/userinfo` |
| 權杖撤銷（Revoke） | `/api/v1/oauth/revoke` |

---

## 從原始碼建置

需要 **.NET 10 SDK**：

```bash
dotnet build AccountManager.slnx -c Release
dotnet publish src/AccountManager.Core/AccountManager.Core.csproj -c Release -r linux-x64 -p:SelfContained=false
docker build -t accountmanager:local .
```

---

## 開源授權

本專案採用 [GNU General Public License v3.0 (GPL-3.0)](LICENSE) 授權。
