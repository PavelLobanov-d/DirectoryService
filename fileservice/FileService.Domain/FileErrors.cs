using FileService.Domain.MediaAssets;
using Shared.Kernel.ErrorsShared;

namespace FileService.Domain;

public static class FileErrors
{
    public static Error AssetNotFound(Guid id) =>
        Error.NotFound(
            "media.not_found",
            $"Медиафайл {id} не найден.",
            id);

    public static Error UploadNotFound(Guid id) =>
        Error.NotFound(
            "media.completion.upload_not_found",
            $"Объект медиафайла {id} не найден в хранилище. Загрузите файл и повторите подтверждение.",
            id);

    public static Error MultipartUploadNotFound() =>
        Error.NotFound(
            "media.multipart.upload_not_found",
            "Multipart-загрузка не найдена в хранилище. Начните загрузку заново.");

    public static Error CompletionAlreadyDone(Guid id) =>
        Error.Conflict(
            "media.completion.already_completed",
            $"Медиафайл {id} уже подтверждён.");

    public static Error CompletionStatusConflict(MediaStatus status) =>
        Error.Conflict(
            "media.completion.status_conflict",
            $"Подтверждение загрузки недоступно в статусе {status}.");

    public static Error MultipartCompletionRequired() =>
        Error.Conflict(
            "media.completion.multipart_required",
            "Для multipart-загрузки используйте завершение multipart.");

    public static Error CompletionPersistencePending() =>
        Error.Failure(
            "media.completion.persistence_pending",
            "Объект загружен в хранилище, но статус медиафайла не сохранён. Повторите подтверждение.");

    public static Error DownloadNotReady(MediaStatus status) =>
        Error.Conflict(
            "media.download.not_ready",
            $"Файл в статусе {status} нельзя скачать.");

    public static Error InvalidTarget() =>
        Error.Validation(
            "media.target.invalid",
            "Тип и идентификатор целевой сущности обязательны.",
            "target");

    public static Error CancelStatusConflict(MediaStatus status) =>
        Error.Conflict(
            "media.cancel.status_conflict",
            $"Отмена загрузки недоступна в статусе {status}.");

    public static Error MultipartPartsInvalid(string reason) =>
        Error.Validation(
            "media.multipart.parts_invalid",
            $"Набор частей multipart-загрузки некорректен: {reason}.",
            "parts");

    public static Error MultipartPartsRejected() =>
        Error.Validation(
            "media.multipart.parts_invalid",
            "Хранилище отклонило набор частей multipart-загрузки.",
            "parts");

    public static Error MultipartStatusConflict(MediaStatus status) =>
        Error.Conflict(
            "media.multipart.status_conflict",
            $"Multipart-загрузка недоступна в статусе {status}.");

    public static Error PaginationInvalid() =>
        Error.Validation(
            "media.list.pagination_invalid",
            "Параметры пагинации некорректны.",
            "pagination");

    public static Error ChecksumUnavailable() =>
        Error.Failure(
            "media.completion.checksum_unavailable",
            "Не удалось получить контрольную сумму загруженного объекта.");

    public static Error BucketNotFound(string? message) =>
        Error.NotFound(
            "storage.bucket.not_found",
            message ?? "Bucket не найден в объектном хранилище.",
            null);

    public static Error ObjectNotFound(string? message) =>
        Error.NotFound(
            "storage.object.not_found",
            message ?? "Объект не найден в объектном хранилище.",
            null);

    public static Error AccessDenied(string? message) =>
        Error.Authorization(
            "storage.access_denied",
            message ?? "Доступ к объектному хранилищу запрещён.");

    public static Error ValidationFailed(string? message) =>
        Error.Validation(
            "storage.validation_failed",
            message ?? "Некорректный запрос к объектному хранилищу.",
            "storage");

    public static Error OperationCanceled(string? message) =>
        Error.Failure(
            "storage.operation_canceled",
            message ?? "Операция с объектным хранилищем отменена.");

    public static Error NetworkIssue(string? message) =>
        Error.Failure(
            "storage.network_issue",
            message ?? "Не удалось связаться с объектным хранилищем.");

    public static Error Unknown(string? message) =>
        Error.Failure(
            "storage.unknown_error",
            message ?? "Неизвестная ошибка объектного хранилища.");

    public static Error BucketInitializationFailed(string bucketName, string? message) =>
        Error.Failure(
            "storage.bucket.initialization_failed",
            $"Не удалось создать bucket '{bucketName}': {message ?? "неизвестная ошибка"}.");

    public static Error MetadataInvalid(string reason) =>
        Error.Validation(
            "storage.metadata.invalid",
            $"Метаданные объекта некорректны: {reason}.",
            "metadata");

    public static Error UrlLifetimeInvalid(TimeSpan lifetime) =>
        Error.Validation(
            "storage.url.lifetime_invalid",
            $"Срок жизни ссылки {lifetime} должен быть больше нуля и не больше 7 дней.",
            "lifetime");

    public static Error InvalidAssetId() =>
        Error.Validation(
            "storage.key.invalid_asset",
            "Идентификатор медиафайла обязателен.",
            "mediaAssetId");

    public static Error InvalidPurpose() =>
        Error.Validation(
            "storage.key.invalid_purpose",
            "Назначение медиафайла неизвестно.",
            "purpose");
}
