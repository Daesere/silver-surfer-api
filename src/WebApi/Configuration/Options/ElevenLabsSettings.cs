using System.Diagnostics.CodeAnalysis;

namespace WebApi.Configuration.Options;

/// <summary>
/// ElevenLabs API settings
/// </summary>
[SuppressMessage("ReSharper", "PropertyCanBeMadeInitOnly.Global")]
[SuppressMessage("ReSharper", "AutoPropertyCanBeMadeGetOnly.Global")]
public class ElevenLabsSettings
{
    public const string SectionName = "ElevenLabs";
    
    public string ApiKey { get; set; } = string.Empty;
    public string AgentId { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://api.elevenlabs.io/v1";
    
    /// <summary>
    /// Idle timeout in seconds. Connection closes after this period of inactivity. Default: 60 seconds.
    /// </summary>
    public int IdleTimeoutSeconds { get; set; } = 60;
}
