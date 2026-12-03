using CSharpFunctionalExtensions;
using FileService.Domain.MediaAssets.ValueObjects;
using Shared.Kernel.ErrorsShared;

namespace FileService.Domain.MediaAssets.Policies;

public sealed class MediaPolicy
{
    public MediaPolicy(
        MediaPurpose purpose,
        MediaKind kind,
        long maxSizeBytes,
        IEnumerable<string> allowedContentTypes)
    {
        Purpose = purpose;
        Kind = kind;
        MaxSizeBytes = maxSizeBytes;
        AllowedContentTypes = new HashSet<string>(allowedContentTypes, StringComparer.OrdinalIgnoreCase);
    }

    public MediaPurpose Purpose { get; }

    public MediaKind Kind { get; }

    public long MaxSizeBytes { get; }

    public IReadOnlySet<string> AllowedContentTypes { get; }

    public UnitResult<Error> Validate(MediaSize size, MimeType contentType)
    {
        if (size.Value > MaxSizeBytes)
        {
            return Error.Validation(
                "media.policy.size_exceeded",
                $"Размер файла {size.Value} превышает лимит {MaxSizeBytes} для назначения {Purpose}.",
                "size");
        }

        if (!AllowedContentTypes.Contains(contentType.Value))
        {
            return Error.Validation(
                "media.policy.content_type_not_allowed",
                $"MIME-тип {contentType.Value} не разрешён для назначения {Purpose}.",
                "contentType");
        }

        return UnitResult.Success<Error>();
    }
}
