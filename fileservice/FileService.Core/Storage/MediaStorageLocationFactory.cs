using CSharpFunctionalExtensions;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.Storage;

public sealed class MediaStorageLocationFactory : IMediaStorageLocationFactory
{
    private readonly IStorageBucketResolver _bucketResolver;

    public MediaStorageLocationFactory(IStorageBucketResolver bucketResolver)
    {
        ArgumentNullException.ThrowIfNull(bucketResolver);
        _bucketResolver = bucketResolver;
    }

    public Result<MediaStorageLocation, Error> Create(MediaAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);

        Result<BucketName, Error> bucket = _bucketResolver.Resolve(asset.Purpose);
        if (bucket.IsFailure)
        {
            return bucket.Error;
        }

        Result<StorageKey, Error> key = StorageKeyFactory.Create(asset);
        if (key.IsFailure)
        {
            return key.Error;
        }

        return new MediaStorageLocation(bucket.Value, key.Value);
    }
}
