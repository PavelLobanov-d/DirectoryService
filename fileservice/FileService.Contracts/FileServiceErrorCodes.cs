namespace FileService.Contracts;

public static class FileServiceErrorCodes
{
    public const string AssetNotFound = "media.not_found";
    public const string DownloadNotReady = "media.download.not_ready";
    public const string CompletionAlreadyDone = "media.completion.already_completed";
    public const string CompletionUploadNotFound = "media.completion.upload_not_found";
    public const string MultipartUploadNotFound = "media.multipart.upload_not_found";
    public const string TargetInvalid = "media.target.invalid";
}
