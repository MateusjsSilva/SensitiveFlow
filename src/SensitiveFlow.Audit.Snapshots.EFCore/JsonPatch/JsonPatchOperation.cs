namespace SensitiveFlow.Audit.Snapshots.EFCore.JsonPatch;

/// <summary>
/// Represents a single JSON Patch (RFC 6902) operation.
/// </summary>
public class JsonPatchOperation
{
    /// <summary>
    /// Type of operation (add, remove, replace, move, copy, test).
    /// </summary>
    public string Operation { get; set; } = null!;

    /// <summary>
    /// JSON Pointer path to the target location.
    /// </summary>
    public string Path { get; set; } = null!;

    /// <summary>
    /// JSON Pointer path for 'from' in move/copy operations.
    /// </summary>
    public string? From { get; set; }

    /// <summary>
    /// Value for add/replace/test operations.
    /// </summary>
    public object? Value { get; set; }

    /// <summary>
    /// Creates a replace operation.
    /// </summary>
    public static JsonPatchOperation Replace(string path, object? value) => new()
    {
        Operation = "replace",
        Path = path,
        Value = value
    };

    /// <summary>
    /// Creates an add operation.
    /// </summary>
    public static JsonPatchOperation Add(string path, object? value) => new()
    {
        Operation = "add",
        Path = path,
        Value = value
    };

    /// <summary>
    /// Creates a remove operation.
    /// </summary>
    public static JsonPatchOperation Remove(string path) => new()
    {
        Operation = "remove",
        Path = path
    };

    /// <summary>
    /// Creates a move operation.
    /// </summary>
    public static JsonPatchOperation Move(string from, string path) => new()
    {
        Operation = "move",
        From = from,
        Path = path
    };

    /// <summary>
    /// Creates a copy operation.
    /// </summary>
    public static JsonPatchOperation Copy(string from, string path) => new()
    {
        Operation = "copy",
        From = from,
        Path = path
    };

    /// <summary>
    /// Creates a test operation.
    /// </summary>
    public static JsonPatchOperation Test(string path, object? value) => new()
    {
        Operation = "test",
        Path = path,
        Value = value
    };

    /// <summary>
    /// Validates operation consistency.
    /// </summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Operation))
        {
            throw new InvalidOperationException("Operation cannot be null or empty.");
        }
        if (string.IsNullOrWhiteSpace(Path))
        {
            throw new InvalidOperationException("Path cannot be null or empty.");
        }

        switch (Operation.ToLowerInvariant())
        {
            case "add" or "replace" or "test":
                if (Value == null && Operation != "remove")
                {
                    // Value can be null for add/replace/test but shouldn't cause issues
                }
                break;
            case "remove":
                break;
            case "move" or "copy":
                if (string.IsNullOrWhiteSpace(From))
                {
                    throw new InvalidOperationException($"'{Operation}' operation requires 'from' path.");
                }
                break;
            default:
                throw new InvalidOperationException($"Unknown operation: {Operation}");
        }
    }
}
