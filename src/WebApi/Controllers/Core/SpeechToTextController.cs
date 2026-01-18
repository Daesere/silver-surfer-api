using Microsoft.AspNetCore.Mvc;
using WebApi.Services.Speech;

namespace WebApi.Controllers.Core;

[ApiController]
[Route("api/v1/stt")]
public class SpeechToTextController : ControllerBase
{
    private readonly SpeechToTextService _sttService;
    private readonly ILogger<SpeechToTextController> _logger;

    public SpeechToTextController(
        SpeechToTextService sttService,
        ILogger<SpeechToTextController> logger)
    {
        _sttService = sttService;
        _logger = logger;
    }

    [HttpPost]
    public async Task<IActionResult> TranscribeAudio(IFormFile audio, CancellationToken cancellationToken)
    {
        if (audio == null || audio.Length == 0)
        {
            return BadRequest(new { error = "Audio file is required" });
        }

        try
        {
            using var stream = audio.OpenReadStream();
            var transcription = await _sttService.TranscribeAudioAsync(stream, audio.FileName, cancellationToken);
            
            return Ok(new { text = transcription });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to transcribe audio");
            return StatusCode(500, new { error = "Failed to transcribe audio" });
        }
    }
}
