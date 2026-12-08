# File Service

Сервис хранит логический реестр медиафайлов. Байты файлов в Postgres не сохраняются: только метаданные, состояние, связи и ключ объекта в S3-совместимом хранилище.

## Слои

- `FileService.Domain` — сущности, value objects, политики и state machine. Не зависит от EF, ASP.NET и S3.
- `FileService.Core` — команды, handlers, интерфейс репозитория, storage-абстракция и options.
- `FileService.Infrastructure.Postgres` — EF Core, схема `files`, миграции и репозиторий.
- `FileService.Infrastructure.S3` — реализация `IObjectStorage` через AWS SDK, bucket init и health check.
- `FileService.WEB` — хост ASP.NET Core, DI, Serilog, health и OpenAPI.
- `FileService.UnitTests` — тесты домена, storage-правил и handlers загрузки.
- `FileService.IntegrationTests` — storage flow на MinIO и полный API flow на MinIO + Postgres в Testcontainers.

## Доменная модель

`MediaAsset` — логический ресурс. Содержит назначение (`MediaPurpose`), тип (`MediaKind`), исходное имя, MIME-тип, размер, автора загрузки, статус, признак временности и связь `target_entity_type` + `target_entity_id`.

`MediaStorageObject` — физическое представление. Содержит `storage_key`, SHA-256 checksum, ETag, content type и размер. Связь с `MediaAsset` — один к одному.

Типы asset-ов разделены через TPH и дискриминатор `asset_kind`: `image`, `video`, `document`.

Политики `MediaPolicyCatalog` задают допустимые MIME-типы и максимальный размер для каждого назначения. Назначение `OfficePhoto` используется Directory Service для фотографий офиса: `image/jpeg`, `image/png`, `image/webp`, до 10 MiB.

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

## Объектное хранилище

`FileService.Core` объявляет `IObjectStorage`. Домен не ссылается на S3-классы.

Абстракция умеет:

- создавать bucket идемпотентно;
- выдавать presigned URL на загрузку и скачивание;
- читать метаданные объекта;
- удалять объект.

`S3ObjectStorage` работает с MinIO, AWS S3 и Yandex Object Storage. Режим задают `S3Options`:

| Параметр | Назначение |
| --- | --- |
| `Endpoint` | адрес S3-совместимого сервиса; пусто — AWS S3 |
| `PublicEndpoint` | внешний адрес для presigned URL; по умолчанию равен `Endpoint` |
| `AccessKey`, `SecretKey` | credentials; в production задавайте через окружение |
| `Region` | регион подписи, по умолчанию `us-east-1` |
| `UseSsl`, `ForcePathStyle` | схема и path-style адресация |
| `HealthCheckTimeoutSeconds` | таймаут проверки готовности |
| `RequestTimeoutSeconds` | таймаут запроса к хранилищу |

Сервис подписывает presigned URL отдельным S3-клиентом на `PublicEndpoint`. Внутренние вызовы идут на `Endpoint`. Поэтому адреса могут различаться по хосту и схеме. Подпись SigV4 включает `Host`, и замена хоста в готовом URL ломает подпись.

`Storage` задаёт имена bucket-ов и сроки жизни ссылок:

| Параметр | Значение по умолчанию |
| --- | --- |
| `PicturesBucket` | `pictures` |
| `VideosBucket` | `videos` |
| `DocumentsBucket` | `documents` |
| `UploadUrlLifetimeMinutes` | 15 |
| `DownloadUrlLifetimeMinutes` | 15 |
| `MultipartPartUrlLifetimeMinutes` | 60 |

Сервис создаёт bucket-ы при старте через `S3BucketInitializer`. Повторный запуск не падает.

## Ключи объектов

Клиент не передаёт путь в хранилище. Сервер строит ключ по правилам домена:

```text
media/{purpose}/{yyyy}/{MM}/{assetId:N}{safeExtension}
```

`StorageKeyFactory` берёт назначение, идентификатор asset и дату создания. Имя файла клиента не попадает в путь. Разрешено только безопасное расширение из латиницы и цифр.

