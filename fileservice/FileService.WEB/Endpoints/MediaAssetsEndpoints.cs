using CSharpFunctionalExtensions;
using FileService.Core.MediaAssets.Get;
using FileService.Core.MediaAssets.Lifecycle;
using FileService.Core.MediaAssets.Multipart;
using FileService.Core.MediaAssets.Upload;
using FileService.Core.Storage;
using FileService.Domain.MediaAssets;
using FileService.WEB.Contracts;
using Microsoft.AspNetCore.Mvc;
using Shared.Core.Abstractions;
using Shared.Kernel.ErrorsShared;
using Shared.Kernel.Results;

using HttpResult = Microsoft.AspNetCore.Http.IResult;

namespace FileService.WEB.Endpoints;

public static class MediaAssetsEndpoints
{
    public static IEndpointRouteBuilder MapMediaAssetsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        RouteGroupBuilder group = endpoints
            .MapGroup("/api/files")
            .WithTags("Files");

        MapFileRoutes(group);
        MapMultipartRoutes(group);

        return endpoints;
    }

    private static void MapFileRoutes(RouteGroupBuilder group)
    {
        group.MapPost("/upload", InitiateUploadAsync)
            .WithName("InitiateFileUpload")
            .Produces<Envelope>(StatusCodes.Status400BadRequest)
            .Produces<Envelope>(StatusCodes.Status409Conflict)
            .Produces<Envelope>(StatusCodes.Status500InternalServerError);

        group.MapPost("/{fileId:guid}/complete", CompleteUploadAsync)
            .WithName("CompleteFileUpload")
            .Produces<Envelope>(StatusCodes.Status400BadRequest)
            .Produces<Envelope>(StatusCodes.Status404NotFound)
            .Produces<Envelope>(StatusCodes.Status409Conflict)
            .Produces<Envelope>(StatusCodes.Status500InternalServerError);

        group.MapGet("", ListFilesAsync)
            .WithName("ListFilesByTarget")
            .Produces<Envelope>(StatusCodes.Status400BadRequest)
            .Produces<Envelope>(StatusCodes.Status500InternalServerError);

        group.MapGet("/{fileId:guid}", GetFileAsync)
            .WithName("GetFile")
            .Produces<Envelope>(StatusCodes.Status400BadRequest)
            .Produces<Envelope>(StatusCodes.Status404NotFound)
            .Produces<Envelope>(StatusCodes.Status500InternalServerError);

        group.MapPost("/{fileId:guid}/cancel", CancelUploadAsync)
            .WithName("CancelFileUpload")
            .Produces<Envelope>(StatusCodes.Status400BadRequest)
            .Produces<Envelope>(StatusCodes.Status404NotFound)
            .Produces<Envelope>(StatusCodes.Status409Conflict)
            .Produces<Envelope>(StatusCodes.Status500InternalServerError);

        group.MapDelete("/{fileId:guid}", DeleteFileAsync)
            .WithName("DeleteFile")
            .Produces<Envelope>(StatusCodes.Status400BadRequest)
            .Produces<Envelope>(StatusCodes.Status404NotFound)
            .Produces<Envelope>(StatusCodes.Status500InternalServerError);
    }

    private static void MapMultipartRoutes(RouteGroupBuilder group)
    {
        group.MapPost("/multipart/start", StartMultipartAsync)
            .WithName("StartMultipartUpload")
            .Produces<Envelope>(StatusCodes.Status400BadRequest)
            .Produces<Envelope>(StatusCodes.Status409Conflict)
            .Produces<Envelope>(StatusCodes.Status500InternalServerError);

        group.MapPost("/multipart/complete", CompleteMultipartAsync)
            .WithName("CompleteMultipartUpload")
            .Produces<Envelope>(StatusCodes.Status400BadRequest)
            .Produces<Envelope>(StatusCodes.Status404NotFound)
            .Produces<Envelope>(StatusCodes.Status409Conflict)
            .Produces<Envelope>(StatusCodes.Status500InternalServerError);

        group.MapPost("/multipart/abort", AbortMultipartAsync)
            .WithName("AbortMultipartUpload")
            .Produces<Envelope>(StatusCodes.Status400BadRequest)
            .Produces<Envelope>(StatusCodes.Status404NotFound)
            .Produces<Envelope>(StatusCodes.Status409Conflict)
            .Produces<Envelope>(StatusCodes.Status500InternalServerError);
    }

    private static async Task<HttpResult> InitiateUploadAsync(
        [FromBody] InitiateUploadRequest request,
        [FromServices] ICommandHandler<InitiateUploadResponse, InitiateUploadCommand> handler,
        CancellationToken cancellationToken)
    {
        if (!TryParsePurpose(request.Purpose, out MediaPurpose purpose))
        {
            Error error = Error.Validation(
                "media.purpose.invalid",
                "Назначение файла неизвестно.",
                "purpose");

            return new EndPointResult<InitiateUploadResponse>(
                Result.Failure<InitiateUploadResponse, Errors>(error));
        }

        var command = new InitiateUploadCommand(
            purpose,
            request.FileName ?? string.Empty,
            request.ContentType ?? string.Empty,
            request.SizeBytes,
            request.UploadedBy,
            request.TargetEntityType,
            request.TargetEntityId,
            request.IsTemporary);

        Result<InitiateUploadResponse, Errors> result = await handler
            .ExecuteAsync(command, cancellationToken)
            .ConfigureAwait(false);

        return new EndPointResult<InitiateUploadResponse>(result);
    }

    private static async Task<HttpResult> CompleteUploadAsync(
        Guid fileId,
        [FromServices] ICommandHandler<CompleteUploadResponse, CompleteUploadCommand> handler,
        CancellationToken cancellationToken)
    {
        Result<CompleteUploadResponse, Errors> result = await handler
            .ExecuteAsync(new CompleteUploadCommand(fileId), cancellationToken)
            .ConfigureAwait(false);

        return new EndPointResult<CompleteUploadResponse>(result);
    }

    private static async Task<HttpResult> GetFileAsync(
        Guid fileId,
        [FromServices] ICommandHandler<MediaFileResponse, GetMediaFileQuery> handler,
        CancellationToken cancellationToken)
    {
        Result<MediaFileResponse, Errors> result = await handler
            .ExecuteAsync(new GetMediaFileQuery(fileId), cancellationToken)
            .ConfigureAwait(false);

        return new EndPointResult<MediaFileResponse>(result);
    }

    private static async Task<HttpResult> ListFilesAsync(
        [FromQuery] string? targetEntityType,
        [FromQuery] Guid? targetEntityId,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        [FromServices] ICommandHandler<IReadOnlyList<MediaFileResponse>, ListMediaFilesQuery> handler,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<MediaFileResponse>, Errors> result = await handler
            .ExecuteAsync(
                new ListMediaFilesQuery(
                    targetEntityType,
                    targetEntityId,
                    page ?? 1,
                    pageSize ?? 20),
                cancellationToken)
            .ConfigureAwait(false);

        return new EndPointResult<IReadOnlyList<MediaFileResponse>>(result);
    }

    private static async Task<HttpResult> CancelUploadAsync(
        Guid fileId,
        [FromServices] ICommandHandler<MediaFileLifecycleResponse, CancelUploadCommand> handler,
        CancellationToken cancellationToken)
    {
        Result<MediaFileLifecycleResponse, Errors> result = await handler
            .ExecuteAsync(new CancelUploadCommand(fileId), cancellationToken)
            .ConfigureAwait(false);

        return new EndPointResult<MediaFileLifecycleResponse>(result);
    }

    private static async Task<HttpResult> DeleteFileAsync(
        Guid fileId,
        [FromServices] ICommandHandler<MediaFileLifecycleResponse, DeleteMediaFileCommand> handler,
        CancellationToken cancellationToken)
    {
        Result<MediaFileLifecycleResponse, Errors> result = await handler
            .ExecuteAsync(new DeleteMediaFileCommand(fileId), cancellationToken)
            .ConfigureAwait(false);

        return new EndPointResult<MediaFileLifecycleResponse>(result);
    }

    private static async Task<HttpResult> StartMultipartAsync(
        [FromBody] MultipartStartRequest request,
        [FromServices] ICommandHandler<MultipartStartResponse, MultipartStartCommand> handler,
        CancellationToken cancellationToken)
    {
        if (!TryParsePurpose(request.Purpose, out MediaPurpose purpose))
        {
            Error error = Error.Validation(
                "media.purpose.invalid",
                "Назначение файла неизвестно.",
                "purpose");

            return new EndPointResult<MultipartStartResponse>(
                Result.Failure<MultipartStartResponse, Errors>(error));
        }

        var command = new MultipartStartCommand(
            purpose,
            request.FileName ?? string.Empty,
            request.ContentType ?? string.Empty,
            request.SizeBytes,
            request.UploadedBy,
            request.TargetEntityType,
            request.TargetEntityId,
            request.IsTemporary);

        Result<MultipartStartResponse, Errors> result = await handler
            .ExecuteAsync(command, cancellationToken)
            .ConfigureAwait(false);

        return new EndPointResult<MultipartStartResponse>(result);
    }

    private static async Task<HttpResult> CompleteMultipartAsync(
        [FromBody] MultipartCompleteRequest request,
        [FromServices] ICommandHandler<MultipartCompleteResponse, MultipartCompleteCommand> handler,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<MultipartUploadPartETag> parts = request.Parts is null
            ? []
            : request.Parts
                .Select(part => new MultipartUploadPartETag(part.PartNumber, part.ETag ?? string.Empty))
                .ToList();

        var command = new MultipartCompleteCommand(request.MediaAssetId, request.UploadId, parts);

        Result<MultipartCompleteResponse, Errors> result = await handler
            .ExecuteAsync(command, cancellationToken)
            .ConfigureAwait(false);

        return new EndPointResult<MultipartCompleteResponse>(result);
    }

    private static async Task<HttpResult> AbortMultipartAsync(
        [FromBody] MultipartAbortRequest request,
        [FromServices] ICommandHandler<MultipartAbortResponse, MultipartAbortCommand> handler,
        CancellationToken cancellationToken)
    {
        var command = new MultipartAbortCommand(request.MediaAssetId, request.UploadId);

        Result<MultipartAbortResponse, Errors> result = await handler
            .ExecuteAsync(command, cancellationToken)
            .ConfigureAwait(false);

        return new EndPointResult<MultipartAbortResponse>(result);
    }

    private static bool TryParsePurpose(string? value, out MediaPurpose purpose)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            purpose = default;
            return false;
        }

        return Enum.TryParse(value, ignoreCase: true, out purpose) && Enum.IsDefined(purpose);
    }
}
