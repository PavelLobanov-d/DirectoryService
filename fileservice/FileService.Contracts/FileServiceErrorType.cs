namespace FileService.Contracts;

public enum FileServiceErrorType
{
    None = 0,
    Validation = 1,
    Failure = 2,
    NotFound = 3,
    Conflict = 4,
    Authentication = 5,
    Authorization = 6,
}
