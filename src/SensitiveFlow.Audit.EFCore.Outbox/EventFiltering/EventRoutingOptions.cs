namespace SensitiveFlow.Audit.EFCore.Outbox.EventFiltering;

/// <summary>
/// Configures routing rules for audit events to different topics/queues.
/// </summary>
public class EventRoutingOptions
{
    /// <summary>
    /// Default topic for events without specific routing rules.
    /// </summary>
    public string DefaultTopic { get; set; } = "audit-events";

    /// <summary>
    /// Mapping of record type names to target topics.
    /// </summary>
    public Dictionary<string, string> TypeToTopicMappings { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Maps a record type to a specific topic.
    /// </summary>
    public void MapTypeToTopic(string recordType, string topic)
    {
        if (string.IsNullOrWhiteSpace(recordType))
        {
            throw new ArgumentException("Record type cannot be null or empty.", nameof(recordType));
        }
        if (string.IsNullOrWhiteSpace(topic))
        {
            throw new ArgumentException("Topic cannot be null or empty.", nameof(topic));
        }

        TypeToTopicMappings[recordType] = topic;
    }

    /// <summary>
    /// Gets the target topic for a record type.
    /// </summary>
    public string GetTopicForType(string recordType)
    {
        if (string.IsNullOrWhiteSpace(recordType))
        {
            return DefaultTopic;
        }

        return TypeToTopicMappings.TryGetValue(recordType, out var topic) ? topic : DefaultTopic;
    }
}
