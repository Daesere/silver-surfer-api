using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Web.Common.DTOs.ElevenLabs;
using WebApi.Configuration.Options;

namespace WebApi.Services.ElevenLabs;

/// <summary>
/// Handles WebSocket proxy between client and ElevenLabs
/// </summary>
public class ElevenLabsWebSocketHandler
{
    private readonly ElevenLabsSettings _settings;
    private readonly ILogger<ElevenLabsWebSocketHandler> _logger;
    private readonly List<string> _htmlElements = new();
    private static int _connectionCounter = 0;

    public ElevenLabsWebSocketHandler(
        IOptions<ElevenLabsSettings> settings,
        ILogger<ElevenLabsWebSocketHandler> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task HandleConnectionAsync(WebSocket clientWebSocket, bool textOnly, CancellationToken cancellationToken)
    {
        var connectionId = Interlocked.Increment(ref _connectionCounter);
        _logger.LogInformation("[Connection {ConnectionId}] Starting new WebSocket connection", connectionId);
        
        // Create idle timeout cancellation token
        using var idleTimeoutCts = new CancellationTokenSource();
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, idleTimeoutCts.Token);
        
        // Connect to ElevenLabs
        var elevenLabsWs = new ClientWebSocket();
        elevenLabsWs.Options.SetRequestHeader("xi-api-key", _settings.ApiKey);
        
        var elevenLabsUrl = $"wss://api.elevenlabs.io/v1/convai/conversation?agent_id={_settings.AgentId}";
        
        _logger.LogInformation("[Connection {ConnectionId}] Connecting to ElevenLabs: {Url} (textOnly: FORCED, idleTimeout: {Timeout}s)", 
            connectionId, elevenLabsUrl, _settings.IdleTimeoutSeconds);
        await elevenLabsWs.ConnectAsync(new Uri(elevenLabsUrl), cancellationToken);
        _logger.LogInformation("[Connection {ConnectionId}] Connected to ElevenLabs WebSocket", connectionId);
        
        // Always force textOnly mode (voice disabled for cost control)
        var configOverride = JsonSerializer.Serialize(new
        {
            type = "conversation_initiation_client_data",
            conversation_config_override = new
            {
                conversation = new
                {
                    textOnly = true
                }
            }
        });
        var bytes = Encoding.UTF8.GetBytes(configOverride);
        await elevenLabsWs.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, cancellationToken);
        _logger.LogInformation("[Connection {ConnectionId}] Forced textOnly config override (voice mode disabled)", connectionId);

        // Start idle timeout
        idleTimeoutCts.CancelAfter(TimeSpan.FromSeconds(_settings.IdleTimeoutSeconds));

        // Start bidirectional message forwarding
        var clientToElevenLabs = ForwardMessagesAsync(
            clientWebSocket, 
            elevenLabsWs, 
            $"[Connection {connectionId}] Client->ElevenLabs",
            ProcessClientMessage,
            idleTimeoutCts,
            linkedCts.Token);

        var elevenLabsToClient = ForwardMessagesAsync(
            elevenLabsWs, 
            clientWebSocket, 
            $"[Connection {connectionId}] ElevenLabs->Client",
            ProcessElevenLabsMessage,
            idleTimeoutCts,
            linkedCts.Token);

        // Wait for either connection to close
        await Task.WhenAny(clientToElevenLabs, elevenLabsToClient);

