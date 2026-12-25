# AccountManager

[English](README.md) | [Español](README_ES.md) | [Deutsch](README_DE.md) | **Français** | [Русский](README_RU.md) | [简体中文](README_CN.md) | [繁體中文](README_TW.md) | [日本語](README_JP.md) | [한국어](README_KR.md)

Fournisseur d'identité **OAuth 2.0 / OpenID Connect (OIDC)** et serveur SSO auto-hébergé en marque blanche, construit avec **.NET 10** et **SQLite**. Disponible en version **Docker** et **Windows Desktop**, prêt à l'emploi sans base de données externe.

## Fonctionnalités principales

- **Authentification moderne et sécurité du compte**
  - Connexion par e-mail / identifiant et mot de passe, vérification par code à l'inscription
  - Prise en charge des **Passkeys (WebAuthn)**, **applications d'authentification (TOTP)** et **validation en deux étapes (2FA)**
  - Gestion des appareils connectés avec déconnexion à distance et journal d'activité de sécurité
- **OAuth 2.0 / OIDC standard**
  - Points de terminaison intégrés : Discovery, JWKS, Authorize, Token, UserInfo et Revocation
  - Clients confidentiels et **clients publics PKCE**, avec prise en charge RFC 8252 des ports loopback dynamiques (`127.0.0.1` / `localhost`)
- **Séparation physique sur deux ports et PWA installable**
  - **Panneau visiteur (`50000` par défaut)** et **Panneau d'administration (`50001` par défaut)** sur deux ports distincts
  - Authentification du panneau d'administration via l'application OAuth intégrée `admindashboard`, accès réservé aux administrateurs, installable en PWA (**SSO Dashboard**)
  - Garde-fous intégrés : un administrateur ne peut pas se rétrograder lui-même ni être supprimé tant qu'un autre administrateur ne l'a pas rétrogradé
- **Marque blanche et 9 langues**
  - Nom de marque et icône du site (Favicon `.ico` / `.png`) personnalisables
  - Éditeur de thème clair/sombre (`#Hex` 6/8 chiffres avec opacité, `rgb/rgba`) et rayon global des coins
  - Serveur SMTP, couleurs des e-mails HTML, notifications par événement et politique de confidentialité Markdown en 9 langues
- **Noyau et interface bureau séparés**
  - Sous Windows, `FrostPeak-AccountManager-core.exe` tourne silencieusement et `FrostPeak-AccountManager.exe` sert de fenêtre optionnelle ; sous Linux / Docker, le noyau léger fonctionne directement sans interface graphique

---

## Démarrage rapide

### Option 1 : Script d'installation Docker en un clic (Recommandé)

Compatible `linux/amd64` et `linux/arm64` :

```bash
curl -fsSL https://raw.githubusercontent.com/frostpeak-studio/AccountManager/main/install.sh | bash
```

### Option 2 : Docker Compose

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
      - TZ=Europe/Paris
      - AM_DATA_DIR=/data
      # - AM_PUBLIC_BASE_URL=https://account.example.com
      # - AM_ADMIN_BASE_URL=https://admin.example.com
```

```bash
docker compose up -d
```

### Option 3 : `docker run`

```bash
docker run -d \
  --name accountmanager \
  --restart unless-stopped \
  -p 50000:50000 \
  -p 50001:50001 \
  -v $(pwd)/data:/data \
  -e TZ=Europe/Paris \
  -e AM_ADMIN_BASE_URL=http://<IP_DU_SERVEUR>:50001 \
  ghcr.io/frostpeak-studio/accountmanager:latest
```

### Option 4 : Windows Desktop / Windows Server Core

1. Téléchargez et extrayez l'archive Windows depuis [Releases](https://github.com/frostpeak-studio/AccountManager/releases).
2. **Windows Desktop** : Lancez `FrostPeak-AccountManager.exe`. Le panneau visiteur (`50000`) et le panneau d'administration web (`50001`) sont activés par défaut ; vous pouvez décocher **Activer le panneau d'administration** dans **Configuration** si vous n'en avez pas besoin.
3. **Windows Server Core (sans interface graphique)** : `FrostPeak-AccountManager-core.exe` fonctionne seul sans `FrostPeak-AccountManager.exe`, avec les deux panneaux (`50000` et `50001`) activés immédiatement.

---

## Initialisation et règles d'accès public

- **Configurez HTTPS avant la première visite** : Le serveur n'impose pas HTTPS, mais **en déploiement public vous devez configurer un reverse proxy HTTPS avant d'y accéder** (Passkeys/WebAuthn exigent HTTPS et la première visite détermine le schéma enregistré).
- **Créez le premier administrateur** (rapidement après déploiement) : ouvrez le panneau d'administration (ex. `https://admin.example.com`) pour l'écran d'initialisation automatique (0 compte), ou inscrivez le premier compte sur le panneau visiteur (**le premier compte inscrit devient automatiquement administrateur**).
- **Enregistrement automatique du callback (`admindashboard`)** : Lors de la première connexion OAuth publique, l'URL `/api/admin/v1/auth/oauth/callback` est ajoutée automatiquement à `admindashboard` puis **verrouillée**. L'auto-enregistrement ne se redéclenche que si **Autoriser l'accès public** est activé et qu'il ne reste que des adresses loopback (`127.0.0.1` / `localhost` / `::1`) dans la liste.

---

## Variables d'environnement (Docker / Premier démarrage)

| Variable | Par défaut | Description |
| :--- | :--- | :--- |
| `AM_DATA_DIR` | Docker : `/data`<br>Local : `./data` | Répertoire persistant des données |
| `AM_PORT` | `50000` | Port initial du panneau visiteur |
| `AM_ADMIN_PORT` | `50001` | Port initial du panneau d'administration |
| `AM_PUBLIC_BASE_URL` | Vide (auto) | URL publique de base (Émetteur OIDC) |
| `AM_ADMIN_BASE_URL` | Vide | URL(s) du panneau d'administration ajoutées automatiquement aux URI de redirection de `admindashboard` |
| `AM_LANGUAGE` | Auto / `en-US` | Langue par défaut du serveur (ex. `fr-FR`, `en-US`) |
| `AM_BRAND_NAME` | `FrostPeak` | Nom de marque initial |
| `TZ` | `UTC` | Fuseau horaire du conteneur |

---

## Points d'accès OIDC / OAuth 2.0

| Usage | Chemin |
| :--- | :--- |
| OpenID Connect Discovery | `/.well-known/openid-configuration` |
| JWKS | `/.well-known/jwks.json` |
| Autorisation | `/oauth/authorize` |
| Jeton (Token) | `/api/v1/oauth/token` |
| UserInfo | `/api/v1/oauth/userinfo` |
| Révocation | `/api/v1/oauth/revoke` |

---

## Compiler depuis les sources

Nécessite **.NET 10 SDK** :

```bash
dotnet build AccountManager.slnx -c Release
dotnet publish src/AccountManager.Core/AccountManager.Core.csproj -c Release -r linux-x64 -p:SelfContained=false
docker build -t accountmanager:local .
```

---

## Licence

Distribué sous licence [GNU General Public License v3.0 (GPL-3.0)](LICENSE).