Presigned URL подписывает `Content-Type`. Загрузка с другим `Content-Type` получит отказ хранилища. URL не содержит credentials.

## Загрузка файла

Байты файла не проходят через ASP.NET. Клиент загружает файл напрямую в S3 по presigned URL.

Поток состоит из трёх вызовов.

1. `POST /api/files/upload` создаёт asset в статусе `PendingUpload`.
2. Клиент отправляет `PUT` на выданный URL с обязательным заголовком `Content-Type`.
3. `POST /api/files/{fileId}/complete` проверяет объект в хранилище и переводит asset в `Ready`.

Запрос инициации:

```json
{
  "fileName": "note.txt",
  "contentType": "text/plain",
  "sizeBytes": 18,
  "purpose": "Attachment",
  "uploadedBy": "0198f0f0-0000-7000-8000-000000000000",
  "isTemporary": true
}
```

Поля `fileName`, `contentType`, `sizeBytes`, `purpose` и `uploadedBy` обязательны. Поле `isTemporary` по умолчанию равно `true`, если не задана целевая сущность.

Ответ инициации:

```json
{
  "fileId": "0198f0f0-0000-7000-8000-000000000001",
  "uploadUrl": "http://localhost:9000/documents/media/attachment/2026/12/...",
  "method": "PUT",
  "expiresAtUtc": "2026-12-07T12:15:00Z",
  "headers": {
    "Content-Type": "text/plain"
  }
}
```

`GET /api/files/{fileId}` возвращает metadata и свежий presigned GET URL. Поле `downloadUrl` заполняется только для статуса `Ready`.

Completion читает метаданные объекта. Размер и content type должны совпасть с заявкой. Фактические size, content type, ETag, SHA-256 checksum и storage key сохраняются в `MediaStorageObject`.

Ошибки возвращаются через `Result`/`Error` и единый envelope.

| HTTP | Код ошибки | Причина |
| --- | --- | --- |
| 400 | `media.policy.*`, `media.*` | заявка нарушает политику FS-1 |
| 404 | `media.not_found` | asset не найден или удалён |
| 404 | `media.completion.upload_not_found` | объекта нет в хранилище |
| 409 | `media.completion.already_completed` | повторный completion |
| 409 | `media.completion.status_conflict` | статус не допускает completion |
| 409 | `media.cancel.status_conflict` | нельзя отменить в текущем статусе |
| 400 | `media.target.invalid` | не передан тип или id целевой сущности |
| 400 | `media.list.pagination_invalid` | неверные `page` или `pageSize` |
| 400 | `media.completion.multipart_required` | single-upload завершение для multipart-файла |
| 500 | `media.completion.persistence_pending` | storage завершён, статус в БД не сохранён; повторите completion |
| 400 | `media.storage.size_mismatch` | фактический размер не совпал |
| 400 | `media.storage.content_type_mismatch` | фактический тип не совпал |

Completion не принимает байты файла и не доверяет клиенту. Он проверяет объект по server-side ключу.

## Просмотр и управление

`GET /api/files/{fileId}` возвращает назначение, статус, target entity, размер, тип и дату создания. Поле `downloadUrl` заполняется только для `Ready`. Для `PendingUpload`, `Uploading`, `Failed` и `Expired` URL равен `null`. Удалённый asset возвращает `404`.

`GET /api/files?targetEntityType=course&targetEntityId=<guid>&page=1&pageSize=20` возвращает готовые файлы целевой сущности. `pageSize` ограничен 100. Фильтр использует `target_entity_type` и `target_entity_id`. Внешняя таблица не нужна: File Service не зависит от DirectoryService. Список отсортирован по `created_at` по убыванию. Если content URL одного файла не создался, этот элемент возвращается с `downloadUrl = null`, остальные файлы остаются в ответе.

`POST /api/files/{fileId}/cancel` отменяет незавершённую загрузку. Допустимые статусы: `PendingUpload`, `Uploading`, `Failed`, `Expired`. Сервис пытается удалить объект из storage. Ошибка storage не отменяет soft-delete. Повторный вызов идемпотентен.