        // Clean up
        await CloseConnectionsAsync(clientWebSocket, elevenLabsWs);
    }

    private async Task ForwardMessagesAsync(
        WebSocket source,
        WebSocket destination,
        string direction,
        Func<string, Task<string?>> messageProcessor,
        CancellationTokenSource idleTimeoutCts,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[1024 * 16];

        try
        {
            _logger.LogInformation("{Direction}: Starting message forwarding loop (source state: {SourceState})", 
                direction, source.State);
            
            while (source.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult result;
                WebSocketMessageType messageType;

                // Accumulate all fragments of the message
                do
                {
                    result = await source.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
                    ms.Write(buffer, 0, result.Count);
                    messageType = result.MessageType;
                } while (!result.EndOfMessage);

                _logger.LogInformation("{Direction}: Received message, type={MessageType}, bytes={ByteCount}", 
                    direction, messageType, ms.Length);

                if (messageType == WebSocketMessageType.Close)
                {
                    _logger.LogInformation("{Direction}: Received close message", direction);
                    break;
                }

                var messageBytes = ms.ToArray();

                if (messageType == WebSocketMessageType.Binary)
                {
                    // Block binary audio in text-only mode
                    _logger.LogDebug("{Direction}: Blocking binary audio message (text-only mode)", direction);
                    continue; // Don't forward, don't reset timeout
                }

                // Process text messages
                var message = Encoding.UTF8.GetString(messageBytes);
                _logger.LogInformation("{Direction}: {Message}", direction, message);
                
                // Only reset timeout for non-ping messages (actual user/agent activity)
                if (!message.Contains("\"type\":\"ping\"") && !message.Contains("\"type\":\"pong\""))
                {
                    idleTimeoutCts.CancelAfter(TimeSpan.FromSeconds(_settings.IdleTimeoutSeconds));
                }

                // Process the message (potentially modify it)
                var processedMessage = await messageProcessor(message);
                if (processedMessage != null)
                {
                    var bytes = Encoding.UTF8.GetBytes(processedMessage);
                    await destination.SendAsync(
                        new ArraySegment<byte>(bytes),
                        WebSocketMessageType.Text,
                        true,
                        cancellationToken);
                }
            }
        }
        catch (OperationCanceledException) when (idleTimeoutCts.IsCancellationRequested)
        {
            _logger.LogInformation("{Direction}: Connection closed due to idle timeout ({Timeout}s)", 
                direction, _settings.IdleTimeoutSeconds);
        }
        catch (WebSocketException ex)
        {
            _logger.LogWarning(ex, "{Direction}: WebSocket error", direction);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "{Direction}: Error forwarding messages", direction);
        }
    }

    private Task<string?> ProcessClientMessage(string message)
    {
        // Client messages pass through unchanged (supports both audio chunks and text messages)
        return Task.FromResult<string?>(message);
    }

    private async Task<string?> ProcessElevenLabsMessage(string message)
    {
        try
        {
            var jsonDoc = JsonDocument.Parse(message);
            var type = jsonDoc.RootElement.GetProperty("type").GetString();

            // Block audio messages entirely (we're text-only)
            if (type == "audio")
            {
                _logger.LogDebug("Blocking audio message (text-only mode)");
                return null; // Don't forward to client
            }

            // Flatten agent_response for easier frontend consumption
            if (type == "agent_response")
            {
                var agentResponse = JsonSerializer.Deserialize<AgentResponseEvent>(message);
                if (agentResponse?.Data != null)
                {
                    // Create simplified response for frontend
                    var simplifiedResponse = new
                    {
                        type = "agent_response",
                        agent_response = agentResponse.Data.AgentResponse
                    };
                    return JsonSerializer.Serialize(simplifiedResponse);
                }
            }

            // Handle ping/pong
            if (type == "ping")
            {
                var pingEvent = JsonSerializer.Deserialize<PingEvent>(message);
                if (pingEvent?.Data != null)
                {
                    // Send pong back to ElevenLabs (not to client)
                    _logger.LogDebug("Handling ping event {EventId}", pingEvent.Data.EventId);
                }
            }

            // Handle tool calls to extract HTML
            if (type == "tool_call")
            {
                var toolCall = JsonSerializer.Deserialize<ToolCallEvent>(message);
                if (toolCall?.Data?.ToolName == "add_arrow")
                {
                    _logger.LogInformation("Tool call detected: add_arrow");
                    
                    // Generate HTML for arrow (this is an example - adjust based on actual tool parameters)
                    var htmlElement = GenerateArrowHtml(toolCall.Data.Parameters);
                    _htmlElements.Add(htmlElement);
                    
                    // Send tool response back to ElevenLabs with HTML
                    var toolResponse = new ToolResponseEvent
                    {
                        Type = "tool_response",
                        ToolCallId = toolCall.Data.ToolCallId,
                        Output = htmlElement
                    };
                    
                    // Note: Tool response needs to go back to ElevenLabs, not the client
                    // This will be handled separately
                }
            }

            // Add HTML elements to agent responses for the client
            if (type == "agent_response" || type == "audio")
            {
                if (_htmlElements.Count > 0)
                {
                    var extendedResponse = new ExtendedAgentResponse
                    {
                        Type = "extended_response",
                        HtmlElements = new List<string>(_htmlElements)
                    };

                    if (type == "agent_response")
                    {
                        var agentResponse = JsonSerializer.Deserialize<AgentResponseEvent>(message);
                        extendedResponse.Text = agentResponse?.Data?.AgentResponse;
                    }
                    else if (type == "audio")
                    {
                        var audioEvent = JsonSerializer.Deserialize<AudioEvent>(message);
                        extendedResponse.AudioBase64 = audioEvent?.Data?.AudioBase64;
                        extendedResponse.EventId = audioEvent?.Data?.EventId;
                    }

                    // Send extended response to client instead of original
                    var extendedJson = JsonSerializer.Serialize(extendedResponse);
                    _htmlElements.Clear(); // Clear after sending
                    return extendedJson;
                }
            }

            // Pass through other messages unchanged
            return message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing ElevenLabs message");
            return message; // Pass through on error
        }
    }

    private string GenerateArrowHtml(Dictionary<string, object>? parameters)
    {
        // Extract direction from parameters (adjust based on actual tool schema)
        var direction = "right";
        if (parameters?.TryGetValue("direction", out var dirValue) == true)
        {
            direction = dirValue.ToString() ?? "right";
        }

        // Generate SVG arrow
        var rotation = direction.ToLowerInvariant() switch
        {
            "left" => "rotate(180)",
            "up" => "rotate(-90)",
            "down" => "rotate(90)",
            _ => "rotate(0)"
        };

        return $@"<svg width=""100"" height=""100"" viewBox=""0 0 100 100"" xmlns=""http://www.w3.org/2000/svg"">
  <g transform=""{rotation} 50 50"">
    <path d=""M20,50 L70,50 L60,40 M70,50 L60,60"" stroke=""#000"" stroke-width=""3"" fill=""none"" stroke-linecap=""round""/>
  </g>
</svg>";
    }

    private async Task CloseConnectionsAsync(WebSocket clientWs, WebSocket elevenLabsWs)
    {
        try
        {
            if (clientWs.State == WebSocketState.Open)
            {
                await clientWs.CloseAsync(
                    WebSocketCloseStatus.NormalClosure,
                    "Connection closed",
                    CancellationToken.None);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error closing client WebSocket");
        }

        try
        {
            if (elevenLabsWs.State == WebSocketState.Open)
            {
                await elevenLabsWs.CloseAsync(
                    WebSocketCloseStatus.NormalClosure,
                    "Connection closed",
                    CancellationToken.None);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error closing ElevenLabs WebSocket");
        }
    }
}
