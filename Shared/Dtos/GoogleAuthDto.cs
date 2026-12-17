using System.Text.Json.Serialization;

namespace IurixBlazor.Shared.Dtos;

public sealed class GoogleAuthDto
{
    [JsonPropertyName("linked")]
    public bool Linked { get; set; }

    [JsonPropertyName("canRefresh")]
    public bool CanRefresh { get; set; }

    [JsonPropertyName("expira")]
    public DateTimeOffset? Expira { get; set; }

    [JsonPropertyName("email")]
    public string? Email { get; set; }
}
