namespace Web.Common.DTOs.ElevenLabs;

/// <summary>
/// Request for text-based conversation with ElevenLabs agent
/// </summary>
public class ElevenLabsTextRequest
{
    /// <summary>
    /// The text message to send to the agent
    /// </summary>
    public string Text { get; set; } = string.Empty;
    
    /// <summary>
    /// Optional conversation ID to continue an existing conversation
    /// </summary>
    public string? ConversationId { get; set; }
}

/// <summary>
/// Request for audio-based conversation with ElevenLabs agent
/// </summary>
public class ElevenLabsAudioRequest
{
    /// <summary>
    /// Base64 encoded audio data
    /// </summary>
    public string AudioData { get; set; } = string.Empty;
    
    /// <summary>
    /// Optional conversation ID to continue an existing conversation
    /// </summary>
    public string? ConversationId { get; set; }
    
    /// <summary>
    /// Audio format (e.g., "mp3", "wav", "webm")
    /// </summary>
    public string Format { get; set; } = "webm";
}

/// <summary>
/// Response from ElevenLabs agent
/// </summary>
public class ElevenLabsResponse
{
    /// <summary>
    /// The conversation ID
    /// </summary>
    public string ConversationId { get; set; } = string.Empty;
    
    /// <summary>
    /// Text response from the agent
    /// </summary>
    public string? Text { get; set; }
    
    /// <summary>
    /// Base64 encoded audio response (if audio was requested)
    /// </summary>
    public string? AudioData { get; set; }
    
    /// <summary>
    /// HTML elements from tool executions (e.g., arrow tool)
    /// </summary>
    public List<string> HtmlElements { get; set; } = new();
    
    /// <summary>
    /// Indicates if the conversation has ended
    /// </summary>
    public bool IsConversationEnd { get; set; }
}

/// <summary>
/// Tool result from ElevenLabs agent
/// </summary>
public class ElevenLabsToolResult
{
    /// <summary>
    /// Name of the tool that was executed
    /// </summary>
    public string ToolName { get; set; } = string.Empty;
    
    /// <summary>
    /// Result from the tool execution
    /// </summary>
    public string Result { get; set; } = string.Empty;
}
