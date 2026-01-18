using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Web.Common.DTOs.ElevenLabs;
using WebApi.Configuration.Options;

namespace WebApi.Services.ElevenLabs;

/// <summary>
/// Service for interacting with ElevenLabs conversational AI agents
/// </summary>
public class ElevenLabsService
{
    private readonly HttpClient _httpClient;
    private readonly ElevenLabsSettings _settings;
    private readonly ILogger<ElevenLabsService> _logger;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public ElevenLabsService(
        HttpClient httpClient,
        IOptions<ElevenLabsSettings> settings,
        ILogger<ElevenLabsService> logger)
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _logger = logger;

        _httpClient.BaseAddress = new Uri(_settings.BaseUrl);
        _httpClient.DefaultRequestHeaders.Add("xi-api-key", _settings.ApiKey);
    }

    /// <summary>
    /// Send a text message to the ElevenLabs agent
    /// </summary>
    public async Task<ElevenLabsResponse> SendTextMessageAsync(
        ElevenLabsTextRequest request, 
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Sending text message to ElevenLabs agent {AgentId}", _settings.AgentId);

        var payload = new
        {
            text = request.Text,
            conversation_id = request.ConversationId
        };

        var content = new StringContent(
            JsonSerializer.Serialize(payload, JsonOptions),
            Encoding.UTF8,
            "application/json");

        var response = await _httpClient.PostAsync(
            $"/convai/conversation/{_settings.AgentId}/text",
            content,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError("ElevenLabs API error: {StatusCode} - {Error}", response.StatusCode, errorContent);
            response.EnsureSuccessStatusCode();
        }

        var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
        _logger.LogInformation("ElevenLabs response: {Response}", responseContent);
        var result = JsonSerializer.Deserialize<ElevenLabsApiResponse>(responseContent, JsonOptions);

        return MapToResponse(result);
    }

    /// <summary>
    /// Send an audio message to the ElevenLabs agent
    /// </summary>
    public async Task<ElevenLabsResponse> SendAudioMessageAsync(
        ElevenLabsAudioRequest request,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Sending audio message to ElevenLabs agent {AgentId}", _settings.AgentId);

        var audioBytes = Convert.FromBase64String(request.AudioData);
        
        using var content = new MultipartFormDataContent();
        
        var audioContent = new ByteArrayContent(audioBytes);
        audioContent.Headers.ContentType = new MediaTypeHeaderValue(GetMimeType(request.Format));
        content.Add(audioContent, "audio", $"audio.{request.Format}");

        if (!string.IsNullOrEmpty(request.ConversationId))
        {
            content.Add(new StringContent(request.ConversationId), "conversation_id");
        }

        var response = await _httpClient.PostAsync(
            $"/convai/conversation/{_settings.AgentId}/audio",
            content,
            cancellationToken);

        response.EnsureSuccessStatusCode();

        var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
        var result = JsonSerializer.Deserialize<ElevenLabsApiResponse>(responseContent);

        return MapToResponse(result);
    }

    /// <summary>
    /// Get conversation history
    /// </summary>
    public async Task<ConversationHistory> GetConversationHistoryAsync(
        string conversationId,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Fetching conversation history for {ConversationId}", conversationId);

        var response = await _httpClient.GetAsync(
            $"/convai/conversation/{conversationId}",
            cancellationToken);

        response.EnsureSuccessStatusCode();

        var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
        return JsonSerializer.Deserialize<ConversationHistory>(responseContent) 
               ?? new ConversationHistory();
    }

    private ElevenLabsResponse MapToResponse(ElevenLabsApiResponse? apiResponse)
    {
        if (apiResponse == null)
        {
            return new ElevenLabsResponse();
        }

        var htmlElements = new List<string>();
        
        // Extract HTML elements from tool results
        if (apiResponse.ToolResults != null)
        {
            foreach (var toolResult in apiResponse.ToolResults)
            {
                if (toolResult.ToolName == "add_arrow" && !string.IsNullOrEmpty(toolResult.Result))
                {
                    htmlElements.Add(toolResult.Result);
                }
            }
        }

        return new ElevenLabsResponse
        {
            ConversationId = apiResponse.ConversationId ?? string.Empty,
            Text = apiResponse.Text,
            AudioData = apiResponse.Audio,
            HtmlElements = htmlElements,
            IsConversationEnd = apiResponse.IsEnd
        };
    }

    private static string GetMimeType(string format)
    {
        return format.ToLowerInvariant() switch
        {
            "mp3" => "audio/mpeg",
            "wav" => "audio/wav",
            "webm" => "audio/webm",
            "ogg" => "audio/ogg",
            _ => "application/octet-stream"
        };
    }
}

// Internal classes for API response mapping
internal class ElevenLabsApiResponse
{
    public string? ConversationId { get; set; }
    public string? Text { get; set; }
    public string? Audio { get; set; }
    public bool IsEnd { get; set; }
    public List<ToolResultDto>? ToolResults { get; set; }
}

internal class ToolResultDto
{
    public string ToolName { get; set; } = string.Empty;
    public string Result { get; set; } = string.Empty;
}

public class ConversationHistory
{
    public string ConversationId { get; set; } = string.Empty;
    public List<ConversationMessage> Messages { get; set; } = new();
}

public class ConversationMessage
{
    public string Role { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
}
