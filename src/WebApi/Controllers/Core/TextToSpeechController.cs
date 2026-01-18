using Microsoft.AspNetCore.Mvc;
using WebApi.Services.ElevenLabs;

namespace WebApi.Controllers.Core;

[ApiController]
[Route("api/v1/tts")]
public class TextToSpeechController : ControllerBase
{
    private readonly ElevenLabsTextToSpeechService _ttsService;
    private readonly ILogger<TextToSpeechController> _logger;

    public TextToSpeechController(
        ElevenLabsTextToSpeechService ttsService,
        ILogger<TextToSpeechController> logger)
    {
        _ttsService = ttsService;
        _logger = logger;
    }

    [HttpPost]
    public async Task<IActionResult> GenerateSpeech([FromBody] TextToSpeechRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
        {
            return BadRequest(new { error = "Text is required" });
        }

        try
        {
            var audioStream = await _ttsService.TextToSpeechAsync(request.Text, request.VoiceId, cancellationToken);
            
            // Return audio as MP3
            return File(audioStream, "audio/mpeg");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate speech");
            return StatusCode(500, new { error = "Failed to generate speech" });
        }
    }
}

public record TextToSpeechRequest(string Text, string? VoiceId = null);
