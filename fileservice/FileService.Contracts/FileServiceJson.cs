using System.Text.Json;

namespace FileService.Contracts;

public static class FileServiceJson
{
    public static JsonSerializerOptions Default { get; } = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
    };
}
