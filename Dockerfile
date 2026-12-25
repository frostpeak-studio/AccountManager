FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY accountmanager.ico ./
COPY src/AccountManager.Contracts/AccountManager.Contracts.csproj src/AccountManager.Contracts/
COPY src/AccountManager.Core/AccountManager.Core.csproj src/AccountManager.Core/
RUN dotnet restore src/AccountManager.Core/AccountManager.Core.csproj

COPY src/AccountManager.Contracts/ src/AccountManager.Contracts/
COPY src/AccountManager.Core/ src/AccountManager.Core/

RUN dotnet publish src/AccountManager.Core/AccountManager.Core.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    -p:SelfContained=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV DOTNET_RUNNING_IN_CONTAINER=true \
    AM_DATA_DIR=/data

COPY --from=build /app/publish ./

RUN mkdir -p /data && chown -R app:app /app /data

USER app

EXPOSE 50000 50001
VOLUME ["/data"]

HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
    CMD bash -c 'exec 3<>/dev/tcp/127.0.0.1/${AM_ADMIN_PORT:-50001} && printf "GET /api/admin/v1/health HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n\r\n" >&3 && grep -q "200 OK" <&3'

ENTRYPOINT ["dotnet", "FrostPeak-AccountManager-core.dll"]
