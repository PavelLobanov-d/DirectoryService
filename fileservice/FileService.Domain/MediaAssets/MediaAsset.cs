using CSharpFunctionalExtensions;
using FileService.Domain.MediaAssets.Policies;
using FileService.Domain.MediaAssets.Storage;
using FileService.Domain.MediaAssets.ValueObjects;
using Shared.Kernel.ErrorsShared;

namespace FileService.Domain.MediaAssets;

public abstract class MediaAsset
{
    private static readonly IReadOnlyDictionary<MediaStatus, MediaStatus[]> AllowedTransitions =
        new Dictionary<MediaStatus, MediaStatus[]>
        {
            [MediaStatus.PendingUpload] =
            [
                MediaStatus.Uploading,
                MediaStatus.Failed,
                MediaStatus.Expired,
                MediaStatus.Deleted,
            ],
            [MediaStatus.Uploading] =
            [
                MediaStatus.Ready,
                MediaStatus.Failed,
                MediaStatus.Deleted,
            ],
            [MediaStatus.Ready] =
            [
                MediaStatus.Expired,
                MediaStatus.Deleted,
            ],
            [MediaStatus.Failed] =
            [
                MediaStatus.PendingUpload,
                MediaStatus.Expired,
                MediaStatus.Deleted,
            ],
            [MediaStatus.Expired] =
            [
                MediaStatus.Deleted,
            ],
            [MediaStatus.Deleted] = [],
        };

    protected MediaAsset()
    {
    }

    protected MediaAsset(
        MediaAssetId id,
        MediaPurpose purpose,
        FileName originalFileName,
        MimeType contentType,
        MediaSize size,
        UploaderId uploadedBy,
        EntityReference? target,
        bool isTemporary,
        TimeSpan temporaryLifetime,
        DateTime createdAt)
    {
        Id = id;
        Purpose = purpose;
        OriginalFileName = originalFileName;
        ContentType = contentType;
        Size = size;
        UploadedBy = uploadedBy;
        IsTemporary = isTemporary;
        TargetEntityType = target?.Type.Value;
        TargetEntityId = target?.Id;
        Status = MediaStatus.PendingUpload;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        ExpiresAt = isTemporary ? createdAt.Add(temporaryLifetime) : null;
    }

    public MediaAssetId Id { get; private set; } = null!;

    public MediaPurpose Purpose { get; private set; }

    public abstract MediaKind Kind { get; }

    public FileName OriginalFileName { get; private set; } = null!;

    public MimeType ContentType { get; private set; } = null!;

    public MediaSize Size { get; private set; } = null!;

    public UploaderId UploadedBy { get; private set; } = null!;

    public MediaStatus Status { get; private set; }

    public bool IsTemporary { get; private set; }

    public string? TargetEntityType { get; private set; }

    public Guid? TargetEntityId { get; private set; }

    public EntityReference? Target => TargetEntityType is not null && TargetEntityId is not null
        ? EntityReference.Restore(TargetEntityType, TargetEntityId.Value)
        : null;

    public MediaFailureReason? FailureReason { get; private set; }

    public string? UploadId { get; private set; }

    public long? UploadChunkSize { get; private set; }

    public int? UploadPartCount { get; private set; }

    public bool IsMultipartUpload => UploadId is not null;

