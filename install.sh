#!/usr/bin/env bash
set -euo pipefail

IMAGE="ghcr.io/frostpeak-studio/accountmanager:latest"

echo "=============================================="
echo "  AccountManager Docker One-Click Installer"
echo "=============================================="
echo ""

if ! command -v docker >/dev/null 2>&1; then
  echo "Error: Docker is not installed. Please install Docker first: https://docs.docker.com/get-docker/"
  exit 1
fi

if docker compose version >/dev/null 2>&1; then
  COMPOSE_CMD="docker compose"
elif command -v docker-compose >/dev/null 2>&1; then
  COMPOSE_CMD="docker-compose"
else
  echo "Error: Docker Compose is not available. Please install docker-compose-plugin."
  exit 1
fi

ask() {
  local prompt="$1"
  local default_val="$2"
  local reply=""
  if [ -t 0 ]; then
    read -r -p "${prompt} [${default_val}]: " reply || true
  elif [ -r /dev/tty ]; then
    read -r -p "${prompt} [${default_val}]: " reply < /dev/tty || true
  fi
  if [ -z "${reply}" ]; then
    echo "${default_val}"
  else
    echo "${reply}"
  fi
}

detect_ip() {
  local ip=""
  if command -v hostname >/dev/null 2>&1; then
    ip=$(hostname -I 2>/dev/null | awk '{print $1}' || true)
  fi
  echo "${ip:-127.0.0.1}"
}

DEFAULT_IP="$(detect_ip)"
INSTALL_DIR="$(ask "Install directory" "/opt/accountmanager")"
VISITOR_PORT="$(ask "Visitor Panel port" "50000")"
ADMIN_PORT="$(ask "Admin Panel port" "50001")"
PUBLIC_BASE_URL="$(ask "Visitor Public Base URL (optional, e.g. https://account.example.com)" "")"
ADMIN_BASE_URL="$(ask "Admin Panel Base URL (for OAuth callback)" "http://${DEFAULT_IP}:${ADMIN_PORT}")"
TIMEZONE="$(ask "Timezone" "${TZ:-Asia/Shanghai}")"

mkdir -p "${INSTALL_DIR}/data"
cd "${INSTALL_DIR}"

cat > docker-compose.yml <<EOF
services:
  accountmanager:
    image: ${IMAGE}
    container_name: accountmanager
    restart: unless-stopped
    ports:
      - "${VISITOR_PORT}:50000"
      - "${ADMIN_PORT}:50001"
    volumes:
      - ./data:/data
    environment:
      - TZ=${TIMEZONE}
      - AM_DATA_DIR=/data
      - AM_PUBLIC_BASE_URL=${PUBLIC_BASE_URL}
      - AM_ADMIN_BASE_URL=${ADMIN_BASE_URL}
EOF

echo ""
echo "Pulling image ${IMAGE} ..."
${COMPOSE_CMD} pull

echo "Starting AccountManager ..."
${COMPOSE_CMD} up -d

echo ""
echo "=============================================="
echo "  AccountManager is now running!"
echo "  Visitor Panel: ${PUBLIC_BASE_URL:-http://${DEFAULT_IP}:${VISITOR_PORT}}"
echo "  Admin Panel:   ${ADMIN_BASE_URL}"
echo "  Data Dir:      ${INSTALL_DIR}/data"
echo "=============================================="
