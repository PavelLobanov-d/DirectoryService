using CSharpFunctionalExtensions;
using DirectoryService.Contracts.PositionsMatrix;
using DirectoryService.Domain.PositionsMatrix;

namespace DirectoryService.Core.PositionsMatrix;

public interface IPositionMatrixService
{
    public Task<Result<PositionMatrix?, Error>> GetByIdAsync(
        Guid positionMatrixId,
        CancellationToken cancellationToken = default);
    public Task<Result<bool, Errors>> UpdateAsync(
        Guid positionMatrixId,
        UpdatePositionMatrixDto? positionDto,
        CancellationToken cancellationToken = default);
    public Task<Result<bool, Errors>> UpdateAsync(
        PositionMatrix positionMatrix,
        UpdatePositionMatrixDto? positionDto,
        CancellationToken cancellationToken = default);
    public Task<Result<PositionMatrix?, Error>> FindChildByIdAsync(
        PositionMatrix positionMatrix,
        PositionMatrixId findPositionId,
        CancellationToken cancellationToken = default,
        PositionMatrixId[]? availableParentIds = null);
}
