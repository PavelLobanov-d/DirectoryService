using CSharpFunctionalExtensions;
using Shared.Kernel.ErrorsShared;

namespace FileService.Domain.MediaAssets.Storage;

public sealed partial record BucketName
{
    public const int MinLength = 3;
    public const int MaxLength = 63;

    private BucketName(string value) => Value = value;

    public string Value { get; }

    public static Result<BucketName, Error> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Error.Validation(
                "storage.bucket.required",
                "Имя bucket обязательно.",
                "bucket");
        }

        string normalized = value.Trim();

        if (normalized.Length is < MinLength or > MaxLength)
        {
            return Error.Validation(
                "storage.bucket.length",
                $"Имя bucket должно содержать от {MinLength} до {MaxLength} символов.",
                "bucket");
        }

        if (!BucketNameRegex().IsMatch(normalized))
        {
            return Error.Validation(
                "storage.bucket.invalid",
                "Имя bucket может содержать только строчные латинские буквы, цифры, точки и дефисы и не может начинаться или заканчиваться точкой или дефисом.",
                "bucket");
        }

        if (normalized.Contains("..", StringComparison.Ordinal))
        {
            return Error.Validation(
                "storage.bucket.adjacent_periods",
                "Имя bucket не может содержать две точки подряд.",
                "bucket");
        }

        if (System.Net.IPAddress.TryParse(normalized, out _))
        {
            return Error.Validation(
                "storage.bucket.ip_address",
                "Имя bucket не может быть IP-адресом.",
                "bucket");
        }

        return new BucketName(normalized);
    }

    public override string ToString() => Value;

    [System.Text.RegularExpressions.GeneratedRegex(
        "^[a-z0-9][a-z0-9.-]{1,61}[a-z0-9]$",
        System.Text.RegularExpressions.RegexOptions.Compiled,
        1000)]
    private static partial System.Text.RegularExpressions.Regex BucketNameRegex();
}
