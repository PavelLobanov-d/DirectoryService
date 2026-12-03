using CSharpFunctionalExtensions;
using Shared.Kernel.ErrorsShared;
using System.Text.RegularExpressions;

namespace FileService.Domain.MediaAssets.ValueObjects;

public sealed partial record MimeType
{
    public const int MaxLength = 127;

    private MimeType(string value) => Value = value;

    public string Value { get; }

    public static Result<MimeType, Error> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Error.Validation("media.mime_type.required", "MIME-тип обязателен.", "contentType");

        string normalized = value.Trim().ToLowerInvariant();

        if (normalized.Length > MaxLength)
            return Error.Validation("media.mime_type.too_long", $"MIME-тип должен содержать не более {MaxLength} символов.", "contentType");

        if (!MimeTypeRegex().IsMatch(normalized))
            return Error.Validation("media.mime_type.invalid", "MIME-тип должен иметь вид тип/подтип без параметров.", "contentType");

        return new MimeType(normalized);
    }

    public override string ToString() => Value;

    [GeneratedRegex("^[a-z0-9][a-z0-9!#$&^_.+-]{0,63}/[a-z0-9][a-z0-9!#$&^_.+-]{0,63}$", RegexOptions.Compiled, 1000)]
    private static partial Regex MimeTypeRegex();
}
