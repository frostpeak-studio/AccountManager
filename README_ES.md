# AccountManager

[English](README.md) | **Español** | [Deutsch](README_DE.md) | [Français](README_FR.md) | [Русский](README_RU.md) | [简体中文](README_CN.md) | [繁體中文](README_TW.md) | [日本語](README_JP.md) | [한국어](README_KR.md)

Proveedor de identidad **OAuth 2.0 / OpenID Connect (OIDC)** y servidor de inicio de sesión único (SSO) autoalojado y personalizable (marca blanca), desarrollado con **.NET 10** y **SQLite**. Disponible en versión **Docker** y **Windows Desktop**, listo para usar sin bases de datos externas.

## Características principales

- **Autenticación moderna y seguridad de cuentas**
  - Inicio de sesión con correo o usuario y contraseña, verificación por código en el registro
  - Soporte para **Passkeys (WebAuthn)**, **aplicaciones autenticadoras (TOTP)** y **verificación en dos pasos (2FA)**
  - Gestión de dispositivos activos con cierre de sesión remoto y registro de actividad de seguridad
- **OAuth 2.0 / OIDC estándar**
  - Endpoints integrados: Discovery, JWKS, Authorize, Token, UserInfo y Revocation
  - Compatible con clientes confidenciales y **clientes públicos PKCE**, incluyendo puertos dinámicos loopback RFC 8252 (`127.0.0.1` / `localhost`)
- **Aislamiento físico en dos puertos y panel PWA instalable**
  - **Panel de visitantes (por defecto `50000`)** y **Panel de administración (por defecto `50001`)** en puertos independientes
  - El panel de administración inicia sesión mediante la app OAuth integrada `admindashboard`, restringe el acceso a administradores y se puede instalar como PWA (**SSO Dashboard**)
  - Protección de roles: un administrador no puede degradarse a sí mismo ni ser eliminado sin ser degradado primero por otro administrador
- **Personalización total y 9 idiomas**
  - Nombre de marca e icono (Favicon `.ico` / `.png`) personalizables
  - Editor en vivo de colores claro/oscuro (`#Hex` de 6/8 dígitos con transparencia y `rgb/rgba`) y radio de bordes global
  - Servidor SMTP, paleta de colores de correos HTML, tipos de notificación y política de privacidad en Markdown en 9 idiomas
- **Núcleo separado del escritorio**
  - En Windows, `FrostPeak-AccountManager-core.exe` se ejecuta en segundo plano y `FrostPeak-AccountManager.exe` actúa como interfaz opcional; en Linux / Docker el núcleo funciona sin entorno gráfico

---

## Inicio rápido

### Opción 1: Instalador rápido Docker (Recomendado)

Compatible con `linux/amd64` y `linux/arm64`:

```bash
curl -fsSL https://raw.githubusercontent.com/frostpeak-studio/AccountManager/main/install.sh | bash
```

### Opción 2: Docker Compose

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
      - TZ=UTC
      - AM_DATA_DIR=/data
      # - AM_PUBLIC_BASE_URL=https://account.example.com
      # - AM_ADMIN_BASE_URL=https://admin.example.com
```

```bash
docker compose up -d
```

### Opción 3: `docker run`

```bash
docker run -d \
  --name accountmanager \
  --restart unless-stopped \
  -p 50000:50000 \
  -p 50001:50001 \
  -v $(pwd)/data:/data \
  -e TZ=UTC \
  -e AM_ADMIN_BASE_URL=http://<IP_DEL_SERVIDOR>:50001 \
  ghcr.io/frostpeak-studio/accountmanager:latest
```

### Opción 4: Windows Desktop / Windows Server Core

1. Descarga y descomprime el paquete para Windows desde [Releases](https://github.com/frostpeak-studio/AccountManager/releases).
2. **Windows Desktop**: Ejecuta `FrostPeak-AccountManager.exe`. Tanto el panel de visitantes (`50000`) como el panel web de administración (`50001`) vienen habilitados por defecto; si no lo necesitas, puedes desactivar **Habilitar panel de administración** en la pestaña **Configuración**.
3. **Windows Server Core (sin GUI)**: `FrostPeak-AccountManager-core.exe` no depende de ninguna interfaz gráfica y puede ejecutarse de forma independiente sin `FrostPeak-AccountManager.exe`, con ambos paneles (`50000` y `50001`) activos de inmediato.

---

## Inicialización inicial y reglas de acceso público

- **Configura HTTPS primero**: El servidor no bloquea HTTP (para facilitar entornos locales o proxy inverso), pero **en despliegues públicos debes configurar HTTPS antes de la primera visita** (Passkeys/WebAuthn requieren HTTPS y la primera visita define el esquema registrado automáticamente).
- **Crea el primer administrador** (hazlo cuanto antes tras el despliegue): abre el panel de administración (ej. `https://admin.example.com`) para usar la pantalla de inicialización automática (cuando hay 0 cuentas), o registra la primera cuenta en el panel de visitantes (**la primera cuenta registrada es administradora automáticamente**).
- **Registro automático de callback (`admindashboard`)**: En el primer inicio de sesión OAuth desde una dirección pública, la URL `/api/admin/v1/auth/oauth/callback` se añade automáticamente a `admindashboard` y **queda bloqueada** para evitar adiciones futuras. Solo volverá a registrarse automáticamente si **Permitir acceso público** está activo y solo quedan direcciones loopback (`127.0.0.1` / `localhost` / `::1`) en la lista.

---

## Variables de entorno (Docker / Primer inicio)

| Variable | Por defecto | Descripción |
| :--- | :--- | :--- |
| `AM_DATA_DIR` | Docker: `/data`<br>Local: `./data` | Directorio persistente de datos |
| `AM_PORT` | `50000` | Puerto inicial del panel de visitantes |
| `AM_ADMIN_PORT` | `50001` | Puerto inicial del panel de administración |
| `AM_PUBLIC_BASE_URL` | Vacío (auto) | URL pública base del panel de visitantes (OIDC Issuer) |
| `AM_ADMIN_BASE_URL` | Vacío | URL(s) del panel de administración añadidas automáticamente a las Redirect URIs de `admindashboard` |
| `AM_LANGUAGE` | Auto / `en-US` | Idioma predeterminado del servidor (ej. `es-ES`, `en-US`) |
| `AM_BRAND_NAME` | `FrostPeak` | Nombre de marca inicial |
| `TZ` | `UTC` | Zona horaria del contenedor |

---

## Endpoints OIDC / OAuth 2.0

| Propósito | Ruta |
| :--- | :--- |
| OpenID Connect Discovery | `/.well-known/openid-configuration` |
| JWKS | `/.well-known/jwks.json` |
| Autorización | `/oauth/authorize` |
| Token | `/api/v1/oauth/token` |
| UserInfo | `/api/v1/oauth/userinfo` |
| Revocación | `/api/v1/oauth/revoke` |

---

## Compilar desde el código fuente

Requiere **.NET 10 SDK**:

```bash
dotnet build AccountManager.slnx -c Release
dotnet publish src/AccountManager.Core/AccountManager.Core.csproj -c Release -r linux-x64 -p:SelfContained=false
docker build -t accountmanager:local .
```

---

## Licencia

Distribuido bajo la licencia [GNU General Public License v3.0 (GPL-3.0)](LICENSE).
