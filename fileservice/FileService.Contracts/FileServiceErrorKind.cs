namespace FileService.Contracts;

public enum FileServiceErrorKind
{
    Validation,
    NotFound,
    Conflict,
    Unauthorized,
    Forbidden,
    Server,
    Network,
    Timeout,
    CircuitOpen,
    Unexpected,
}
