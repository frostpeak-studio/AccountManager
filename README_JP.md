# AccountManager

[English](README.md) | [Español](README_ES.md) | [Deutsch](README_DE.md) | [Français](README_FR.md) | [Русский](README_RU.md) | [简体中文](README_CN.md) | [繁體中文](README_TW.md) | **日本語** | [한국어](README_KR.md)

**.NET 10** と **SQLite** で構築された、セルフホスト対応・ホワイトラベル可能な **OAuth 2.0 / OpenID Connect (OIDC)** 統合認証・シングルサインオン（SSO）サーバーです。**Docker コンテナ版** と **Windows デスクトップ版** に対応し、外部データベース不要ですぐに利用できます。

## 主な機能

- **モダンな認証とアカウントセキュリティ**
  - メール / ユーザー名＋パスワードログイン、登録時のメール認証コード
  - **パスキー（WebAuthn）**、**認証アプリ（TOTP）**、**2 段階認証（2FA）** に対応
  - ログイン中デバイスの管理・リモートログアウト、セキュリティアクティビティ履歴
- **標準 OAuth 2.0 / OIDC SSO**
  - Discovery、JWKS、Authorize、Token、UserInfo、Revocation エンドポイントを標準搭載
  - 機密クライアントおよび **PKCE パブリッククライアント** に対応し、RFC 8252 のループバック（`127.0.0.1` / `localhost`）動的ポートもサポート
- **物理 2 ポート分離 & インストール可能な PWA 管理パネル**
  - **ビジターパネル（既定 `50000`）** と **管理パネル（既定 `50001`）** を物理的に別ポートで分離
  - 管理パネルは内蔵 `admindashboard` アプリ経由で OAuth ログインし、管理者のみ許可。**SSO Dashboard** として PWA インストール可能
  - 安全ガード：管理者は自身の権限を解除できず、管理者アカウントの削除には他の管理者による降格が必要
- **ホワイトラベル & 9 言語対応**
  - ブランド名およびサイトアイコン（Favicon `.ico` / `.png`）を自由に変更可能
  - ライト／ダーク配色（透過対応の 6/8 桁 `#Hex`・`rgb/rgba`）と角丸サイズをリアルタイム調整
  - SMTP 設定、HTML メール配色、通知種別・直通パス、9 言語対応の Markdown プライバシーポリシー編集
- **カーネルとデスクトップの分離設計**
  - Windows では `FrostPeak-AccountManager-core.exe` がバックグラウンド常駐し、`FrostPeak-AccountManager.exe` は任意のエディター／トレイとして動作。Linux / Docker では軽量ヘッドレスカーネルが直接稼働

---

## クイックスタート

### 方法 1：Docker ワンクリックインストーラー（推奨）

`linux/amd64` および `linux/arm64` に対応：

```bash
curl -fsSL https://raw.githubusercontent.com/frostpeak-studio/AccountManager/main/install.sh | bash
```

### 方法 2：Docker Compose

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
      - TZ=Asia/Tokyo
      - AM_DATA_DIR=/data
      # - AM_PUBLIC_BASE_URL=https://account.example.com
      # - AM_ADMIN_BASE_URL=https://admin.example.com
```

```bash
docker compose up -d
```

### 方法 3：`docker run`

```bash
docker run -d \
  --name accountmanager \
  --restart unless-stopped \
  -p 50000:50000 \
  -p 50001:50001 \
  -v $(pwd)/data:/data \
  -e TZ=Asia/Tokyo \
  -e AM_ADMIN_BASE_URL=http://<サーバーIP>:50001 \
  ghcr.io/frostpeak-studio/accountmanager:latest
```

### 方法 4：Windows デスクトップ版 / Windows Server Core

1. [Releases](https://github.com/frostpeak-studio/AccountManager/releases) から Windows 版アーカイブをダウンロードして展開します。
2. **Windows デスクトップ版**：`FrostPeak-AccountManager.exe` を起動します。ビジターパネル（`50000`）と Web 管理パネル（`50001`）は既定で両方有効です。不要な場合は「設定」タブで **管理パネルを有効にする** をオフにできます。
3. **Windows Server Core（GUI なし）**：`FrostPeak-AccountManager-core.exe` は GUI 依存がなく、`FrostPeak-AccountManager.exe` なしで単体起動でき、ビジターパネル（`50000`）と Web 管理パネル（`50001`）をそのまま利用できます。

---

## 初回セットアップと公開アクセス時のルール

- **最初に必ず HTTPS を構成してください**：サーバー自体は HTTPS を強制しませんが、**公開環境では初回アクセス前にリバースプロキシと HTTPS を設定してください**（Passkeys/WebAuthn は HTTPS 必須であり、初回アクセスのスキームが自動登録されます）。
- **最初の管理者アカウントを作成**（公開後は速やかに実施）：管理パネル（例：`https://admin.example.com`）を開くとアカウント 0 件時は自動で初期設定画面が表示されます。またはビジターパネルで最初のアカウントを登録すると**自動的に管理者になります**。
- **管理パネルコールバック自動登録ルール（`admindashboard`）**：初回の非ループバック OAuth ログイン時に `/api/admin/v1/auth/oauth/callback` が `admindashboard` へ自動追加され、以降は**ロック**されます。**パブリックアクセスを許可**が有効で、リストにループバックアドレス（`127.0.0.1` / `localhost` / `::1`）のみが残っている場合のみ再度自動登録されます。

---

## 環境変数（Docker / 初回起動時）

| 変数名 | 既定値 | 説明 |
| :--- | :--- | :--- |
| `AM_DATA_DIR` | Docker: `/data`<br>ローカル: `./data` | 永続データディレクトリ |
| `AM_PORT` | `50000` | 初期ビジターパネルポート |
| `AM_ADMIN_PORT` | `50001` | 初期管理パネルポート |
| `AM_PUBLIC_BASE_URL` | 空（自動検出） | ビジターパネル公開ベース URL（OIDC Issuer） |
| `AM_ADMIN_BASE_URL` | 空 | 管理パネルの公開 URL（`admindashboard` のリダイレクト URI に自動追加、カンマ区切り可） |
| `AM_LANGUAGE` | 自動 / `en-US` | サーバー既定言語（例：`ja-JP`、`en-US`） |
| `AM_BRAND_NAME` | `FrostPeak` | 初期ブランド名 |
| `TZ` | `UTC` | コンテナタイムゾーン |

---

## OIDC / OAuth 2.0 エンドポイント

| 用途 | パス |
| :--- | :--- |
| OpenID Connect Discovery | `/.well-known/openid-configuration` |
| JWKS | `/.well-known/jwks.json` |
| 認可（Authorize） | `/oauth/authorize` |
| トークン（Token） | `/api/v1/oauth/token` |
| ユーザー情報（UserInfo） | `/api/v1/oauth/userinfo` |
| トークン失効（Revoke） | `/api/v1/oauth/revoke` |

---

## ソースからビルド

**.NET 10 SDK** が必要です：

```bash
dotnet build AccountManager.slnx -c Release
dotnet publish src/AccountManager.Core/AccountManager.Core.csproj -c Release -r linux-x64 -p:SelfContained=false
docker build -t accountmanager:local .
```

---

## ライセンス

[GNU General Public License v3.0 (GPL-3.0)](LICENSE) ライセンスの下で公開されています。
