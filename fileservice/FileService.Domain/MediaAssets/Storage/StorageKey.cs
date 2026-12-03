using CSharpFunctionalExtensions;
using Shared.Kernel.ErrorsShared;
using System.Text.RegularExpressions;

namespace FileService.Domain.MediaAssets.Storage;

public sealed partial record StorageKey
{
    public const int MaxLength = 512;

    private StorageKey(string value) => Value = value;

    public string Value { get; }

    public static Result<StorageKey, Error> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Error.Validation("media.storage_key.required", "Ключ хранилища обязателен.", "storageKey");

        string normalized = value.Trim();

        if (normalized.Length > MaxLength)
            return Error.Validation("media.storage_key.too_long", $"Ключ хранилища должен содержать не более {MaxLength} символов.", "storageKey");

        if (normalized.Any(char.IsControl))
            return Error.Validation("media.storage_key.control_character", "Ключ хранилища не может содержать управляющие символы.", "storageKey");

        if (normalized.Contains('\\') || normalized.Contains(':'))
            return Error.Validation("media.storage_key.invalid_character", "Ключ хранилища не может содержать обратные слеши или двоеточия.", "storageKey");

        if (normalized.StartsWith('/') || normalized.EndsWith('/'))
            return Error.Validation("media.storage_key.absolute", "Ключ хранилища должен быть относительным и не может начинаться или заканчиваться слешем.", "storageKey");

        string[] segments = normalized.Split('/');
        if (segments.Any(segment => segment.Length == 0 || segment is "." or ".."))
            return Error.Validation("media.storage_key.path_traversal", "Ключ хранилища не может содержать пустые сегменты, точку или две точки.", "storageKey");

        if (segments.Any(segment => !SegmentRegex().IsMatch(segment)))
            return Error.Validation("media.storage_key.invalid_segment", "Каждый сегмент ключа хранилища может содержать только латинские буквы, цифры, точки, дефисы и подчёркивания.", "storageKey");

        return new StorageKey(normalized);
    }

    public override string ToString() => Value;

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]*$", RegexOptions.Compiled, 1000)]
    private static partial Regex SegmentRegex();
}
