using System.Net;
using System.Text.Json;
using FileService.Contracts;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace FileService.Client;

public sealed class FileServiceClient : IFileServiceClient
{
    private readonly HttpClient _httpClient;

    public FileServiceClient(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _httpClient = httpClient;
    }

    public Task<FileServiceResult<FileDescriptor>> GetFileAsync(
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        if (fileId == Guid.Empty)
            return Task.FromResult(InvalidFileId<FileDescriptor>());

        return SendAsync<FileDescriptor>(
            () => _httpClient.GetAsync(FileServiceRoutes.File(fileId), cancellationToken),
            cancellationToken);
    }

    public async Task<FileServiceResult<FileMetadata>> GetMetadataAsync(
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        FileServiceResult<FileDescriptor> result = await GetFileAsync(fileId, cancellationToken)
            .ConfigureAwait(false);

        return result.Match(
            file => FileServiceResult<FileMetadata>.Success(new FileMetadata(
                file.FileId,
                file.FileName,
                file.Status,
                file.ContentType,
                file.SizeBytes,
                file.Purpose,
                file.IsTemporary,
                file.TargetEntityType,
                file.TargetEntityId,
                file.CreatedAtUtc)),
            FileServiceResult<FileMetadata>.Failure);
    }

    public async Task<FileServiceResult<FileContentUrl>> GetContentUrlAsync(
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        FileServiceResult<FileDescriptor> result = await GetFileAsync(fileId, cancellationToken)
            .ConfigureAwait(false);

        if (result.IsSuccess)
        {
            FileDescriptor file = result.Value;

            if (!string.IsNullOrWhiteSpace(file.DownloadUrl) &&
                !string.IsNullOrWhiteSpace(file.Method) &&
                file.ExpiresAtUtc is not null)
            {
                return FileServiceResult<FileContentUrl>.Success(new FileContentUrl(
                    file.FileId,
                    file.DownloadUrl,
                    file.Method,
                    file.ExpiresAtUtc.Value));
            }

            return FileServiceResult<FileContentUrl>.Failure(new FileServiceError(
                FileServiceErrorKind.Conflict,
                FileServiceErrorCodes.DownloadNotReady,
                $"File {file.FileId} does not have an active content URL in status {file.Status}.",
                (int)HttpStatusCode.Conflict,
                IsTransient: false));
        }

        return FileServiceResult<FileContentUrl>.Failure(result.Error!);
    }

    public async Task<FileServiceResult<FileState>> GetStateAsync(
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        FileServiceResult<FileDescriptor> result = await GetFileAsync(fileId, cancellationToken)
            .ConfigureAwait(false);

        return result.Match(
            file => FileServiceResult<FileState>.Success(new FileState(
                file.FileId,
                file.Status,
                string.Equals(file.Status, FileStatuses.Ready, StringComparison.Ordinal),
                !string.IsNullOrWhiteSpace(file.DownloadUrl))),
            FileServiceResult<FileState>.Failure);
    }

    public Task<FileServiceResult<IReadOnlyList<FileDescriptor>>> GetFilesByTargetAsync(
        string targetEntityType,
        Guid targetEntityId,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(targetEntityType) || targetEntityId == Guid.Empty)
        {
            return Task.FromResult(FileServiceResult<IReadOnlyList<FileDescriptor>>.Failure(
                new FileServiceError(
                    FileServiceErrorKind.Validation,
                    FileServiceErrorCodes.TargetInvalid,
                    "Target entity type and identifier are required.",
                    (int)HttpStatusCode.BadRequest,
                    IsTransient: false)));
        }

        if (page < 1 || pageSize is < 1 or > 100)
        {
            return Task.FromResult(FileServiceResult<IReadOnlyList<FileDescriptor>>.Failure(
                new FileServiceError(
                    FileServiceErrorKind.Validation,
                    "media.list.pagination_invalid",
                    "Pagination parameters are invalid.",
                    (int)HttpStatusCode.BadRequest,
                    IsTransient: false)));
        }