`DELETE /api/files/{fileId}` удаляет готовый файл. Сервис ставит статус `Deleted` и заполняет `deleted_at`. Объект в storage удаляется best-effort. Отсутствие объекта не ошибка. Повторный `DELETE` возвращает успех.

`MediaStorageObject` и запись asset-а сохраняются. Это сохраняет audit и lifecycle.

## Multipart upload

Multipart нужен для больших файлов. Байты не проходят через ASP.NET. Клиент получает presigned URL для каждой части.

Поток:

1. `POST /api/files/multipart/start` создаёт asset и multipart upload в storage.
2. Клиент загружает части методом `PUT` на выданные URL.
3. `POST /api/files/multipart/complete` завершает upload и переводит asset в `Ready`.
4. `POST /api/files/multipart/abort` отменяет upload.

Запрос start:

```json
{
  "fileName": "large.txt",
  "contentType": "text/plain",
  "sizeBytes": 11534336,
  "purpose": "Attachment",
  "uploadedBy": "0198f0f0-0000-7000-8000-000000000000",
  "isTemporary": true
}
```

Ответ start:

```json
{
  "mediaAssetId": "0198f0f0-0000-7000-8000-000000000001",
  "uploadId": "2~multipart-upload-id",
  "chunkSizeBytes": 5242880,
  "parts": [
    {
      "partNumber": 1,
      "uploadUrl": "http://localhost:9000/documents/media/attachment/2026/12/...?...",
      "expiresAtUtc": "2026-12-08T13:00:00Z"
    }
  ]
}
```

`MultipartPartSizeCalculator` рассчитывает размер части. Минимальная часть — 5 MiB. Максимум частей — 10 000. Цель — около 8 частей. Обычный предел части — 64 MiB. Для очень больших файлов часть растёт, чтобы не превысить 10 000 частей. Расчёт детерминирован.

Complete принимает ETag, которые вернул storage при загрузке частей:

```json
{
  "mediaAssetId": "0198f0f0-0000-7000-8000-000000000001",
  "uploadId": "2~multipart-upload-id",
  "parts": [
    { "partNumber": 1, "eTag": "\"9b2cf535f27731c974343645a3985328\"" }
  ]
}
```

Complete проверяет число частей, номера и ETag. Затем он завершает upload, читает metadata объекта и переводит asset в `Ready`. Ответ содержит `mediaAssetId`.

Если storage уже завершил upload, а сохранение в БД не удалось, повторный complete находит объект по ключу и восстанавливает состояние. Если checksum вернул storage, он используется без полного скачивания объекта.

Abort принимает `mediaAssetId` и `uploadId`. Он отменяет upload в storage и переводит asset в `Deleted`. Повторный abort возвращает успех. Очистка storage выполняется best-effort.

Multipart-поля `upload_id`, `upload_chunk_size` и `upload_part_count` хранятся в `media_assets`.

| HTTP | Код ошибки | Причина |
| --- | --- | --- |
| 400 | `media.multipart.parts_invalid` | неверное число, номера или ETag частей |
| 409 | `media.multipart.upload_id_mismatch` | `uploadId` не совпадает с сохранённым |
| 409 | `media.multipart.not_started` | multipart не начат |
| 404 | `media.multipart.upload_not_found` | upload отсутствует в storage |
| 409 | `media.multipart.status_conflict` | статус не допускает операцию |

Видео после этой задачи не транскодируется и не превращается в HLS.

## Пакеты для consumer

Публичный API вынесен в два NuGet-пакета:

- `FileService.Contracts` — стабильные DTO, envelope, `FileServiceResult<T>` и ошибки. Пакет не ссылается на Domain, Core или S3.
- `FileService.Client` — typed HTTP client, options и resilience policies. Пакет зависит от `FileService.Contracts`.

Сборка пакетов:

```powershell
cd fileservice
.\pack-nuget.ps1 -Version 1.1.0
```

