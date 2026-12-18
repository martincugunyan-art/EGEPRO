using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using EgeUltra.AI.Abstractions;
using EgeUltra.Core.Abstractions;
using EgeUltra.Core.Models;

namespace EgeUltra.AI.OpenAi;

public sealed class OpenAiCompatibleTutorProvider : ITutorProvider
{
    private readonly HttpClient _httpClient;
    private readonly ISecretStore _secrets;
    private readonly IContentCatalog _catalog;

    public OpenAiCompatibleTutorProvider(HttpClient httpClient, ISecretStore secrets, IContentCatalog catalog)
    {
        _httpClient = httpClient;
        _secrets = secrets;
        _catalog = catalog;
        _httpClient.Timeout = TimeSpan.FromSeconds(60);
    }

    public string Endpoint { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public TutorProviderKind Kind => TutorProviderKind.ConnectedAi;
    public bool IsConfigured => Uri.TryCreate(Endpoint, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttps || uri.IsLoopback) && !string.IsNullOrWhiteSpace(Model) &&
        _secrets.TryRead("openai-api-key", out _);

    public async Task<TutorResponse> RespondAsync(TutorRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured) throw new InvalidOperationException("Connected AI is not configured. Check HTTPS endpoint, model and DPAPI key.");
        if (!_secrets.TryRead("openai-api-key", out var apiKey)) throw new InvalidOperationException("API key is unavailable.");
        var topic = request.TopicId is null ? null : _catalog.FindTopic(request.TopicId);
        var messages = new List<object>
        {
            new { role = "system", content = "Ты — репетитор EGE 80+ ULTRA. Объясняй поэтапно, не выдумывай официальные критерии ФИПИ, явно отличай авторские тренировочные материалы от официальных. Отвечай на русском, если пользователь пишет по-русски. " + (topic is null ? string.Empty : $"Тема: {topic.Title}. {topic.Content.ScientificExplanation}") }
        };
        foreach (var historical in request.ConversationHistory.TakeLast(12))
            messages.Add(new { role = "user", content = historical });
        messages.Add(new { role = "user", content = request.Message });
        var payload = new { model = Model, messages, temperature = 0.25, max_tokens = 1400 };
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, BuildChatCompletionsUri(Endpoint));
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        httpRequest.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"AI provider returned {(int)response.StatusCode}: {Truncate(responseText, 500)}");
        var answer = ExtractAnswer(responseText);
        return new TutorResponse(answer, Kind, topic?.Id, true, "Ответ получен от подключенного API. Проверяй экзаменационные утверждения по официальным материалам.");
    }

    private static Uri BuildChatCompletionsUri(string endpoint)
    {
        var value = endpoint.TrimEnd('/');
        if (!value.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)) value += "/chat/completions";
        return new Uri(value, UriKind.Absolute);
    }

    private static string ExtractAnswer(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
        {
            var choice = choices[0];
            if (choice.TryGetProperty("message", out var message) && message.TryGetProperty("content", out var content))
                return content.GetString() ?? string.Empty;
        }
        throw new InvalidDataException("AI response has no choices[0].message.content.");
    }

    private static string Truncate(string value, int length) => value.Length <= length ? value : value[..length] + "…";
}
