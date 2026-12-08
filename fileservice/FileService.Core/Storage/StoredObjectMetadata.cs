using FileService.Domain.MediaAssets.Storage;
using FileService.Domain.MediaAssets.ValueObjects;

namespace FileService.Core.Storage;

public sealed record StoredObjectMetadata(
    StorageKey Key,
    long SizeBytes,
    MimeType ContentType,
    string ETag,
    DateTime LastModifiedUtc,
    string? ChecksumSha256);
