using CSharpFunctionalExtensions;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.Storage;

/// <summary>
/// Рассчитывает размер части и число частей по ограничениям S3.
/// Алгоритм детерминирован: один размер файла всегда даёт один план.
/// </summary>
public static class MultipartPartSizeCalculator
{
    public const long MinimumPartSize = 5L * 1024 * 1024;
    public const long MaximumPartSize = 5L * 1024 * 1024 * 1024;
    public const long PreferredMaximumPartSize = 64L * 1024 * 1024;
    public const long MaximumObjectSize = 5L * 1024 * 1024 * 1024 * 1024;
    public const int MaximumParts = 10_000;
    public const int TargetParts = 8;

    public static Result<MultipartUploadPlan, Error> Calculate(long sizeBytes)
    {
        if (sizeBytes <= 0)
        {
            return Error.Validation(
                "media.multipart.size_invalid",
                "Размер файла для multipart-загрузки должен быть больше нуля.",
                "size");
        }

        if (sizeBytes > MaximumObjectSize)
        {
            return Error.Validation(
                "media.multipart.size_too_large",
                $"Размер файла не может превышать {MaximumObjectSize} байт.",
                "size");
        }

        long requiredByPartLimit = RoundUpToPartSize(CeilingDivide(sizeBytes, MaximumParts));
        long targetChunk = RoundUpToPartSize(CeilingDivide(sizeBytes, TargetParts));

        long chunkSize = Math.Max(
            requiredByPartLimit,
            Math.Min(targetChunk, PreferredMaximumPartSize));

        chunkSize = Math.Clamp(chunkSize, MinimumPartSize, MaximumPartSize);

        int partCount = (int)CeilingDivide(sizeBytes, chunkSize);

        if (partCount > MaximumParts)
        {
            chunkSize = Math.Clamp(
                RoundUpToPartSize(CeilingDivide(sizeBytes, MaximumParts)),
                MinimumPartSize,
                MaximumPartSize);

            partCount = (int)CeilingDivide(sizeBytes, chunkSize);
        }

        return new MultipartUploadPlan(chunkSize, partCount);
    }

    private static long RoundUpToPartSize(long bytes) =>
        CeilingDivide(bytes, MinimumPartSize) * MinimumPartSize;

    private static long CeilingDivide(long value, long divisor) =>
        value / divisor + (value % divisor == 0 ? 0 : 1);
}
