using System.Text.Json.Serialization;

namespace DirectoryService.Contracts.Locations;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum LocationFileAvailability
{
    Available,
    NoContentUrl,
    Missing,
    Unavailable,
}
