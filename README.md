# AccountManager

**English** | [Español](README_ES.md) | [Deutsch](README_DE.md) | [Français](README_FR.md) | [Русский](README_RU.md) | [简体中文](README_CN.md) | [繁體中文](README_TW.md) | [日本語](README_JP.md) | [한국어](README_KR.md)

A self-hosted, white-label **OAuth 2.0 / OpenID Connect (OIDC)** identity provider and Single Sign-On (SSO) server built with **.NET 10** and **SQLite**. Available as both a **Docker container** and a **Windows Desktop** application — ready out of the box with zero external database dependencies.

## Features

- **Modern Authentication & Account Security**
  - Email / username + password sign-in and email verification codes for registration
  - **Passkeys (WebAuthn)**, **Authenticator Apps (TOTP)**, and **Two-Step Verification (2FA)**
  - Signed-in device management (grouped by device type with remote revocation) and security activity audit log
- **Standard OAuth 2.0 / OIDC SSO**
  - Built-in OIDC Discovery, JWKS, Authorize, Token, UserInfo, and Revocation endpoints
  - Supports confidential clients and **PKCE public clients**, with RFC 8252 loopback (`127.0.0.1` / `localhost`) dynamic port matching for desktop and mobile apps
- **Physical Dual-Port Isolation & Installable PWA Admin Panel**
  - **Visitor Panel (default `50000`)** and **Admin Panel (default `50001`)** listen on separate ports; no admin endpoints are ever exposed on the visitor port
  - Admin Panel authenticates via the built-in `admindashboard` OAuth client, automatically restricts access to administrators, and can be installed as an **SSO Dashboard** PWA
  - Built-in safeguards: administrators cannot demote themselves, and admin accounts must be demoted by another administrator before deletion
- **White-Label Customization & Localization**
  - Custom brand name and website icon (Favicon, `.ico` / `.png`)
  - Live light/dark theme color editor (supports 6/8-digit `#Hex` alpha and `rgb/rgba`) and global corner radius — changes apply immediately to both Visitor and Admin panels
  - Custom SMTP server, HTML email color palette, per-event security notification toggles and direct links
  - Built-in 9-language UI and editable multi-language Markdown Privacy Policy & User Agreement
- **Decoupled Core & Desktop UI**
  - On Windows, `FrostPeak-AccountManager-core.exe` runs silently in the background while `FrostPeak-AccountManager.exe` serves as an optional desktop manager and tray controller; on Linux / Docker, the lightweight headless core runs directly

---

## Quick Start

### Option 1: Docker One-Click Installer (Recommended)

Supports `linux/amd64` and `linux/arm64`:

```bash
curl -fsSL https://raw.githubusercontent.com/frostpeak-studio/AccountManager/main/install.sh | bash
```

The script checks Docker availability, prompts for install directory, ports, and URLs, generates `docker-compose.yml`, and starts the container.

### Option 2: Docker Compose

```yaml
services:
  accountmanager:
    image: ghcr.io/frostpeak-studio/accountmanager:latest
    container_name: accountmanager
    restart: unless-stopped
    ports:
      - "50000:50000" # Visitor Panel (User Portal / OIDC)
      - "50001:50001" # Admin Panel (use 127.0.0.1:50001:50001 for local-only access)
    volumes:
      - ./data:/data
    environment:
      - TZ=UTC
      - AM_DATA_DIR=/data
      # Recommended when behind a reverse proxy or public domain:
      # - AM_PUBLIC_BASE_URL=https://account.example.com
      # - AM_ADMIN_BASE_URL=https://admin.example.com
```

```bash
docker compose up -d
```

### Option 3: `docker run`

```bash
docker run -d \
  --name accountmanager \
  --restart unless-stopped \
  -p 50000:50000 \
  -p 50001:50001 \
  -v $(pwd)/data:/data \
  -e TZ=UTC \
  -e AM_ADMIN_BASE_URL=http://<YOUR_SERVER_IP>:50001 \
  ghcr.io/frostpeak-studio/accountmanager:latest
```

### Option 4: Windows Desktop / Windows Server Core

