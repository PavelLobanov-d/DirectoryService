namespace FileService.Contracts;

public sealed class FileServiceResult<T>
{
    private readonly T? _value;

    private FileServiceResult(T? value, FileServiceError? error)
    {
        _value = value;
        Error = error;
    }

    public bool IsSuccess => Error is null;

    public T Value => _value!;

    public FileServiceError? Error { get; }

    public static FileServiceResult<T> Success(T value) => new(value, null);

    public static FileServiceResult<T> Failure(FileServiceError error) => new(default, error);

    public TResult Match<TResult>(
        Func<T, TResult> onSuccess,
        Func<FileServiceError, TResult> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return IsSuccess
            ? onSuccess(Value)
            : onFailure(Error!);
    }
}
