using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using WebApi.Configuration.Options;

namespace WebApi.Services.Speech;

public class SpeechToTextService
{
    private readonly ElevenLabsSettings _settings;
    private readonly ILogger<SpeechToTextService> _logger;

    public SpeechToTextService(
        IOptions<ElevenLabsSettings> settings,
        ILogger<SpeechToTextService> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<string> TranscribeAudioAsync(Stream audioStream, string fileName, CancellationToken cancellationToken = default)
    {
        using var ws = new ClientWebSocket();
        ws.Options.SetRequestHeader("xi-api-key", _settings.ApiKey);

        var url = $"wss://api.elevenlabs.io/v1/convai/conversation?agent_id={_settings.AgentId}";
        
        _logger.LogInformation("Connecting to ElevenLabs for transcription");
        await ws.ConnectAsync(new Uri(url), cancellationToken);

        var transcriptionTask = Task.Run(async () =>
        {
            var buffer = new byte[1024 * 16];
            string? transcription = null;

            while (ws.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult result;

                do
                {
                    result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
                    ms.Write(buffer, 0, result.Count);
                } while (!result.EndOfMessage);

                if (result.MessageType == WebSocketMessageType.Close)
                    break;

                if (result.MessageType == WebSocketMessageType.Text)
                {
                    var message = Encoding.UTF8.GetString(ms.ToArray());
                    var json = JsonDocument.Parse(message);
                    var type = json.RootElement.GetProperty("type").GetString();

                    if (type == "user_transcript")
                    {
                        transcription = json.RootElement.GetProperty("user_transcript_event")
                            .GetProperty("user_transcript").GetString();
                        _logger.LogInformation("Received transcription: {Text}", transcription);
                        break;
                    }
                }
            }

            return transcription ?? string.Empty;
        }, cancellationToken);

        using var memoryStream = new MemoryStream();
        await audioStream.CopyToAsync(memoryStream, cancellationToken);
        var audioBytes = memoryStream.ToArray();

        _logger.LogInformation("Sending audio for transcription: {Size} bytes", audioBytes.Length);
        await ws.SendAsync(new ArraySegment<byte>(audioBytes), WebSocketMessageType.Binary, true, cancellationToken);

        var timeoutTask = Task.Delay(TimeSpan.FromSeconds(30), cancellationToken);
        var completedTask = await Task.WhenAny(transcriptionTask, timeoutTask);

        if (completedTask == timeoutTask)
        {
            _logger.LogWarning("Transcription timed out");
            throw new TimeoutException("Transcription timed out");
        }

        var result = await transcriptionTask;
        
        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Transcription complete", CancellationToken.None);
        
        return result;
    }
}
