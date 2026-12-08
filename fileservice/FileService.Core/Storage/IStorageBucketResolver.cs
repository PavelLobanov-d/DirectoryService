using CSharpFunctionalExtensions;
using FileService.Domain.MediaAssets;
using FileService.Domain.MediaAssets.Storage;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.Storage;

public interface IStorageBucketResolver
{
    Result<BucketName, Error> Resolve(MediaPurpose purpose);

    Result<IReadOnlyCollection<BucketName>, Error> ResolveAll();
}
