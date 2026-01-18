using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using WebApi.Configuration.Options;

namespace WebApi.Services.ElevenLabs;

public class ElevenLabsTextToSpeechService
{
    private readonly ElevenLabsSettings _settings;
    private readonly ILogger<ElevenLabsTextToSpeechService> _logger;
    private readonly HttpClient _httpClient;

    public ElevenLabsTextToSpeechService(
        IOptions<ElevenLabsSettings> settings,
        ILogger<ElevenLabsTextToSpeechService> logger,
        IHttpClientFactory httpClientFactory)
    {
        _settings = settings.Value;
        _logger = logger;
        _httpClient = httpClientFactory.CreateClient();
        _httpClient.DefaultRequestHeaders.Add("xi-api-key", _settings.ApiKey);
    }

    public async Task<Stream> TextToSpeechAsync(string text, string? voiceId = null, CancellationToken cancellationToken = default)
    {
        // Use default voice if not specified
        var voice = voiceId ?? "21m00Tcm4TlvDq8ikWAM"; // Rachel voice
        
        var url = $"https://api.elevenlabs.io/v1/text-to-speech/{voice}";
        
        var requestBody = new
        {
            text = text,
            model_id = "eleven_monolingual_v1",
            voice_settings = new
            {
                stability = 0.5,
                similarity_boost = 0.75
            }
        };

        var content = new StringContent(
            JsonSerializer.Serialize(requestBody),
            Encoding.UTF8,
            "application/json");

        _logger.LogInformation("Generating speech for text: {TextLength} characters", text.Length);
        
        var response = await _httpClient.PostAsync(url, content, cancellationToken);
        
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError("ElevenLabs TTS failed: {StatusCode} - {Error}", response.StatusCode, error);
            throw new HttpRequestException($"ElevenLabs TTS failed: {response.StatusCode}");
        }

        return await response.Content.ReadAsStreamAsync(cancellationToken);
    }
}
