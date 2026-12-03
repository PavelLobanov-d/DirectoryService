#!/bin/sh
set -eu

echo "Applying database migrations..."

if ! /app/efbundle --connection "${DIRECTORY_SERVICE_CONNECTIONSTRING}"; then
  echo "ERROR: database migrations failed. Container will stop." >&2
  exit 1
fi

echo "Migrations applied. Starting backend..."

exec dotnet /app/DirectoryService.Web.dll --urls "http://+:${APP_PORT:-8080}"
