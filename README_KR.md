# AccountManager

[English](README.md) | [Español](README_ES.md) | [Deutsch](README_DE.md) | [Français](README_FR.md) | [Русский](README_RU.md) | [简体中文](README_CN.md) | [繁體中文](README_TW.md) | [日本語](README_JP.md) | **한국어**

**.NET 10** 및 **SQLite** 기반으로 구축된 셀프 호스팅 화이트라벨 **OAuth 2.0 / OpenID Connect (OIDC)** 통합 인증 및 싱글 사인온(SSO) 서버입니다. **Docker 컨테이너**와 **Windows 데스크톱** 버전을 모두 제공하며 외부 데이터베이스 없이 바로 사용할 수 있습니다.

## 주요 기능

- **최신 인증 및 계정 보안**
  - 이메일 / 사용자 이름 + 비밀번호 로그인, 회원가입 이메일 인증 코드
  - **패스키(WebAuthn)**, **인증 앱(TOTP)**, **2단계 인증(2FA)** 지원
  - 로그인된 기기 관리 및 원격 로그아웃, 보안 활동 감사 로그
- **표준 OAuth 2.0 / OIDC SSO**
  - Discovery, JWKS, Authorize, Token, UserInfo, Revocation 엔드포인트 내장
  - 기밀 클라이언트 및 **PKCE 공개 클라이언트** 지원, 데스크톱/모바일 앱을 위한 RFC 8252 루프백(`127.0.0.1` / `localhost`) 동적 포트 호환
- **물리적 이중 포트 분리 및 설치형 PWA 관리자 패널**
  - **방문자 패널(기본 `50000`)** 과 **관리자 패널(기본 `50001`)** 을 물리적으로 분리하여 운영
  - 관리자 패널은 내장 `admindashboard` OAuth 앱으로 로그인하며 관리자만 허용하고 **SSO Dashboard** PWA로 설치 가능
  - 권한 보호: 관리자는 스스로 권한을 해제할 수 없으며, 다른 관리자가 강등한 후에만 삭제 가능
- **화이트라벨 커스터마이징 및 9개 언어**
  - 브랜드 이름 및 웹사이트 아이콘(Favicon `.ico` / `.png`) 변경
  - 라이트/다크 테마 색상(투명도 지원 6/8자리 `#Hex`, `rgb/rgba`) 및 전역 모서리 둥글기 실시간 조정
  - SMTP 메일 서버, HTML 메일 색상, 알림 유형별 설정 및 9개 언어 Markdown 개인정보 처리방침 편집
- **코어와 데스크톱 분리 구조**
  - Windows에서는 `FrostPeak-AccountManager-core.exe`가 백그라운드에서 실행되고 `FrostPeak-AccountManager.exe`는 선택적 관리 창으로 동작하며, Linux / Docker에서는 경량 헤드리스 코어가 직접 실행됩니다.

---

## 빠른 시작

### 방법 1: Docker 원클릭 설치 스크립트 (권장)

`linux/amd64` 및 `linux/arm64` 지원:

```bash
curl -fsSL https://raw.githubusercontent.com/frostpeak-studio/AccountManager/main/install.sh | bash
```

### 방법 2: Docker Compose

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
      - TZ=Asia/Seoul
      - AM_DATA_DIR=/data
      # - AM_PUBLIC_BASE_URL=https://account.example.com
      # - AM_ADMIN_BASE_URL=https://admin.example.com
```

```bash
docker compose up -d
```

### 방법 3: `docker run`

```bash
docker run -d \
  --name accountmanager \
  --restart unless-stopped \
  -p 50000:50000 \
  -p 50001:50001 \
  -v $(pwd)/data:/data \
  -e TZ=Asia/Seoul \
  -e AM_ADMIN_BASE_URL=http://<서버IP>:50001 \
  ghcr.io/frostpeak-studio/accountmanager:latest
