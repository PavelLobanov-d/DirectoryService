namespace FileService.Infrastructure.S3;

public sealed class S3Options
{
    public const string SectionName = "S3Options";

    public string Endpoint { get; set; } = string.Empty;

    /// <summary>
    /// Адрес, по которому presigned-ссылки доступны клиенту.
    /// Если пусто, используется <see cref="Endpoint"/>.
    /// Схема должна совпадать с <see cref="Endpoint"/>, иначе подпись станет недействительной.
    /// </summary>
    public string PublicEndpoint { get; set; } = string.Empty;

    public string AccessKey { get; set; } = string.Empty;

    public string SecretKey { get; set; } = string.Empty;

    public string Region { get; set; } = "us-east-1";

    public bool UseSsl { get; set; }

    public bool ForcePathStyle { get; set; } = true;

    public int HealthCheckTimeoutSeconds { get; set; } = 5;

    public int RequestTimeoutSeconds { get; set; } = 30;

    public string EffectivePublicEndpoint =>
        string.IsNullOrWhiteSpace(PublicEndpoint) ? Endpoint : PublicEndpoint;

    public bool ShouldUseSsl => ShouldUseSslFor(Endpoint);

    public bool ShouldUseSslFor(string? endpoint) =>
        UseSsl ||
        (!string.IsNullOrWhiteSpace(endpoint) &&
         endpoint.StartsWith("https://", StringComparison.OrdinalIgnoreCase));
}
