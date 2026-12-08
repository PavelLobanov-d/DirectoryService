namespace DirectoryService.Contracts.Locations;

public record AttachLocationFileRequest(
    Guid MediaAssetId,
    string? Kind = null);