        return SendListAsync(
            () => _httpClient.GetAsync(
                FileServiceRoutes.FilesByTarget(targetEntityType, targetEntityId, page, pageSize),
                cancellationToken),
            cancellationToken);
    }

    private static async Task<FileServiceResult<T>> SendAsync<T>(
        Func<Task<HttpResponseMessage>> send,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await send().ConfigureAwait(false);
            return await ReadAsync<T>(response, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (TaskCanceledException)
        {
            return FileServiceResult<T>.Failure(TimeoutError());
        }
        catch (TimeoutRejectedException)
        {
            return FileServiceResult<T>.Failure(TimeoutError());
        }
        catch (HttpRequestException exception)
        {
            return FileServiceResult<T>.Failure(NetworkError(exception.Message));
        }
        catch (BrokenCircuitException exception)
        {
            return FileServiceResult<T>.Failure(CircuitOpenError(exception.Message));
        }
        catch (Exception exception)
        {
            return FileServiceResult<T>.Failure(UnexpectedError(exception.Message));
        }
    }

    private static async Task<FileServiceResult<IReadOnlyList<FileDescriptor>>> SendListAsync(
        Func<Task<HttpResponseMessage>> send,
        CancellationToken cancellationToken)
    {
        FileServiceResult<List<FileDescriptor>> result = await SendAsync<List<FileDescriptor>>(
                send,
                cancellationToken)
            .ConfigureAwait(false);

        return result.Match(
            files => FileServiceResult<IReadOnlyList<FileDescriptor>>.Success(files),
            FileServiceResult<IReadOnlyList<FileDescriptor>>.Failure);
    }

    private static async Task<FileServiceResult<T>> ReadAsync<T>(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(body))
            return FileServiceResult<T>.Failure(StatusError(response.StatusCode));

        FileServiceEnvelope<T>? envelope;

        try
        {
            envelope = JsonSerializer.Deserialize<FileServiceEnvelope<T>>(body, FileServiceJson.Default);
        }
        catch (JsonException exception)
        {
            return FileServiceResult<T>.Failure(UnexpectedError(exception.Message));
        }

        if (envelope is null)
            return FileServiceResult<T>.Failure(UnexpectedError("File Service returned an empty response."));

        if (envelope.IsError || envelope.Errors is { Count: > 0 })
        {
            FileServiceErrorPayload? error = envelope.Errors?.FirstOrDefault();

            return FileServiceResult<T>.Failure(error is null
                ? StatusError(response.StatusCode)
                : DomainError(error, response.StatusCode));
        }

        if (!response.IsSuccessStatusCode)
            return FileServiceResult<T>.Failure(StatusError(response.StatusCode));

        if (envelope.Result is null)
            return FileServiceResult<T>.Failure(UnexpectedError("File Service returned no result."));

        return FileServiceResult<T>.Success(envelope.Result);
    }

    private static FileServiceError DomainError(
        FileServiceErrorPayload payload,
        HttpStatusCode statusCode)
    {
        FileServiceErrorKind kind = payload.Type switch
        {
            FileServiceErrorType.Validation => FileServiceErrorKind.Validation,
            FileServiceErrorType.NotFound => FileServiceErrorKind.NotFound,
            FileServiceErrorType.Conflict => FileServiceErrorKind.Conflict,
            FileServiceErrorType.Authentication => FileServiceErrorKind.Unauthorized,
            FileServiceErrorType.Authorization => FileServiceErrorKind.Forbidden,
            FileServiceErrorType.Failure => FileServiceErrorKind.Server,
            _ => FileServiceErrorKind.Unexpected,
        };

        bool isTransient = kind == FileServiceErrorKind.Server &&
                           ((int)statusCode >= 500 ||
                            statusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests);

        return new FileServiceError(
            kind,
            payload.Code,
            payload.Message,
            (int)statusCode,
            isTransient);
    }

    private static FileServiceError StatusError(HttpStatusCode statusCode)
    {
        FileServiceErrorKind kind = statusCode switch
        {
            HttpStatusCode.BadRequest => FileServiceErrorKind.Validation,
            HttpStatusCode.Unauthorized => FileServiceErrorKind.Unauthorized,
            HttpStatusCode.Forbidden => FileServiceErrorKind.Forbidden,
            HttpStatusCode.NotFound => FileServiceErrorKind.NotFound,
            HttpStatusCode.Conflict => FileServiceErrorKind.Conflict,
            HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests => FileServiceErrorKind.Server,
            _ when (int)statusCode >= 500 => FileServiceErrorKind.Server,
            _ => FileServiceErrorKind.Unexpected,
        };

        bool isTransient = statusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests ||
                           (int)statusCode >= 500;

        return new FileServiceError(
            kind,
            $"file_service.http_{(int)statusCode}",
            $"File Service returned HTTP {(int)statusCode}.",
            (int)statusCode,
            isTransient);
    }

    private static FileServiceError TimeoutError() =>
        new(
            FileServiceErrorKind.Timeout,
            "file_service.timeout",
            "File Service did not respond in time.",
            null,
            IsTransient: true);

    private static FileServiceError NetworkError(string message) =>
        new(
            FileServiceErrorKind.Network,
            "file_service.network",
            message,
            null,
            IsTransient: true);

    private static FileServiceError CircuitOpenError(string message) =>
        new(
            FileServiceErrorKind.CircuitOpen,
            "file_service.circuit_open",
            message,
            null,
            IsTransient: true);

    private static FileServiceError UnexpectedError(string message) =>
        new(
            FileServiceErrorKind.Unexpected,
            "file_service.unexpected",
            message,
            null,
            IsTransient: false);

    private static FileServiceResult<T> InvalidFileId<T>() =>
        FileServiceResult<T>.Failure(new FileServiceError(
            FileServiceErrorKind.Validation,
            "file_service.file_id_required",
            "File identifier is required.",
            (int)HttpStatusCode.BadRequest,
            IsTransient: false));
}