```

### 방법 4: Windows 데스크톱 / Windows Server Core

1. [Releases](https://github.com/frostpeak-studio/AccountManager/releases)에서 Windows 압축 파일을 내려받아 압축을 풉니다.
2. **Windows 데스크톱**: `FrostPeak-AccountManager.exe`를 실행합니다. 방문자 패널(`50000`)과 웹 관리자 패널(`50001`)이 기본으로 모두 활성화되어 있으며, 필요하지 않다면 **설정** 탭에서 **관리자 패널 사용**을 끌 수 있습니다.
3. **Windows Server Core (GUI 없음)**: `FrostPeak-AccountManager-core.exe`는 GUI 의존성이 전혀 없어 `FrostPeak-AccountManager.exe` 없이 단독 실행되며, 두 패널(`50000` 및 `50001`)을 바로 사용할 수 있습니다.

---

## 초기 설정 및 공개 액세스 규칙

- **먼저 HTTPS를 구성하세요**: 서버 자체는 HTTPS를 강제하지 않지만 **공개 배포 시 최초 접속 전에 반드시 리버스 프록시와 HTTPS를 설정해야 합니다**(Passkeys/WebAuthn은 HTTPS가 필수이며, 최초 접속 프로토콜이 자동 등록에 반영됩니다).
- **첫 번째 관리자 계정 생성**(공개 배포 후 즉시 진행): 계정이 0개일 때 관리자 패널(예: `https://admin.example.com`)에 접속하면 자동 초기화 화면이 표시되며, 방문자 패널에서 첫 계정을 가입해도 **자동으로 관리자가 됩니다**.
- **관리자 콜백 자동 등록 규칙(`admindashboard`)**: 최초 공개 OAuth 로그인 시 `/api/admin/v1/auth/oauth/callback`이 `admindashboard`에 자동 추가된 뒤 **잠금**됩니다. **공개 액세스 허용**이 켜져 있고 목록에 루프백 주소(`127.0.0.1` / `localhost` / `::1`)만 남아 있을 때만 다시 자동 등록됩니다.

---

## 환경 변수 (Docker / 최초 실행)

| 변수명 | 기본값 | 설명 |
| :--- | :--- | :--- |
| `AM_DATA_DIR` | Docker: `/data`<br>로컬: `./data` | 영구 데이터 저장 경로 |
| `AM_PORT` | `50000` | 초기 방문자 패널 포트 |
| `AM_ADMIN_PORT` | `50001` | 초기 관리자 패널 포트 |
| `AM_PUBLIC_BASE_URL` | 비어 있음(자동) | 방문자 패널 공개 기본 URL (OIDC Issuer) |
| `AM_ADMIN_BASE_URL` | 비어 있음 | 관리자 패널 공개 URL (`admindashboard` 리디렉션 URI 자동 추가, 쉼표 구분 가능) |
| `AM_LANGUAGE` | 자동 / `en-US` | 서버 기본 언어 (예: `ko-KR`, `en-US`) |
| `AM_BRAND_NAME` | `FrostPeak` | 초기 브랜드 이름 |
| `TZ` | `UTC` | 컨테이너 시간대 |

---

## OIDC / OAuth 2.0 엔드포인트

| 용도 | 경로 |
| :--- | :--- |
| OpenID Connect Discovery | `/.well-known/openid-configuration` |
| JWKS | `/.well-known/jwks.json` |
| 인증 (Authorize) | `/oauth/authorize` |
| 토큰 (Token) | `/api/v1/oauth/token` |
| 사용자 정보 (UserInfo) | `/api/v1/oauth/userinfo` |
| 토큰 폐기 (Revoke) | `/api/v1/oauth/revoke` |

---

## 소스에서 빌드

**.NET 10 SDK** 필요:

```bash
dotnet build AccountManager.slnx -c Release
dotnet publish src/AccountManager.Core/AccountManager.Core.csproj -c Release -r linux-x64 -p:SelfContained=false
docker build -t accountmanager:local .
```

---

## 라이선스

[GNU General Public License v3.0 (GPL-3.0)](LICENSE) 라이선스로 배포됩니다.
