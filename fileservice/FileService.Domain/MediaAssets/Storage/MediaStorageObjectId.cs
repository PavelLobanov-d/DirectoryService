namespace FileService.Domain.MediaAssets.Storage;

public sealed record MediaStorageObjectId(Guid Value)
{
    public static MediaStorageObjectId New() => new(Guid.CreateVersion7());
}
