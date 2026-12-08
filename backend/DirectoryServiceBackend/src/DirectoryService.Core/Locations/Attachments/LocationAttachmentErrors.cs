namespace DirectoryService.Core.Locations.Attachments;

public static class LocationAttachmentErrors
{
    public static Error FileServiceUnavailable(string? message = null) =>
        Error.Failure(
            "location.attachment.file_service_unavailable",
            message ?? "File Service временно недоступен.");

    public static Error AssetNotFound(Guid mediaAssetId) =>
        Error.NotFound(
            "location.attachment.asset_not_found",
            $"Файл {mediaAssetId} не найден в File Service.",
            mediaAssetId);

    public static Error AssetNotReady(string status) =>
        Error.Conflict(
            "location.attachment.asset_not_ready",
            $"Файл находится в статусе {status} и не может быть прикреплён.");

    public static Error InvalidPurpose(string purpose) =>
        Error.Validation(
            "location.attachment.invalid_purpose",
            $"Назначение файла {purpose} не подходит для вложения локации.",
            "purpose");

    public static Error InvalidContentType(string contentType) =>
        Error.Validation(
            "location.attachment.invalid_content_type",
            $"Тип файла {contentType} не подходит для вложения локации.",
            "contentType");

    public static Error AttachmentNotFound(Guid attachmentId) =>
        Error.NotFound(
            "location.attachment.not_found",
            $"Вложение {attachmentId} не найдено.",
            attachmentId);

    public static Error InvalidKind(string? kind) =>
        Error.Validation(
            "location.attachment.invalid_kind",
            $"Тип вложения {kind} не поддерживается.",
            "kind");

    public static Error InvalidMediaAssetId() =>
        Error.Validation(
            "location.attachment.asset_id_required",
            "Идентификатор файла обязателен.",
            "mediaAssetId");
}
