using System.Net.WebSockets;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using WebApi.Configuration.Options;
using WebApi.Services.ElevenLabs;

namespace WebApi.Controllers.Core;

/// <summary>
/// Handles WebSocket communication with ElevenLabs conversational AI agents
/// </summary>
[ApiController]
[Route("api/v1/[controller]")]
public class ElevenLabsController : ControllerBase
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ElevenLabsController> _logger;

    public ElevenLabsController(
        IServiceProvider serviceProvider,
        ILogger<ElevenLabsController> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }
    /// <summary>
    /// WebSocket endpoint for real-time conversation with ElevenLabs agent
    /// </summary>
    /// <returns>WebSocket connection</returns>
    /// <response code="101">WebSocket connection established</response>
    /// <response code="400">Invalid WebSocket request</response>
    /// <remarks>
    /// Connect to this endpoint using WebSocket protocol:
    /// 
    ///     ws://localhost:7265/api/v1/elevenlabs/conversation
    ///     
    /// Or with authentication:
    /// 
    ///     ws://localhost:7265/api/v1/elevenlabs/conversation?access_token=YOUR_JWT_TOKEN
    ///
    /// Once connected, you can:
    /// 1. Send audio chunks as base64: {"user_audio_chunk": "base64_audio_data"}
    /// 2. Receive transcriptions, agent responses, and audio
    /// 3. Receive HTML elements from tool executions in extended_response messages
    /// 
    /// The server will automatically handle ping/pong and tool calls.
    /// HTML elements from the add_arrow tool will be included in agent responses.
    /// </remarks>
    [HttpGet("conversation")]
    public async Task ConnectWebSocket([FromQuery] bool textOnly = false)
    {
        if (!HttpContext.WebSockets.IsWebSocketRequest)
        {
            HttpContext.Response.StatusCode = 400;
            return;
        }

        using var webSocket = await HttpContext.WebSockets.AcceptWebSocketAsync();
        _logger.LogInformation("WebSocket connection established (textOnly: {TextOnly})", textOnly);

        // Create a new handler instance for this connection
        var handler = _serviceProvider.GetRequiredService<ElevenLabsWebSocketHandler>();
        
        try
        {
            await handler.HandleConnectionAsync(webSocket, textOnly, HttpContext.RequestAborted);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling WebSocket connection");
        }

        _logger.LogInformation("WebSocket connection closed");
    }
}
