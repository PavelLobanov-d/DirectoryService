using Xunit;

namespace FileService.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class FileServiceTestCollection : ICollectionFixture<FileServiceTestFixture>
{
    public const string Name = "FileService";
}
