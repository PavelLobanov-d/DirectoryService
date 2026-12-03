using FileService.Domain.MediaAssets.ValueObjects;

namespace FileService.Domain.MediaAssets;

public sealed class DocumentMediaAsset : MediaAsset
{
    private DocumentMediaAsset()
    {
    }

    internal DocumentMediaAsset(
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
        : base(id, purpose, originalFileName, contentType, size, uploadedBy, target, isTemporary, temporaryLifetime, createdAt)
    {
    }

    public override MediaKind Kind => MediaKind.Document;
}
