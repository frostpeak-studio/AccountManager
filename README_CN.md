# AccountManager

[English](README.md) | [Español](README_ES.md) | [Deutsch](README_DE.md) | [Français](README_FR.md) | [Русский](README_RU.md) | **简体中文** | [繁體中文](README_TW.md) | [日本語](README_JP.md) | [한국어](README_KR.md)

自托管、可白标化的 **OAuth 2.0 / OpenID Connect (OIDC)** 统一身份认证与单点登录（SSO）服务，基于 **.NET 10** 与 **SQLite** 构建，提供 **Docker 容器版** 与 **Windows 桌面版**，开箱即用、零外部数据库依赖。

## 核心特性

- **现代身份认证与账户安全**
  - 支持邮箱 / 用户名密码登录、注册邮箱验证码
  - 支持 **Passkeys（WebAuthn 通行密钥）**、**身份验证器（TOTP）** 与 **两步验证（2FA）**
  - 登录设备管理（按设备分组查看与远程下线）、近期安全性活动审计记录
- **标准 OAuth 2.0 / OIDC 单点登录**
  - 内置标准 OIDC Discovery、JWKS、Authorize、Token、UserInfo、Revocation 端点
  - 支持机密客户端与 **PKCE 公开客户端**，原生兼容 RFC 8252 回环地址（`127.0.0.1` / `localhost`）动态端口回调，适合桌面端与移动端 App 接入
- **物理双端口隔离 & 可安装 PWA 管理后台**
  - **访客面板（默认 `50000`）** 与 **管理面板（默认 `50001`）** 物理分端口监听，访客端口不暴露任何管理接口
  - 管理后台通过内置 `admindashboard` 应用走 OAuth 登录，自动校验管理员权限，并支持作为 **SSO Dashboard** PWA 安装到桌面或手机
  - 内置权限防误操作机制：管理员无法自行降级，且管理员账户需先由其他管理员降级后才可删除
- **深度白标化与多语言**
  - 自定义品牌名称、网站图标（Favicon，支持 `.ico` / `.png`）
  - 实时调节网页深浅色配色（支持 6/8 位 `#Hex` 透明度与 `rgb/rgba`）与全局圆角，修改后同步生效于访客端与管理后台
  - 自定义 SMTP 发件服务器、HTML 邮件外观配色、分类型安全通知邮件与直达路径
  - 内置 9 国语言界面及可编辑的 Markdown 隐私政策与用户协议
- **内核与桌面端分离**
  - Windows 下 `FrostPeak-AccountManager-core.exe` 静默常驻运行，`FrostPeak-AccountManager.exe` 仅作为可选桌面管理窗口与托盘控制器；Linux / Docker 直接运行轻量无头内核

---

## 快速开始

### 方式一：Docker 一键安装脚本（推荐）

支持 `linux/amd64` 与 `linux/arm64` 多架构：

```bash
curl -fsSL https://raw.githubusercontent.com/frostpeak-studio/AccountManager/main/install.sh | bash
```

脚本会自动检测 Docker 环境，引导填写安装目录、端口与访问地址，生成 `docker-compose.yml` 并拉起服务。

### 方式二：Docker Compose

```yaml
services:
  accountmanager:
    image: ghcr.io/frostpeak-studio/accountmanager:latest
    container_name: accountmanager
    restart: unless-stopped
    ports:
      - "50000:50000" # 访客面板（用户门户 / OIDC）
      - "50001:50001" # 管理面板（仅本机访问可改为 127.0.0.1:50001:50001）
    volumes:
      - ./data:/data
    environment:
      - TZ=Asia/Shanghai
      - AM_DATA_DIR=/data
      # 反向代理或公网部署时建议配置：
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
  -e TZ=Asia/Shanghai \
  -e AM_ADMIN_BASE_URL=http://<服务器IP或域名>:50001 \
  ghcr.io/frostpeak-studio/accountmanager:latest
```

### 方式四：Windows 桌面版 / Windows Server Core

