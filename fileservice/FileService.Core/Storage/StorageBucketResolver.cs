using CSharpFunctionalExtensions;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using Microsoft.Extensions.Options;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.Storage;

public sealed class StorageBucketResolver : IStorageBucketResolver
{
    private readonly ObjectStorageOptions _options;

    public StorageBucketResolver(IOptions<ObjectStorageOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
    }

    public Result<BucketName, Error> Resolve(MediaPurpose purpose)
    {
        string? bucketName = purpose switch
        {
            MediaPurpose.UserAvatar or MediaPurpose.CourseCover or MediaPurpose.MarkdownImage or MediaPurpose.OfficePhoto =>
                _options.PicturesBucket,
            MediaPurpose.VideoLesson => _options.VideosBucket,
            MediaPurpose.Attachment => _options.DocumentsBucket,
            _ => null,
        };

        if (bucketName is null)
        {
            return Error.Validation(
                "storage.bucket.unknown_purpose",
                $"Для назначения {purpose} не настроен bucket.",
                "purpose");
        }

        return BucketName.Create(bucketName);
    }

    public Result<IReadOnlyCollection<BucketName>, Error> ResolveAll()
    {
        string[] configuredNames =
        [
            _options.PicturesBucket,
            _options.VideosBucket,
            _options.DocumentsBucket,
        ];

        var buckets = new List<BucketName>(configuredNames.Length);

        foreach (string configuredName in configuredNames)
        {
            Result<BucketName, Error> result = BucketName.Create(configuredName);
            if (result.IsFailure)
            {
                return result.Error;
            }

            if (!buckets.Contains(result.Value))
            {
                buckets.Add(result.Value);
            }
        }

        return buckets;
    }
}
