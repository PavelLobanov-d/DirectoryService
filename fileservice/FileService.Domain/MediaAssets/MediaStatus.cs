namespace FileService.Domain.MediaAssets;

public enum MediaStatus
{
    PendingUpload = 1,
    Uploading = 2,
    Ready = 3,
    Failed = 4,
    Expired = 5,
    Deleted = 6,
}
