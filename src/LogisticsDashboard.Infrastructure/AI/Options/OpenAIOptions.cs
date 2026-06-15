using System.ComponentModel.DataAnnotations;

namespace LogisticsDashboard.Infrastructure.AI.Options;

public sealed class OpenAIOptions
{
    [Required]
    public string ApiKey { get; init; } = string.Empty;
    [Required]
    public string Endpoint { get; init; } = "https://api.openai.com/v1";
    [Required]
    public string Model { get; init; } = "gpt-4.1-mini";
}
