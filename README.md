# DirectoryService ReadMe

## Вложения локаций

Directory Service хранит связь между локацией и файлом File Service. В БД сохраняются только `media_asset_id`, назначение вложения и локальная metadata: имя файла, MIME-тип, размер и purpose. Storage key и presigned URL не сохраняются.

При attach и replace Directory Service проверяет файл через `IFileServiceClient`:

- asset существует;
- asset находится в статусе `Ready`;
- purpose равен `OfficePhoto`;
- MIME-тип входит в `image/jpeg`, `image/png`, `image/webp`.

Endpoints:

- `POST /locations/{locationId}/attachments` — прикрепить файл.
- `PUT /locations/{locationId}/attachments/{attachmentId}` — заменить файл явной операцией.
- `DELETE /locations/{locationId}/attachments/{attachmentId}` — удалить связь. Файл в File Service не удаляется.

`GET /locations/{locationId}` возвращает вложения с локальной metadata и свежим `contentUrl`. Если File Service недоступен, локация всё равно открывается. Вложение получает `availability = Unavailable` и `contentUrl = null`. Если metadata изменилась, возвращается актуальная metadata с `isMetadataStale = true`.

## Проверка

```powershell
dotnet test backend/DirectoryService.IntegrationTests/DirectoryService.IntegrationTests.csproj
dotnet test fileservice/FileService.slnx
```

Интеграционные тесты покрывают успешный attach, неготовый и неподходящий asset, replace, delete и degraded read.