1. Download and extract the Windows archive from [Releases](https://github.com/frostpeak-studio/AccountManager/releases).
2. **Windows Desktop**: Run `FrostPeak-AccountManager.exe` (automatically launches `FrostPeak-AccountManager-core.exe` in the same folder). Both the Visitor Panel (`50000`) and Web Admin Panel (`50001`) are enabled by default; if you do not need the Web Admin Panel, you can disable **Enable Admin Panel** in the **Configuration** tab.
3. **Windows Server Core (Headless)**: `FrostPeak-AccountManager-core.exe` has zero GUI dependencies and can run standalone without `FrostPeak-AccountManager.exe`, with both the Visitor Panel (`50000`) and Web Admin Panel (`50001`) enabled out of the box.

---

## First-Run Initialization & Public Access Rules

- **Configure HTTPS First**: The server itself does not enforce HTTPS (to keep LAN and reverse-proxy setups flexible), but **for any public deployment you must configure your reverse proxy with HTTPS before your first visit** — browsers also require HTTPS for Passkeys (WebAuthn), and the first visit determines the auto-registered callback scheme.
- **Create the First Administrator Account** (complete promptly after public deployment to prevent unauthorized registration):
  - **Admin Panel Direct Init (Recommended)**: Open your Admin Panel URL (e.g. `https://admin.example.com`). When 0 accounts exist, an initialization screen appears automatically to create the first administrator and sign you in (permanently disabled once created).
  - **Or Visitor Panel Registration**: Register the first account on the Visitor Panel — **the first registered account automatically becomes an administrator**, after which visiting the Admin Panel signs you in via OAuth.
- **Automatic Admin Callback Registration (`admindashboard`)**:
  - When an unauthenticated public visit to the Admin Panel initiates OAuth login for `admindashboard`, the server automatically appends that Admin Panel callback URL (`/api/admin/v1/auth/oauth/callback`) to `admindashboard`'s allowed Redirect URIs and **locks** auto-registration afterwards.
  - Subsequent visits from other domains will not be auto-added. Auto-registration only triggers again if **Allow Public Access** is enabled **and** only loopback callback URIs (`127.0.0.1` / `localhost` / `::1`) remain in `admindashboard` (for example, after you remove the old public URI when migrating domains). You can also pre-register URLs anytime via `AM_ADMIN_BASE_URL`.

---

## Environment Variables (Docker / First-Run)

| Variable | Default | Description |
| :--- | :--- | :--- |
| `AM_DATA_DIR` | Docker: `/data`<br>Local: `./data` | Persistent data directory (SQLite DB, config, OIDC keys, custom favicon, policies) |
| `AM_PORT` | `50000` | Initial Visitor Panel port |
| `AM_ADMIN_PORT` | `50001` | Initial Admin Panel port |
| `AM_PUBLIC_BASE_URL` | Empty (auto) | Public base URL for Visitor Panel / OIDC Issuer (e.g. `https://account.example.com`) |
| `AM_ADMIN_BASE_URL` | Empty | Admin Panel base URL(s) appended to `admindashboard` OAuth redirect URIs (comma-separated) |
| `AM_LANGUAGE` | Auto / `en-US` | Initial server default language (e.g. `en-US`, `zh-CN`) |
| `AM_BRAND_NAME` | `FrostPeak` | Initial brand name |
| `TZ` | `UTC` | Container timezone |

---

## OIDC / OAuth 2.0 Endpoints

Assuming Visitor Panel base URL `https://account.example.com`:

| Purpose | Path |
| :--- | :--- |
| OpenID Connect Discovery | `/.well-known/openid-configuration` |
| JWKS | `/.well-known/jwks.json` |
| Authorization Endpoint | `/oauth/authorize` |
| Token Endpoint | `/api/v1/oauth/token` |
| UserInfo Endpoint | `/api/v1/oauth/userinfo` |
| Revocation Endpoint | `/api/v1/oauth/revoke` |

---

## Build from Source

Requires **.NET 10 SDK**:

```bash
# Build full solution (Windows)
dotnet build AccountManager.slnx -c Release

# Publish cross-platform Linux core
dotnet publish src/AccountManager.Core/AccountManager.Core.csproj -c Release -r linux-x64 -p:SelfContained=false

# Build Docker image locally
docker build -t accountmanager:local .
```

---

## License

Licensed under the [GNU General Public License v3.0 (GPL-3.0)](LICENSE).
