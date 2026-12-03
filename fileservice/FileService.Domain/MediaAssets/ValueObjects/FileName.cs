using CSharpFunctionalExtensions;
using Shared.Kernel.ErrorsShared;

namespace FileService.Domain.MediaAssets.ValueObjects;

public sealed record FileName
{
    public const int MaxLength = 255;

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    private FileName(string value) => Value = value;

    public string Value { get; }

    public static Result<FileName, Error> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Error.Validation("media.file_name.required", "Имя файла обязательно.", "fileName");

        string normalized = value.Trim();

        if (normalized.Length > MaxLength)
            return Error.Validation("media.file_name.too_long", $"Имя файла должно содержать не более {MaxLength} символов.", "fileName");

        if (normalized is "." or "..")
            return Error.Validation("media.file_name.invalid", "Имя файла не может быть относительным сегментом пути.", "fileName");

        if (normalized.Contains('/') || normalized.Contains('\\'))
            return Error.Validation("media.file_name.path_separator", "Имя файла не может содержать разделители пути.", "fileName");

        if (normalized.Contains("..", StringComparison.Ordinal))
            return Error.Validation("media.file_name.path_traversal", "Имя файла не может содержать последовательности обхода пути.", "fileName");

        if (normalized.Any(char.IsControl))
            return Error.Validation("media.file_name.control_character", "Имя файла не может содержать управляющие символы.", "fileName");

        if (normalized.EndsWith('.') || normalized.EndsWith(' '))
            return Error.Validation("media.file_name.invalid_ending", "Имя файла не может оканчиваться точкой или пробелом.", "fileName");

        string nameWithoutExtension = Path.GetFileNameWithoutExtension(normalized);
        if (ReservedNames.Contains(nameWithoutExtension))
            return Error.Validation("media.file_name.reserved", "Имя файла зарезервировано операционной системой.", "fileName");

        return new FileName(normalized);
    }

    public override string ToString() => Value;
}
