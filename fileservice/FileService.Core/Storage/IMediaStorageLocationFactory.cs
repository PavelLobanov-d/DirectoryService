using CSharpFunctionalExtensions;
using FileService.Domain.MediaAssets;
using Shared.Kernel.ErrorsShared;

namespace FileService.Core.Storage;

public interface IMediaStorageLocationFactory
{
    Result<MediaStorageLocation, Error> Create(MediaAsset asset);
}