Скрипт кладёт `.nupkg` в `backend/nuget-packages`. Consumer подключает пакет через `PackageReference` и версию в `Directory.Packages.props`.

```xml
<PackageVersion Include="FileService.Client" Version="1.1.0" />
```

```xml
<PackageReference Include="FileService.Client" />
```

При изменении контрактов поднимите версию в `csproj` и в central package version, затем повторите `pack-nuget.ps1`. Consumer получит новую версию только после явного обновления.

## Typed client

`FileService.Client` регистрируется так:

```csharp
services.AddFileServiceClient(configuration);
```

Секция конфигурации `FileServiceClient`:

| Параметр | Назначение |
| --- | --- |
| `BaseUrl` | адрес File Service |
| `Timeout` | общий timeout запроса |
| `RetryCount` | число повторов временных ошибок |
| `RetryBaseDelay` | базовая задержка exponential retry |
| `CircuitBreakerFailureRatio` | доля ошибок для размыкания цепи |
| `CircuitBreakerMinimumThroughput` | минимум запросов для оценки |
| `CircuitBreakerBreakDuration` | время разомкнутого состояния |

Клиент умеет получать `FileDescriptor`, `FileMetadata`, `FileContentUrl` и `FileState`. Все методы принимают `CancellationToken`.

Ошибки возвращаются через `FileServiceResult<T>` и `FileServiceError`:

- `Validation`, `NotFound`, `Conflict` — доменные ошибки, `IsTransient = false`;
- `Network`, `Timeout`, `CircuitOpen` — временные ошибки, `IsTransient = true`;
- retry выполняется только для сетевых ошибок, `408`, `429` и `5xx`;
- `400`, `404` и `409` не повторяются.

`DirectoryService.FileServiceAdapter` вызывает клиент из consumer-сервиса. Он не ссылается на внутренние проекты File Service. Endpoint `GET /api/integration/files/{fileId}` в Directory Service возвращает metadata файла. При недоступности File Service возвращается `503`, при `404` — `404`.

## Готовность

`/health` включает проверку `object-storage`. Проверка вызывает `HeadBucket` для каждого настроенного bucket-а. Если хранилище недоступно, endpoint возвращает `503`.

## Запуск

```powershell
docker compose up -d --build fileservice
```

Сервис доступен на `http://localhost:8081`. Миграции применяются при старте. MinIO доступен на `http://localhost:9000`, консоль — на `http://localhost:9001`.

Compose передаёт сервису внутренний адрес `http://minio:9000`. Presigned URL строятся на внешний адрес `http://localhost:9000`.

Локальная сборка и тесты:

```powershell
cd fileservice
dotnet build FileService.slnx
dotnet test FileService.UnitTests
dotnet test FileService.IntegrationTests
```

Интеграционные тесты требуют Docker. Testcontainers поднимает Postgres и MinIO один раз на весь collection fixture. `WebApplicationFactory` получает connection string, S3 endpoint, credentials и bucket-имена из тестовой фикстуры, а не из локального `appsettings`. Миграции применяются автоматически. Между тестами очищаются таблицы `files` и bucket-ы, включая незавершённые multipart uploads. Имена bucket-ов уникальны для запуска. Public endpoint отличается от internal endpoint, чтобы проверить подпись presigned URL. Тесты проверяют storage flow и полный API flow: инициацию, загрузку по presigned URL, completion, чтение metadata, список по target entity, отмену, удаление, multipart-загрузку и abort. Контрактные тесты используют `FileService.Client` из локального NuGet-пакета и проверяют metadata, content URL, state, доменную ошибку `404` и недоступность File Service.

Для локального запуска задайте `S3Options__AccessKey` и `S3Options__SecretKey`. В Docker их передаёт compose из `MINIO_ROOT_USER` и `MINIO_ROOT_PASSWORD`.

Миграции:

```powershell
dotnet ef migrations add <Name> --project FileService.Infrastructure.Postgres --output-dir Migrations
```
