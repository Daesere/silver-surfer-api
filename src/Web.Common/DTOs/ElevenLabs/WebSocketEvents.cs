using System.Text.Json.Serialization;

namespace Web.Common.DTOs.ElevenLabs;

/// <summary>
/// Base event type for all WebSocket messages
/// </summary>
public class BaseEvent
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;
}

/// <summary>
/// User transcript event from ElevenLabs
/// </summary>
public class UserTranscriptEvent : BaseEvent
{
    [JsonPropertyName("user_transcription_event")]
    public UserTranscriptionEventData Data { get; set; } = new();
}

public class UserTranscriptionEventData
{
    [JsonPropertyName("user_transcript")]
    public string UserTranscript { get; set; } = string.Empty;
}

/// <summary>
/// Agent response event from ElevenLabs
/// </summary>
public class AgentResponseEvent : BaseEvent
{
    [JsonPropertyName("agent_response_event")]
    public AgentResponseEventData Data { get; set; } = new();
}

public class AgentResponseEventData
{
    [JsonPropertyName("agent_response")]
    public string AgentResponse { get; set; } = string.Empty;
}

/// <summary>
/// Audio event from ElevenLabs
/// </summary>
public class AudioEvent : BaseEvent
{
    [JsonPropertyName("audio_event")]
    public AudioEventData Data { get; set; } = new();
}

public class AudioEventData
{
    [JsonPropertyName("audio_base_64")]
    public string AudioBase64 { get; set; } = string.Empty;
    
    [JsonPropertyName("event_id")]
    public int EventId { get; set; }
}

/// <summary>
/// Ping event from ElevenLabs
/// </summary>
public class PingEvent : BaseEvent
{
    [JsonPropertyName("ping_event")]
    public PingEventData Data { get; set; } = new();
}

public class PingEventData
{
    [JsonPropertyName("event_id")]
    public int EventId { get; set; }
    
    [JsonPropertyName("ping_ms")]
    public int? PingMs { get; set; }
}

/// <summary>
/// Pong response to send back
/// </summary>
public class PongEvent : BaseEvent
{
    [JsonPropertyName("event_id")]
    public int EventId { get; set; }
}

/// <summary>
/// Interruption event from ElevenLabs
/// </summary>
public class InterruptionEvent : BaseEvent
{
    [JsonPropertyName("interruption_event")]
    public InterruptionEventData Data { get; set; } = new();
}

public class InterruptionEventData
{
    [JsonPropertyName("reason")]
    public string Reason { get; set; } = string.Empty;
}

/// <summary>
/// Client-to-server: Initiate conversation
/// </summary>
public class ConversationInitiationEvent : BaseEvent
{
    [JsonPropertyName("conversation_config_override")]
    public ConversationConfig? ConversationConfigOverride { get; set; }
}

public class ConversationConfig
{
    [JsonPropertyName("agent")]
    public AgentConfig? Agent { get; set; }
}

public class AgentConfig
{
    [JsonPropertyName("prompt")]
    public PromptConfig? Prompt { get; set; }
}

public class PromptConfig
{
    [JsonPropertyName("prompt")]
    public string? Prompt { get; set; }
}

/// <summary>
/// Client-to-server: Audio chunk from user
/// </summary>
public class UserAudioChunkEvent
{
    [JsonPropertyName("user_audio_chunk")]
    public string UserAudioChunk { get; set; } = string.Empty;
}

/// <summary>
/// Tool call event from ElevenLabs
/// </summary>
public class ToolCallEvent : BaseEvent
{
    [JsonPropertyName("tool_call_event")]
    public ToolCallEventData Data { get; set; } = new();
}

public class ToolCallEventData
{
    [JsonPropertyName("tool_name")]
    public string ToolName { get; set; } = string.Empty;
    
    [JsonPropertyName("tool_call_id")]
    public string ToolCallId { get; set; } = string.Empty;
    
    [JsonPropertyName("parameters")]
    public Dictionary<string, object>? Parameters { get; set; }
}

/// <summary>
/// Tool response to send back to ElevenLabs
/// </summary>
public class ToolResponseEvent : BaseEvent
{
    [JsonPropertyName("tool_call_id")]
    public string ToolCallId { get; set; } = string.Empty;
    
    [JsonPropertyName("output")]
    public string Output { get; set; } = string.Empty;
}

/// <summary>
/// Extended response to frontend with HTML elements
/// </summary>
public class ExtendedAgentResponse
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "extended_response";
    
    [JsonPropertyName("text")]
    public string? Text { get; set; }
    
    [JsonPropertyName("audio_base_64")]
    public string? AudioBase64 { get; set; }
    
    [JsonPropertyName("html_elements")]
    public List<string> HtmlElements { get; set; } = new();
    
    [JsonPropertyName("event_id")]
    public int? EventId { get; set; }
}
