# FileService.Client

Typed HTTP client для File Service.

Пакет содержит `IFileServiceClient`, options и resilience policies. Подключение:

```csharp
services.AddFileServiceClient(configuration);
```

Настройки находятся в секции `FileServiceClient`. Ошибки возвращаются через `FileServiceResult<T>`.
