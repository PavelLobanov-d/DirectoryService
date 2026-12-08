namespace DirectoryService.Contracts.Locations;

public record LocationAttachmentResponse(
    Guid Id,
    Guid MediaAssetId,
    string Kind,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Purpose,
    DateTime AttachedAt,
    DateTime UpdatedAt,
    LocationFileAvailability Availability,
    bool IsMetadataStale,
    string? ContentUrl,
    DateTime? ContentUrlExpiresAtUtc);
