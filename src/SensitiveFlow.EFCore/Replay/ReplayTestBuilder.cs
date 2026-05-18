namespace SensitiveFlow.EFCore.Replay;

/// <summary>
/// Fluent builder for creating audit replay test scenarios.
/// </summary>
public class ReplayTestBuilder
{
    private readonly AuditReplayFixture _fixture;

    /// <summary>
    /// Creates a new replay test builder.
    /// </summary>
    public ReplayTestBuilder(string scenarioName)
    {
        _fixture = new AuditReplayFixture { ScenarioName = scenarioName };
    }

    /// <summary>
    /// Adds an audit snapshot to the fixture.
    /// </summary>
    public ReplayTestBuilder WithAuditSnapshot(
        string dataSubjectId,
        string entityType,
        string operation,
        string fieldName,
        string recordJson,
        string? actorId = null)
    {
        var snapshot = new AuditSnapshot
        {
            DataSubjectId = dataSubjectId,
            EntityType = entityType,
            Operation = operation,
            FieldName = fieldName,
            RecordJson = recordJson,
            ActorId = actorId
        };

        _fixture.AuditSnapshots.Add(snapshot);
        return this;
    }

    /// <summary>
    /// Adds an entity state snapshot to the fixture.
    /// </summary>
    public ReplayTestBuilder WithEntitySnapshot(
        string entityType,
        string entityId,
        string state,
        string currentValuesJson,
        string? originalValuesJson = null)
    {
        var snapshot = new EntitySnapshot
        {
            EntityType = entityType,
            EntityId = entityId,
            State = state,
            CurrentValuesJson = currentValuesJson,
            OriginalValuesJson = originalValuesJson
        };

        _fixture.EntitySnapshots.Add(snapshot);
        return this;
    }

    /// <summary>
    /// Sets the SensitiveFlow version used when capturing.
    /// </summary>
    public ReplayTestBuilder WithSensitiveFlowVersion(string version)
    {
        _fixture.SensitiveFlowVersion = version;
        return this;
    }

    /// <summary>
    /// Sets the database system.
    /// </summary>
    public ReplayTestBuilder WithDatabaseSystem(string databaseSystem)
    {
        _fixture.DatabaseSystem = databaseSystem;
        return this;
    }

    /// <summary>
    /// Adds custom metadata.
    /// </summary>
    public ReplayTestBuilder WithMetadata(string key, object? value)
    {
        _fixture.Metadata[key] = value;
        return this;
    }

    /// <summary>
    /// Sets the scenario description.
    /// </summary>
    public ReplayTestBuilder WithDescription(string description)
    {
        return WithMetadata("Description", description);
    }

    /// <summary>
    /// Builds and returns the fixture.
    /// </summary>
    public AuditReplayFixture Build()
    {
        if (string.IsNullOrWhiteSpace(_fixture.ScenarioName))
        {
            throw new InvalidOperationException("ScenarioName is required.");
        }
        if (_fixture.AuditSnapshots.Count == 0)
        {
            throw new InvalidOperationException("At least one audit snapshot is required.");
        }

        return _fixture;
    }

    /// <summary>
    /// Validates the fixture for consistency.
    /// </summary>
    public bool IsValid(out string? errorMessage)
    {
        if (string.IsNullOrWhiteSpace(_fixture.ScenarioName))
        {
            errorMessage = "ScenarioName is required.";
            return false;
        }

        if (_fixture.AuditSnapshots.Count == 0)
        {
            errorMessage = "At least one audit snapshot is required.";
            return false;
        }

        foreach (var snapshot in _fixture.AuditSnapshots)
        {
            if (string.IsNullOrWhiteSpace(snapshot.DataSubjectId))
            {
                errorMessage = "DataSubjectId cannot be empty.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(snapshot.EntityType))
            {
                errorMessage = "EntityType cannot be empty.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(snapshot.Operation))
            {
                errorMessage = "Operation cannot be empty.";
                return false;
            }
        }

        errorMessage = null;
        return true;
    }
}
