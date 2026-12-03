using CSharpFunctionalExtensions;
using Shared.Kernel.ErrorsShared;
using System.Text.RegularExpressions;

namespace FileService.Domain.MediaAssets.Storage;

public sealed partial record StorageETag
{
    public const int MaxLength = 128;

    private StorageETag(string value) => Value = value;

    public string Value { get; }

    public static Result<StorageETag, Error> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Error.Validation("media.etag.required", "ETag объекта хранилища обязателен.", "etag");

        string normalized = value.Trim();

        if (!ETagRegex().IsMatch(normalized))
            return Error.Validation("media.etag.invalid", "ETag объекта хранилища может содержать только печатные символы.", "etag");

        return new StorageETag(normalized);
    }

    public override string ToString() => Value;

    [GeneratedRegex("^[!-~]{1,128}$", RegexOptions.Compiled, 1000)]
    private static partial Regex ETagRegex();
}
