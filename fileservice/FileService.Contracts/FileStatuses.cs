namespace FileService.Contracts;

public static class FileStatuses
{
    public const string PendingUpload = "PendingUpload";
    public const string Uploading = "Uploading";
    public const string Ready = "Ready";
    public const string Failed = "Failed";
    public const string Expired = "Expired";
    public const string Deleted = "Deleted";
}