1. 前往 [Releases](https://github.com/frostpeak-studio/AccountManager/releases) 下载 Windows 发布压缩包并解压。
2. **Windows 桌面版**：运行 `FrostPeak-AccountManager.exe`（会自动拉起同目录的 `FrostPeak-AccountManager-core.exe` 内核）。默认同时开启访客面板（`50000`）与网页管理后台（`50001`），如不需要网页管理后台，可在桌面端「配置」页取消勾选 **启用管理员面板**。
3. **Windows Server Core（无桌面环境）**：`FrostPeak-AccountManager-core.exe` 无任何图形界面依赖，无需运行桌面窗口即可直接独立启动，开箱即用访客面板（`50000`）与网页管理后台（`50001`）。

---

## 首次初始化与公网访问规则

- **务必先配置 HTTPS 再访问**：程序自身不做强制 HTTPS 检查（方便内网与反代部署），但**公网部署请务必先配置好反向代理与 HTTPS 再进行首次访问**——浏览器使用 Passkeys（通行密钥）本身要求 HTTPS，同时首次访问协议也会决定自动登记的回调地址协议。
- **创建首个管理员账户**（公网部署后请尽快完成，避免被他人抢注）：
  - **方式 A（推荐，直接初始化）**：直接访问管理面板公网地址（如 `https://admin.example.com`）。系统检测到当前为 0 账户时会自动显示初始化页面，创建第一个管理员并直接登录（创建完成后初始化入口自动永久关闭）。
  - **方式 B（访客端注册）**：先访问访客面板公网地址注册第一个账户（**第一个注册的账户会自动成为管理员**），随后访问管理面板即可通过 OAuth 登录进入后台。
- **管理面板 OAuth 回调自动登记规则（`admindashboard`）**：
  - 首次通过非回环地址访问管理面板发起 `admindashboard` OAuth 登录时，程序会自动将该管理面板回调地址（`/api/admin/v1/auth/oauth/callback`）写入 `admindashboard` 的允许回调清单，**登记后自动锁定，后续不再自动添加**。
  - 只有在已开启 **允许公网访问** 且回调清单中**仅剩回环地址（`127.0.0.1` / `localhost` / `::1`）**时，才会再次触发自动登记（例如更换域名时，只需先删除旧公网回调地址再访问新域名即可重新自动绑定）；也可通过环境变量 `AM_ADMIN_BASE_URL` 预先指定。

---

## 环境变量（Docker / 首次初始化）

| 变量名 | 默认值 | 说明 |
| :--- | :--- | :--- |
| `AM_DATA_DIR` | Docker: `/data`<br>本地: `./data` | 持久化数据目录（数据库、配置、OIDC 密钥、自定义图标、隐私政策） |
| `AM_PORT` | `50000` | 首次初始化时的访客面板端口 |
| `AM_ADMIN_PORT` | `50001` | 首次初始化时的管理面板端口 |
| `AM_PUBLIC_BASE_URL` | 空（自动推导） | 访客端对外公网地址（OIDC Issuer，如 `https://account.example.com`） |
| `AM_ADMIN_BASE_URL` | 空 | 管理面板对外访问地址，自动追加至内置 `admindashboard` OAuth 回调白名单（支持逗号分隔多个地址） |
| `AM_LANGUAGE` | 自动检测 / `en-US` | 首次初始化时的服务端默认语言（如 `zh-CN`、`en-US`） |
| `AM_BRAND_NAME` | `FrostPeak` | 首次初始化时的默认品牌名称 |
| `TZ` | `UTC` | 容器时区（如 `Asia/Shanghai`） |

---

## OIDC / OAuth 2.0 端点

假设访客面板地址为 `https://account.example.com`：

| 用途 | 路径 |
| :--- | :--- |
| OpenID Connect Discovery | `/.well-known/openid-configuration` |
| JWKS 公钥集 | `/.well-known/jwks.json` |
| 授权页（Authorize） | `/oauth/authorize` |
| 令牌端点（Token） | `/api/v1/oauth/token` |
| 用户信息（UserInfo） | `/api/v1/oauth/userinfo` |
| 令牌吊销（Revoke） | `/api/v1/oauth/revoke` |

---

## 从源码构建

需要安装 **.NET 10 SDK**：

```bash
# 编译整个解决方案（Windows）
dotnet build AccountManager.slnx -c Release

# 仅发布 Linux 跨平台内核
dotnet publish src/AccountManager.Core/AccountManager.Core.csproj -c Release -r linux-x64 -p:SelfContained=false

# 本地构建 Docker 镜像
docker build -t accountmanager:local .
```

---

## 开源协议

本项目基于 [GNU General Public License v3.0 (GPL-3.0)](LICENSE) 开源。
