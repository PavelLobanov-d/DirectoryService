FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1 \
    NUGET_PACKAGES=/root/.nuget/packages

COPY Directory.Build.props ./
COPY Directory.Packages.props ./
COPY Docker.NuGet.Config ./
COPY nuget-packages ./nuget-packages
COPY DirectoryServiceBackend/src ./DirectoryServiceBackend/src

RUN dotnet restore \
    DirectoryServiceBackend/src/DirectoryService.Web/DirectoryService.Web.csproj \
    --runtime linux-x64 \
    --configfile Docker.NuGet.Config

RUN dotnet publish \
    DirectoryServiceBackend/src/DirectoryService.Web/DirectoryService.Web.csproj \
    -c Release \
    -r linux-x64 \
    --self-contained false \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

RUN dotnet tool install --global dotnet-ef --version 9.0.20
ENV PATH="$PATH:/root/.dotnet/tools"

# A design-time connection string is required to build the migration bundle.
# The bundle does not connect to the database during this step.
RUN DIRECTORY_SERVICE_CONNECTIONSTRING="Host=postgres;Port=5432;Database=directory_service_db;Username=postgres;Password=postgres" \
    dotnet ef migrations bundle \
    --project DirectoryServiceBackend/src/DirectoryService.Infrastructure.PostgreSQL \
    --startup-project DirectoryServiceBackend/src/DirectoryService.Web \
    --configuration Release \
    --no-build \
    --self-contained \
    --runtime linux-x64 \
    --output /app/efbundle \
    --force

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime

ARG APP_PORT=8080

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app

COPY --from=build /app/publish ./
COPY --from=build /app/efbundle ./efbundle
COPY DirectoryServiceBackend/docker-entrypoint.sh ./docker-entrypoint.sh
RUN chmod +x ./docker-entrypoint.sh ./efbundle

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_URLS=http://+:${APP_PORT} \
    APP_PORT=${APP_PORT} \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1

EXPOSE ${APP_PORT}

HEALTHCHECK --interval=10s --timeout=3s --start-period=20s --retries=6 \
    CMD curl -fsS "http://127.0.0.1:${APP_PORT}/health" || exit 1

ENTRYPOINT ["./docker-entrypoint.sh"]
