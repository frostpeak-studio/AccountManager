# AccountManager

[English](README.md) | [Español](README_ES.md) | [Deutsch](README_DE.md) | [Français](README_FR.md) | **Русский** | [简体中文](README_CN.md) | [繁體中文](README_TW.md) | [日本語](README_JP.md) | [한국어](README_KR.md)

Самостоятельно размещаемый (self-hosted) сервер единого входа **OAuth 2.0 / OpenID Connect (OIDC)** с поддержкой white-label, созданный на **.NET 10** и **SQLite**. Доступен в виде **Docker-контейнера** и **приложения для Windows**, работает из коробки без внешних баз данных.

## Основные возможности

- **Современная аутентификация и безопасность**
  - Вход по email / логину и паролю, коды подтверждения по почте при регистрации
  - Поддержка **Passkeys (WebAuthn)**, **приложений-аутентификаторов (TOTP)** и **двухэтапной аутентификации (2FA)**
  - Управление активными устройствами с удалённым выходом и журнал событий безопасности
- **Стандартный OAuth 2.0 / OIDC SSO**
  - Встроенные эндпоинты Discovery, JWKS, Authorize, Token, UserInfo и Revocation
  - Поддержка конфиденциальных и **публичных PKCE-клиентов**, включая динамические loopback-порты RFC 8252 (`127.0.0.1` / `localhost`)
- **Физическое разделение на два порта и PWA-панель**
  - **Панель посетителей (по умолчанию `50000`)** и **Панель администратора (по умолчанию `50001`)** работают на разных портах
  - Панель администратора использует встроенное OAuth-приложение `admindashboard`, пропускает только администраторов и устанавливается как PWA (**SSO Dashboard**)
  - Защита прав: администратор не может понизить сам себя, а удалить аккаунт администратора можно только после понижения другим администратором
- **Брендирование и 9 языков**
  - Настраиваемое название бренда и значок сайта (Favicon `.ico` / `.png`)
  - Настройка светлой/тёмной темы (6/8-значный `#Hex` с прозрачностью, `rgb/rgba`) и глобального радиуса скругления
  - Настройка SMTP, цветов HTML-писем, уведомлений безопасности и политики конфиденциальности в Markdown на 9 языках
- **Разделённые ядро и десктопная оболочка**
  - На Windows ядро `FrostPeak-AccountManager-core.exe` работает в фоне, а `FrostPeak-AccountManager.exe` служит опциональным окном управления; в Linux / Docker ядро работает напрямую без GUI

---

## Быстрый старт

### Вариант 1: Установка Docker в одну команду (Рекомендуется)

Поддерживаются `linux/amd64` и `linux/arm64`:

```bash
curl -fsSL https://raw.githubusercontent.com/frostpeak-studio/AccountManager/main/install.sh | bash
```

### Вариант 2: Docker Compose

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

### Вариант 3: `docker run`

```bash
docker run -d \
  --name accountmanager \
  --restart unless-stopped \
  -p 50000:50000 \
  -p 50001:50001 \
  -v $(pwd)/data:/data \
  -e TZ=UTC \
  -e AM_ADMIN_BASE_URL=http://<IP_СЕРВЕРА>:50001 \
  ghcr.io/frostpeak-studio/accountmanager:latest
```

### Вариант 4: Windows Desktop / Windows Server Core

1. Скачайте и распакуйте архив для Windows со страницы [Releases](https://github.com/frostpeak-studio/AccountManager/releases).
2. **Windows Desktop**: Запустите `FrostPeak-AccountManager.exe`. Панель посетителей (`50000`) и веб-панель администратора (`50001`) включены по умолчанию; при необходимости веб-панель можно отключить на вкладке **Настройки**.
3. **Windows Server Core (без GUI)**: `FrostPeak-AccountManager-core.exe` не требует GUI и работает автономно без `FrostPeak-AccountManager.exe`, сразу открывая обе панели (`50000` и `50001`).

---

## Первоначальная настройка и правила публичного доступа

- **Сначала настройте HTTPS**: Сервер не принуждает к HTTPS, но **при публичном размещении обязательно настройте обратный прокси с HTTPS до первого визита** (Passkeys/WebAuthn требуют HTTPS, а первый визит фиксирует протокол callback-адреса).
- **Создайте первого администратора** (сразу после запуска): откройте панель администратора (напр. `https://admin.example.com`) — при 0 аккаунтах откроется страница инициализации; либо зарегистрируйте первый аккаунт на панели посетителей (**первый зарегистрированный аккаунт автоматически становится администратором**).
- **Авторегистрация callback (`admindashboard`)**: При первом публичном OAuth-входе адрес `/api/admin/v1/auth/oauth/callback` автоматически добавляется в `admindashboard` и **блокируется** от дальнейших автодобавлений. Повторная авторегистрация сработает только если включён **Публичный доступ** и в списке остались только loopback-адреса (`127.0.0.1` / `localhost` / `::1`).

---

## Переменные окружения (Docker / Первый запуск)

| Переменная | По умолчанию | Описание |
| :--- | :--- | :--- |
| `AM_DATA_DIR` | Docker: `/data`<br>Локально: `./data` | Каталог хранения данных |
| `AM_PORT` | `50000` | Начальный порт панели посетителей |
| `AM_ADMIN_PORT` | `50001` | Начальный порт панели администратора |
| `AM_PUBLIC_BASE_URL` | Пусто (авто) | Публичный базовый URL (OIDC Issuer) |
| `AM_ADMIN_BASE_URL` | Пусто | URL панели администратора для автоматического добавления в Redirect URI приложения `admindashboard` |
| `AM_LANGUAGE` | Авто / `en-US` | Язык сервера по умолчанию (напр. `ru-RU`, `en-US`) |
| `AM_BRAND_NAME` | `FrostPeak` | Название бренда по умолчанию |
| `TZ` | `UTC` | Часовой пояс контейнера |

---

## Эндпоинты OIDC / OAuth 2.0

| Назначение | Путь |
| :--- | :--- |
| OpenID Connect Discovery | `/.well-known/openid-configuration` |
| JWKS | `/.well-known/jwks.json` |
| Авторизация | `/oauth/authorize` |
| Токен | `/api/v1/oauth/token` |
| UserInfo | `/api/v1/oauth/userinfo` |
| Отзыв токена | `/api/v1/oauth/revoke` |

---

## Сборка из исходников

Требуется **.NET 10 SDK**:

```bash
dotnet build AccountManager.slnx -c Release
dotnet publish src/AccountManager.Core/AccountManager.Core.csproj -c Release -r linux-x64 -p:SelfContained=false
docker build -t accountmanager:local .
```

---

## Лицензия

Распространяется под лицензией [GNU General Public License v3.0 (GPL-3.0)](LICENSE).
