using Amazon.S3;
using FileService.Infrastructure.S3;
using Xunit;

namespace FileService.UnitTests.Storage;

public sealed class S3ConfigTests
{
    [Fact]
    public void CreateS3Config_UsesServiceUrlWhenEndpointIsSet()
    {
        var options = new S3Options
        {
            Endpoint = "http://minio:9000",
            Region = "ru-central1",
            ForcePathStyle = true,
            UseSsl = false,
        };

        AmazonS3Config config = S3ServiceCollectionExtensions.CreateS3Config(options);

        Assert.Equal("http://minio:9000/", config.ServiceURL);
        Assert.Equal("ru-central1", config.AuthenticationRegion);
        Assert.Null(config.RegionEndpoint);
        Assert.True(config.ForcePathStyle);
        Assert.True(config.UseHttp);
    }

    [Fact]
    public void CreateS3Config_UsesRegionEndpointWhenEndpointIsEmpty()
    {
        var options = new S3Options
        {
            Endpoint = string.Empty,
            Region = "eu-west-1",
            UseSsl = true,
        };

        AmazonS3Config config = S3ServiceCollectionExtensions.CreateS3Config(options);

        Assert.NotNull(config.RegionEndpoint);
        Assert.Equal("eu-west-1", config.RegionEndpoint.SystemName);
        Assert.Null(config.ServiceURL);
        Assert.False(config.UseHttp);
    }

    [Fact]
    public void CreateS3Config_DefaultsRegionToUsEast1()
    {
        var options = new S3Options
        {
            Endpoint = string.Empty,
            Region = " ",
        };

        AmazonS3Config config = S3ServiceCollectionExtensions.CreateS3Config(options);

        Assert.NotNull(config.RegionEndpoint);
        Assert.Equal("us-east-1", config.RegionEndpoint.SystemName);
    }

    [Theory]
    [InlineData("https://storage.yandexcloud.net", true)]
    [InlineData("http://localhost:9000", false)]
    public void ShouldUseSsl_DetectsScheme(string endpoint, bool expected)
    {
        var options = new S3Options { Endpoint = endpoint, UseSsl = false };

        Assert.Equal(expected, options.ShouldUseSsl);
    }

    [Fact]
    public void EffectivePublicEndpoint_FallsBackToEndpoint()
    {
        var options = new S3Options { Endpoint = "http://minio:9000", PublicEndpoint = " " };
        Assert.Equal("http://minio:9000", options.EffectivePublicEndpoint);

        options.PublicEndpoint = "http://localhost:9000";
        Assert.Equal("http://localhost:9000", options.EffectivePublicEndpoint);
    }

    [Fact]
    public void CreateS3Config_UsesPublicEndpointForPresigning()
    {
        var options = new S3Options
        {
            Endpoint = "http://minio:9000",
            PublicEndpoint = "http://localhost:9000",
            Region = "us-east-1",
            UseSsl = false,
            ForcePathStyle = true,
        };

        AmazonS3Config config = S3ServiceCollectionExtensions.CreateS3Config(
            options,
            options.EffectivePublicEndpoint);

        Assert.Equal("http://localhost:9000/", config.ServiceURL);
        Assert.Equal("us-east-1", config.AuthenticationRegion);
        Assert.True(config.UseHttp);
    }

    [Theory]
    [InlineData("https://storage.example.com", true)]
    [InlineData("http://localhost:9000", false)]
    public void ShouldUseSslFor_DetectsSchemeOfGivenEndpoint(string endpoint, bool expected)
    {
        var options = new S3Options { Endpoint = "http://minio:9000", UseSsl = false };

        Assert.Equal(expected, options.ShouldUseSslFor(endpoint));
    }
}
