using CSharpFunctionalExtensions;
using Shared.Kernel.ErrorsShared;
using System.Text.RegularExpressions;

namespace FileService.Domain.MediaAssets.ValueObjects;

public sealed partial record ExternalEntityType
{
    public const int MaxLength = 100;

    private ExternalEntityType(string value) => Value = value;

    public string Value { get; }

    public static Result<ExternalEntityType, Error> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Error.Validation("media.entity_type.required", "Тип целевой сущности обязателен.", "targetEntityType");

        string normalized = value.Trim().ToLowerInvariant();

        if (normalized.Length > MaxLength)
            return Error.Validation("media.entity_type.too_long", $"Тип целевой сущности должен содержать не более {MaxLength} символов.", "targetEntityType");

        if (!EntityTypeRegex().IsMatch(normalized))
            return Error.Validation("media.entity_type.invalid", "Тип целевой сущности может содержать строчные латинские буквы, цифры, точки, дефисы и подчёркивания.", "targetEntityType");

        return new ExternalEntityType(normalized);
    }

    public static ExternalEntityType Restore(string value) => new(value);

    public override string ToString() => Value;

    [GeneratedRegex("^[a-z][a-z0-9._-]{0,99}$", RegexOptions.Compiled, 1000)]
    private static partial Regex EntityTypeRegex();
}