    public MediaStorageObject? Storage { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public DateTime? ExpiresAt { get; private set; }

    public DateTime? DeletedAt { get; private set; }

    public static bool IsTransitionAllowed(MediaStatus from, MediaStatus to) =>
        AllowedTransitions.TryGetValue(from, out MediaStatus[]? targets) && targets.Contains(to);

    public static Result<MediaAsset, Error> Create(
        MediaPurpose purpose,
        FileName originalFileName,
        MimeType contentType,
        MediaSize size,
        UploaderId uploadedBy,
        EntityReference? target,
        bool isTemporary,
        TimeSpan temporaryLifetime,
        DateTime createdAt)
    {
        if (temporaryLifetime <= TimeSpan.Zero)
        {
            return Error.Validation(
                "media.temporary_lifetime.invalid",
                "Время жизни временного файла должно быть больше нуля.",
                "temporaryLifetime");
        }

        if (isTemporary && target is not null)
        {
            return Error.Validation(
                "media.target.temporary_conflict",
                "Временный медиафайл не может ссылаться на целевую сущность.",
                "target");
        }

        if (!isTemporary && target is null)
        {
            return Error.Validation(
                "media.target.required",
                "Постоянный медиафайл должен ссылаться на целевую сущность.",
                "target");
        }

        Result<MediaPolicy, Error> policyResult = MediaPolicyCatalog.Get(purpose);
        if (policyResult.IsFailure)
            return policyResult.Error;

        MediaPolicy policy = policyResult.Value;
        UnitResult<Error> policyValidation = policy.Validate(size, contentType);
        if (policyValidation.IsFailure)
            return policyValidation.Error;

        DateTime utcCreatedAt = ToUtc(createdAt);

        MediaAsset? asset = policy.Kind switch
        {
            MediaKind.Image => new ImageMediaAsset(
                MediaAssetId.New(), purpose, originalFileName, contentType, size, uploadedBy, target, isTemporary, temporaryLifetime, utcCreatedAt),
            MediaKind.Video => new VideoMediaAsset(
                MediaAssetId.New(), purpose, originalFileName, contentType, size, uploadedBy, target, isTemporary, temporaryLifetime, utcCreatedAt),
            MediaKind.Document => new DocumentMediaAsset(
                MediaAssetId.New(), purpose, originalFileName, contentType, size, uploadedBy, target, isTemporary, temporaryLifetime, utcCreatedAt),
            _ => null,
        };

        if (asset is null)
        {
            return Error.Validation(
                "media.kind.unknown",
                $"Тип медиафайла {policy.Kind} не поддерживается.",
                "kind");
        }

        return asset;
    }

    public UnitResult<Error> BeginUpload(DateTime utcNow) =>
        TransitionTo(MediaStatus.Uploading, utcNow);

    public UnitResult<Error> AttachMultipartUpload(
        string? uploadId,
        long chunkSizeBytes,
        int partCount,
        DateTime utcNow)
    {
        if (Status != MediaStatus.PendingUpload)
        {
            return Error.Conflict(
                "media.multipart.status_conflict",
                $"Начать multipart-загрузку можно только в статусе {MediaStatus.PendingUpload}.");
        }

        if (UploadId is not null)
        {
            return Error.Conflict(
                "media.multipart.already_started",
                "Multipart-загрузка для медиафайла уже начата.");
        }

        if (string.IsNullOrWhiteSpace(uploadId))
        {
            return Error.Validation(
                "media.multipart.upload_id_required",
                "Идентификатор multipart-загрузки обязателен.",
                "uploadId");
        }

        string normalizedUploadId = uploadId.Trim();

        if (normalizedUploadId.Length > 1024)
        {
            return Error.Validation(
                "media.multipart.upload_id_too_long",
                "Идентификатор multipart-загрузки слишком длинный.",
                "uploadId");
        }

        if (chunkSizeBytes <= 0)
        {
            return Error.Validation(
                "media.multipart.chunk_size_invalid",
                "Размер части должен быть больше нуля.",
                "chunkSize");
        }

        if (partCount is < 1 or > 10_000)
        {
            return Error.Validation(
                "media.multipart.part_count_invalid",
                "Число частей должно быть от 1 до 10000.",
                "partCount");
        }

        UploadId = normalizedUploadId;
        UploadChunkSize = chunkSizeBytes;
        UploadPartCount = partCount;
        UpdatedAt = ToUtc(utcNow);

        return UnitResult.Success<Error>();
    }

    public UnitResult<Error> VerifyMultipartUpload(string? uploadId)
    {
        if (UploadId is null)
        {
            return Error.Conflict(
                "media.multipart.not_started",
                "Multipart-загрузка для медиафайла не начата.");
        }

        if (string.IsNullOrWhiteSpace(uploadId) ||
            !string.Equals(UploadId, uploadId.Trim(), StringComparison.Ordinal))
        {
            return Error.Conflict(
                "media.multipart.upload_id_mismatch",
                "Идентификатор multipart-загрузки не совпадает с сохранённым.");
        }

        return UnitResult.Success<Error>();
    }

    public UnitResult<Error> MarkReady(MediaStorageObject storage, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(storage);

        if (Status != MediaStatus.Uploading)
        {
            return Error.Conflict(
                "media.status.upload_required",
                $"Медиафайл должен находиться в статусе {MediaStatus.Uploading}, чтобы стать готовым.");
        }

        if (storage.MediaAssetId != Id)
        {
            return Error.Validation(
                "media.storage.asset_mismatch",
                "Объект хранилища принадлежит другому медиафайлу.",
                "storage");
        }

        if (storage.ContentType != ContentType)
        {
            return Error.Validation(
                "media.storage.content_type_mismatch",
                "Тип содержимого объекта хранилища не совпадает с медиафайлом.",
                "storage");
        }

        if (storage.Size != Size)
        {
            return Error.Validation(
                "media.storage.size_mismatch",
                "Размер объекта хранилища не совпадает с медиафайлом.",
                "storage");
        }

        UnitResult<Error> transition = TransitionTo(MediaStatus.Ready, utcNow);
        if (transition.IsFailure)
            return transition.Error;

        Storage = storage;
        return UnitResult.Success<Error>();
    }

    public UnitResult<Error> MarkFailed(MediaFailureReason reason, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(reason);

        UnitResult<Error> transition = TransitionTo(MediaStatus.Failed, utcNow);
        if (transition.IsFailure)
            return transition.Error;

        FailureReason = reason;
        return UnitResult.Success<Error>();
    }

    public UnitResult<Error> RetryUpload(DateTime utcNow)
    {
        UnitResult<Error> transition = TransitionTo(MediaStatus.PendingUpload, utcNow);
        if (transition.IsFailure)
            return transition.Error;

        FailureReason = null;
        return UnitResult.Success<Error>();
    }

    public UnitResult<Error> Expire(DateTime utcNow)
    {
        if (!IsTemporary)
        {
            return Error.Conflict(
                "media.expire.not_temporary",
                "Только временные медиафайлы могут истекать.");
        }

        if (ExpiresAt is null || ToUtc(utcNow) < ExpiresAt)
        {
            return Error.Conflict(
                "media.expire.not_due",
                "Время жизни временного медиафайла ещё не истекло.");
        }

        return TransitionTo(MediaStatus.Expired, utcNow);
    }

    public UnitResult<Error> AttachTo(EntityReference target, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (!IsTemporary)
        {
            return Error.Conflict(
                "media.attach.not_temporary",
                "Только временные медиафайлы можно привязать к сущности.");
        }

        if (Status != MediaStatus.Ready)
        {
            return Error.Conflict(
                "media.attach.not_ready",
                $"Медиафайл должен находиться в статусе {MediaStatus.Ready}, чтобы его можно было привязать.");
        }

        TargetEntityType = target.Type.Value;
        TargetEntityId = target.Id;
        IsTemporary = false;
        ExpiresAt = null;
        UpdatedAt = ToUtc(utcNow);

        return UnitResult.Success<Error>();
    }

    public UnitResult<Error> Delete(DateTime utcNow)
    {
        UnitResult<Error> transition = TransitionTo(MediaStatus.Deleted, utcNow);
        if (transition.IsFailure)
            return transition.Error;

        DeletedAt = ToUtc(utcNow);
        return UnitResult.Success<Error>();
    }

    private UnitResult<Error> TransitionTo(MediaStatus next, DateTime utcNow)
    {
        if (!IsTransitionAllowed(Status, next))
        {
            return Error.Conflict(
                "media.status.invalid_transition",
                $"Медиафайл не может перейти из статуса {Status} в статус {next}.");
        }

        Status = next;
        UpdatedAt = ToUtc(utcNow);
        return UnitResult.Success<Error>();
    }

    private static DateTime ToUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
}
