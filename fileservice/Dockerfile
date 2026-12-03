FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1 \
    NUGET_PACKAGES=/root/.nuget/packages

COPY fileservice/Directory.Build.props ./
COPY fileservice/Directory.Packages.props ./
COPY fileservice/Docker.NuGet.Config ./
COPY backend/nuget-packages ./nuget-packages
COPY fileservice/FileService.Core ./FileService.Core
COPY fileservice/FileService.Domain ./FileService.Domain
COPY fileservice/FileService.Infrastructure.Postgres ./FileService.Infrastructure.Postgres
COPY fileservice/FileService.Infrastructure.S3 ./FileService.Infrastructure.S3
COPY fileservice/FileService.WEB ./FileService.WEB

RUN dotnet restore \
    FileService.WEB/FileService.WEB.csproj \
    --configfile Docker.NuGet.Config

RUN dotnet publish \
    FileService.WEB/FileService.WEB.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime

ARG APP_PORT=8080

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app

COPY --from=build /app/publish ./

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_URLS=http://+:${APP_PORT} \
    APP_PORT=${APP_PORT} \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1

EXPOSE ${APP_PORT}

HEALTHCHECK --interval=10s --timeout=3s --start-period=20s --retries=6 \
    CMD curl -fsS "http://127.0.0.1:${APP_PORT}/health" || exit 1

ENTRYPOINT ["dotnet", "FileService.WEB.dll"]
