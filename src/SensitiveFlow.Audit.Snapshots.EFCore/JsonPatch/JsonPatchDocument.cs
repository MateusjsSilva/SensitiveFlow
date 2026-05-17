namespace SensitiveFlow.Audit.Snapshots.EFCore.JsonPatch;

/// <summary>
/// Represents a JSON Patch document (RFC 6902) for describing changes between snapshots.
/// </summary>
public class JsonPatchDocument
{
    /// <summary>
    /// List of patch operations in order.
    /// </summary>
    public List<JsonPatchOperation> Operations { get; } = new();

    /// <summary>
    /// Adds an operation to the patch.
    /// </summary>
    public void AddOperation(JsonPatchOperation operation)
    {
        if (operation == null)
        {
            throw new ArgumentNullException(nameof(operation));
        }
        operation.Validate();
        Operations.Add(operation);
    }

    /// <summary>
    /// Adds a replace operation.
    /// </summary>
    public void Replace(string path, object? value)
    {
        AddOperation(JsonPatchOperation.Replace(path, value));
    }

    /// <summary>
    /// Adds an add operation.
    /// </summary>
    public void Add(string path, object? value)
    {
        AddOperation(JsonPatchOperation.Add(path, value));
    }

    /// <summary>
    /// Adds a remove operation.
    /// </summary>
    public void Remove(string path)
    {
        AddOperation(JsonPatchOperation.Remove(path));
    }

    /// <summary>
    /// Clears all operations.
    /// </summary>
    public void Clear()
    {
        Operations.Clear();
    }

    /// <summary>
    /// Gets the count of operations.
    /// </summary>
    public int OperationCount => Operations.Count;

    /// <summary>
    /// Indicates whether patch is empty.
    /// </summary>
    public bool IsEmpty => Operations.Count == 0;
}
