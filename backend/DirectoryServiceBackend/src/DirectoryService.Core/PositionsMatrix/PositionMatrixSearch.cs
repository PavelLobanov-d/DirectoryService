namespace DirectoryService.Core.PositionsMatrix;

/// <summary>
/// Общие правила поиска матричных должностей.
/// </summary>
public static class PositionMatrixSearch
{
    public static string EscapeLike(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
