using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using SpecCheckChatGPT.Models;

namespace SpecCheckChatGPT.Services;

public sealed class OpenAiComparisonService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;

    public OpenAiComparisonService(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _configuration = configuration;
    }

    public async Task<string> AskComparisonAsync(IReadOnlyCollection<ConstructionMachine> machines, string question, CancellationToken cancellationToken = default)
    {
        var apiKey = _configuration["OpenAI:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return "OpenAI API key is missing. Set OpenAI:ApiKey in appsettings or user secrets.";
        }

        var model = _configuration["OpenAI:Model"] ?? "gpt-4.1-mini";

        var machineJson = JsonSerializer.Serialize(machines, new JsonSerializerOptions
        {
            WriteIndented = true
        });

        var payload = new
        {
            model,
            input = new object[]
            {
                new
                {
                    role = "system",
                    content = new object[]
                    {
                        new
                        {
                            type = "input_text",
                            text = "You are a construction equipment analyst. Compare data precisely and answer only from provided JSON. If data is missing, state it clearly."
                        }
                    }
                },
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new
                        {
                            type = "input_text",
                            text = $"Machine data JSON:\n{machineJson}\n\nQuestion:\n{question}"
                        }
                    }
                }
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/responses")
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return $"OpenAI request failed ({(int)response.StatusCode}): {responseBody}";
        }

        return ExtractOutputText(responseBody) ?? "No text answer was returned by the model.";
    }

    private static string? ExtractOutputText(string responseJson)
    {
        using var doc = JsonDocument.Parse(responseJson);
        var root = doc.RootElement;

        if (root.TryGetProperty("output_text", out var outputText) && outputText.ValueKind == JsonValueKind.String)
        {
            return outputText.GetString();
        }

        if (!root.TryGetProperty("output", out var outputArray) || outputArray.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var parts = new List<string>();

        foreach (var item in outputArray.EnumerateArray())
        {
            if (!item.TryGetProperty("content", out var contentArray) || contentArray.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var content in contentArray.EnumerateArray())
            {
                if (content.TryGetProperty("text", out var textValue) && textValue.ValueKind == JsonValueKind.String)
                {
                    var text = textValue.GetString();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        parts.Add(text);
                    }
                }
            }
        }

        return parts.Count > 0 ? string.Join("\n\n", parts) : null;
    }
}
