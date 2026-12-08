using FileService.Domain.MediaAssets.Storage;

namespace FileService.Core.Storage;

public sealed record MediaStorageLocation(BucketName Bucket, StorageKey Key);
