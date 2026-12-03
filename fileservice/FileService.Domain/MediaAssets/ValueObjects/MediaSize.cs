using CSharpFunctionalExtensions;
using Shared.Kernel.ErrorsShared;

namespace FileService.Domain.MediaAssets.ValueObjects;

public sealed record MediaSize
{
    public const long MaxAllowedBytes = 5L * 1024 * 1024 * 1024;

    private MediaSize(long value) => Value = value;

    public long Value { get; }

    public static Result<MediaSize, Error> Create(long value)
    {
        if (value <= 0)
            return Error.Validation("media.size.positive", "Размер файла должен быть больше нуля.", "size");

        if (value > MaxAllowedBytes)
            return Error.Validation("media.size.too_large", $"Размер файла не может превышать {MaxAllowedBytes} байт.", "size");

        return new MediaSize(value);
    }
}
