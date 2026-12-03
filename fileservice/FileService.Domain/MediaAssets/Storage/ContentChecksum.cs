using CSharpFunctionalExtensions;
using Shared.Kernel.ErrorsShared;
using System.Text.RegularExpressions;

namespace FileService.Domain.MediaAssets.Storage;

public sealed partial record ContentChecksum
{
    public const int Length = 64;

    private ContentChecksum(string value) => Value = value;

    public string Value { get; }

    public static Result<ContentChecksum, Error> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Error.Validation("media.checksum.required", "Контрольная сумма содержимого обязательна.", "checksum");

        string normalized = value.Trim().ToLowerInvariant();

        if (!Sha256Regex().IsMatch(normalized))
            return Error.Validation("media.checksum.invalid", "Контрольная сумма содержимого должна быть шестнадцатеричной строкой SHA-256.", "checksum");

        return new ContentChecksum(normalized);
    }

    public override string ToString() => Value;

    [GeneratedRegex("^[0-9a-f]{64}$", RegexOptions.Compiled, 1000)]
    private static partial Regex Sha256Regex();
}
