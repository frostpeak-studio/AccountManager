# AccountManager

[English](README.md) | [Español](README_ES.md) | **Deutsch** | [Français](README_FR.md) | [Русский](README_RU.md) | [简体中文](README_CN.md) | [繁體中文](README_TW.md) | [日本語](README_JP.md) | [한국어](README_KR.md)

Ein selbstgehosteter, White-Label-fähiger **OAuth 2.0 / OpenID Connect (OIDC)** Identity Provider und Single-Sign-On (SSO)-Server auf Basis von **.NET 10** und **SQLite**. Verfügbar als **Docker-Container** und **Windows-Desktop-App** – sofort einsatzbereit ohne externe Datenbank.

## Hauptfunktionen

- **Moderne Authentifizierung & Kontosicherheit**
  - Anmeldung per E-Mail / Benutzername & Passwort, Bestätigungscodes bei der Registrierung
  - Unterstützung für **Passkeys (WebAuthn)**, **Authenticator-Apps (TOTP)** und **Zwei-Faktor-Authentifizierung (2FA)**
  - Geräteverwaltung mit Remote-Abmeldung sowie Sicherheits-Aktivitätsprotokoll
- **Standard-OAuth 2.0 / OIDC SSO**
  - Integrierte Endpunkte für Discovery, JWKS, Authorize, Token, UserInfo und Revocation
  - Vertrauliche Clients und **PKCE-Public-Clients**, inkl. dynamischer RFC-8252-Loopback-Ports (`127.0.0.1` / `localhost`)
- **Physische Zwei-Port-Trennung & installierbare PWA**
  - **Besucherpanel (Standard `50000`)** und **Admin-Panel (Standard `50001`)** laufen getrennt auf eigenen Ports
  - Das Admin-Panel nutzt die integrierte OAuth-App `admindashboard`, lässt nur Administratoren zu und lässt sich als **SSO Dashboard** PWA installieren
  - Rollenschutz: Administratoren können sich nicht selbst herabstufen und erst nach Herabstufung durch einen anderen Administrator gelöscht werden
- **White-Label & 9 Sprachen**
  - Eigener Markenname und Website-Icon (Favicon `.ico` / `.png`)
  - Live-Farbeditor für Hell-/Dunkelmodus (6-/8-stelliges `#Hex` mit Transparenz, `rgb/rgba`) und globaler Eckenradius
  - Eigener SMTP-Server, HTML-E-Mail-Farben, Benachrichtigungstypen und Markdown-Datenschutzrichtlinien in 9 Sprachen
- **Getrennter Kernel & Desktop-Client**
  - Unter Windows läuft `FrostPeak-AccountManager-core.exe` im Hintergrund und `FrostPeak-AccountManager.exe` dient als optionale Oberfläche; unter Linux / Docker läuft der schlanke Headless-Kernel direkt

---

## Schnellstart

### Option 1: Docker Ein-Klick-Installer (Empfohlen)

Unterstützt `linux/amd64` und `linux/arm64`:

```bash
curl -fsSL https://raw.githubusercontent.com/frostpeak-studio/AccountManager/main/install.sh | bash
```

### Option 2: Docker Compose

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
      - TZ=Europe/Berlin
      - AM_DATA_DIR=/data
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
  -e TZ=Europe/Berlin \
  -e AM_ADMIN_BASE_URL=http://<SERVER_IP>:50001 \
  ghcr.io/frostpeak-studio/accountmanager:latest
```

### Option 4: Windows Desktop / Windows Server Core

1. Windows-Archiv unter [Releases](https://github.com/frostpeak-studio/AccountManager/releases) herunterladen und entpacken.
2. **Windows Desktop**: `FrostPeak-AccountManager.exe` starten. Sowohl das Besucherpanel (`50000`) als auch das Web-Admin-Panel (`50001`) sind standardmäßig aktiviert; bei Bedarf kann **Admin-Panel aktivieren** unter **Konfiguration** deaktiviert werden.
3. **Windows Server Core (Headless)**: `FrostPeak-AccountManager-core.exe` benötigt keine GUI und läuft eigenständig ohne `FrostPeak-AccountManager.exe` – beide Panels (`50000` & `50001`) sind sofort einsatzbereit.

---

## Ersteinrichtung & Regeln für öffentlichen Zugriff

- **Zuerst HTTPS einrichten**: Der Server erzwingt kein HTTPS, aber **bei öffentlichem Betrieb muss vor dem ersten Aufruf ein Reverse-Proxy mit HTTPS eingerichtet sein** (Passkeys/WebAuthn erfordern HTTPS und der erste Aufruf legt das automatisch registrierte Schema fest).
- **Ersten Administrator anlegen** (nach dem Start zeitnah durchführen): Öffne das Admin-Panel (z. B. `https://admin.example.com`) für die automatische Ersteinrichtung bei 0 Konten, oder registriere das erste Konto im Besucherpanel (**das erste registrierte Konto wird automatisch Administrator**).
- **Automatische Callback-Registrierung (`admindashboard`)**: Beim ersten OAuth-Login über eine nicht-lokale Adresse wird `/api/admin/v1/auth/oauth/callback` automatisch zu `admindashboard` hinzugefügt und danach **gesperrt**. Eine erneute automatische Registrierung erfolgt nur, wenn **Öffentlichen Zugriff erlauben** aktiv ist und nur noch Loopback-Adressen (`127.0.0.1` / `localhost` / `::1`) in der Liste stehen.

---

## Umgebungsvariablen (Docker / Erststart)

| Variable | Standard | Beschreibung |
| :--- | :--- | :--- |
| `AM_DATA_DIR` | Docker: `/data`<br>Lokal: `./data` | Persistentes Datenverzeichnis |
| `AM_PORT` | `50000` | Initialer Besucherpanel-Port |
| `AM_ADMIN_PORT` | `50001` | Initialer Admin-Panel-Port |
| `AM_PUBLIC_BASE_URL` | Leer (Auto) | Öffentliche Basis-URL (OIDC Issuer) |
| `AM_ADMIN_BASE_URL` | Leer | Admin-Panel-URL(s), werden automatisch zu den `admindashboard` Redirect-URIs hinzugefügt |
| `AM_LANGUAGE` | Auto / `en-US` | Standard-Serversprache (z. B. `de-DE`, `en-US`) |
| `AM_BRAND_NAME` | `FrostPeak` | Standard-Markenname |
| `TZ` | `UTC` | Zeitzone des Containers |

---

## OIDC / OAuth 2.0 Endpunkte

| Zweck | Pfad |
| :--- | :--- |
| OpenID Connect Discovery | `/.well-known/openid-configuration` |
| JWKS | `/.well-known/jwks.json` |
| Autorisierung | `/oauth/authorize` |
| Token | `/api/v1/oauth/token` |
| UserInfo | `/api/v1/oauth/userinfo` |
| Widerruf (Revocation) | `/api/v1/oauth/revoke` |

---

## Aus dem Quellcode erstellen

Benötigt **.NET 10 SDK**:

```bash
dotnet build AccountManager.slnx -c Release
dotnet publish src/AccountManager.Core/AccountManager.Core.csproj -c Release -r linux-x64 -p:SelfContained=false
docker build -t accountmanager:local .
```

---

## Lizenz

Lizenziert unter der [GNU General Public License v3.0 (GPL-3.0)](LICENSE).
