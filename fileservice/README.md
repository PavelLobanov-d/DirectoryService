# File Service

Сервис хранит логический реестр медиафайлов. Байты файлов в Postgres не сохраняются: только метаданные, состояние, связи и ключ объекта в будущем S3-хранилище.

## Слои

- `FileService.Domain` — сущности, value objects, политики и state machine. Не зависит от EF, ASP.NET и S3.
- `FileService.Core` — команды, handlers, интерфейс репозитория и options.
- `FileService.Infrastructure.Postgres` — EF Core, схема `files`, миграции и репозиторий.
- `FileService.WEB` — хост ASP.NET Core, DI, Serilog, health и OpenAPI.
- `FileService.UnitTests` — тесты value objects, политик и переходов состояния.

## Доменная модель

`MediaAsset` — логический ресурс. Содержит назначение (`MediaPurpose`), тип (`MediaKind`), исходное имя, MIME-тип, размер, автора загрузки, статус, признак временности и связь `target_entity_type` + `target_entity_id`.

`MediaStorageObject` — физическое представление. Содержит `storage_key`, SHA-256 checksum, ETag, content type и размер. Связь с `MediaAsset` — один к одному.

Типы asset-ов разделены через TPH и дискриминатор `asset_kind`: `image`, `video`, `document`.

Политики `MediaPolicyCatalog` задают допустимые MIME-типы и максимальный размер для каждого назначения.

## Статусы

| Статус | Допустимые переходы |
| --- | --- |
| `PendingUpload` | `Uploading`, `Failed`, `Expired`, `Deleted` |
| `Uploading` | `Ready`, `Failed`, `Deleted` |
| `Ready` | `Expired`, `Deleted` |
| `Failed` | `PendingUpload`, `Expired`, `Deleted` |
| `Expired` | `Deleted` |
| `Deleted` | — |

Статус меняется только доменными операциями: `BeginUpload`, `MarkReady`, `MarkFailed`, `RetryUpload`, `Expire`, `AttachTo`, `Delete`.

## Запуск

```powershell
docker compose up -d --build fileservice
```

Сервис доступен на `http://localhost:8081`. Миграции применяются при старте.

Локальная сборка и тесты:

```powershell
cd fileservice
dotnet build FileService.slnx
dotnet test FileService.UnitTests
```

Миграции:

```powershell
dotnet ef migrations add <Name> --project FileService.Infrastructure.Postgres --output-dir Migrations
```
