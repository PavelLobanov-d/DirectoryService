namespace FileService.Contracts;

public static class FileServiceRoutes
{
    public const string Files = "api/files";

    public static string File(Guid fileId) => $"{Files}/{fileId}";

    public static string FilesByTarget(
        string targetEntityType,
        Guid targetEntityId,
        int page,
        int pageSize) =>
        $"{Files}?targetEntityType={Uri.EscapeDataString(targetEntityType)}" +
        $"&targetEntityId={targetEntityId}&page={page}&pageSize={pageSize}";
}
