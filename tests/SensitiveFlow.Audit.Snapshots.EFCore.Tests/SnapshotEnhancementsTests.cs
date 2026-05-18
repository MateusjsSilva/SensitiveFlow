using FluentAssertions;
using SensitiveFlow.Audit.Snapshots.EFCore.DeltaCompression;
using SensitiveFlow.Audit.Snapshots.EFCore.JsonPatch;
using SensitiveFlow.Audit.Snapshots.EFCore.VersionControl;
using Xunit;

namespace SensitiveFlow.Audit.Snapshots.EFCore.Tests;

public class SnapshotEnhancementsTests
{
    // Delta Compression Tests
    [Fact]
    public void DeltaCompressionOptions_DefaultValues_AreValid()
    {
        var options = new DeltaCompressionOptions();

        options.Enabled.Should().BeTrue();
        options.MinimumSizeBytes.Should().Be(256);
        options.IncludeUnchangedFieldNames.Should().BeFalse();
        options.Algorithm.Should().Be(CompressionAlgorithm.GZip);
    }

    [Fact]
    public void DeltaCompressionOptions_Validate_ThrowsOnNegativeSize()
    {
        var options = new DeltaCompressionOptions { MinimumSizeBytes = -1 };

        var act = () => options.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*MinimumSizeBytes*");
    }

    [Fact]
    public void DeltaCompressionOptions_Validate_SucceedsWithValidValues()
    {
        var options = new DeltaCompressionOptions { MinimumSizeBytes = 0 };

        var act = () => options.Validate();

        act.Should().NotThrow();
    }

    [Fact]
    public void CompressionAlgorithm_HasAllValues()
    {
        var algorithms = new[] { CompressionAlgorithm.None, CompressionAlgorithm.GZip, CompressionAlgorithm.Deflate, CompressionAlgorithm.Brotli };

        algorithms.Should().HaveCount(4);
    }

    [Fact]
    public void SnapshotDelta_StoresChangedFields()
    {
        var delta = new SnapshotDelta
        {
            BaseSnapshotId = "snap-123",
            ChangedFields = new Dictionary<string, object?> { { "Name", "John" }, { "Age", 30 } }
        };

        delta.ChangedFields.Should().HaveCount(2);
        delta.ChangedFields["Name"].Should().Be("John");
    }

    [Fact]
    public void SnapshotDelta_StoresDeletedFields()
    {
        var delta = new SnapshotDelta { DeletedFields = new HashSet<string> { "OldField1", "OldField2" } };

        delta.DeletedFields.Should().HaveCount(2);
        delta.DeletedFields.Should().Contain("OldField1");
    }

    [Fact]
    public void SnapshotDelta_CompressionRatio_CalculatesCorrectly()
    {
        var delta = new SnapshotDelta { OriginalSize = 1000, CompressedSize = 400 };

        delta.CompressionRatio.Should().Be(40m);
    }

    [Fact]
    public void SnapshotDelta_ChangeCount_IncludesChangedAndDeleted()
    {
        var delta = new SnapshotDelta
        {
            ChangedFields = new Dictionary<string, object?> { { "A", 1 }, { "B", 2 } },
            DeletedFields = new HashSet<string> { "C" }
        };

        delta.ChangeCount.Should().Be(3);
    }

    [Fact]
    public void SnapshotDelta_IsEmpty_ReturnsTrueWhenNoChanges()
    {
        var delta = new SnapshotDelta();

        delta.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void SnapshotDelta_IsEmpty_ReturnsFalseWhenChangesExist()
    {
        var delta = new SnapshotDelta { ChangedFields = new Dictionary<string, object?> { { "Field", "Value" } } };

        delta.IsEmpty.Should().BeFalse();
    }

    [Fact]
    public void SnapshotDelta_CreatedAt_IsSetOnCreation()
    {
        var before = DateTime.UtcNow;
        var delta = new SnapshotDelta();
        var after = DateTime.UtcNow;

        delta.CreatedAt.Should().BeOnOrAfter(before);
        delta.CreatedAt.Should().BeOnOrBefore(after);
    }

    // JSON Patch Tests
    [Fact]
    public void JsonPatchOperation_Replace_CreatesReplaceOp()
    {
        var op = JsonPatchOperation.Replace("/name", "John");

        op.Operation.Should().Be("replace");
        op.Path.Should().Be("/name");
        op.Value.Should().Be("John");
        op.From.Should().BeNull();
    }

    [Fact]
    public void JsonPatchOperation_Add_CreatesAddOp()
    {
        var op = JsonPatchOperation.Add("/address", new { city = "NYC" });

        op.Operation.Should().Be("add");
        op.Path.Should().Be("/address");
    }

    [Fact]
    public void JsonPatchOperation_Remove_CreatesRemoveOp()
    {
        var op = JsonPatchOperation.Remove("/obsoleteField");

        op.Operation.Should().Be("remove");
        op.Path.Should().Be("/obsoleteField");
    }

    [Fact]
    public void JsonPatchOperation_Move_CreatesMoveOp()
    {
        var op = JsonPatchOperation.Move("/oldPath", "/newPath");

        op.Operation.Should().Be("move");
        op.From.Should().Be("/oldPath");
        op.Path.Should().Be("/newPath");
    }

    [Fact]
    public void JsonPatchOperation_Copy_CreatesCopyOp()
    {
        var op = JsonPatchOperation.Copy("/source", "/destination");

        op.Operation.Should().Be("copy");
        op.From.Should().Be("/source");
        op.Path.Should().Be("/destination");
    }

    [Fact]
    public void JsonPatchOperation_Test_CreatesTestOp()
    {
        var op = JsonPatchOperation.Test("/version", 1);

        op.Operation.Should().Be("test");
        op.Path.Should().Be("/version");
        op.Value.Should().Be(1);
    }

    [Fact]
    public void JsonPatchOperation_Validate_ThrowsOnNullOperation()
    {
        var op = new JsonPatchOperation { Operation = null!, Path = "/path" };

        var act = () => op.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*Operation*");
    }

    [Fact]
    public void JsonPatchOperation_Validate_ThrowsOnNullPath()
    {
        var op = new JsonPatchOperation { Operation = "replace", Path = null! };

        var act = () => op.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*Path*");
    }

    [Fact]
    public void JsonPatchOperation_Validate_ThrowsOnMissingFromInMove()
    {
        var op = JsonPatchOperation.Move(null!, "/path");

        var act = () => op.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*from*");
    }

    [Fact]
    public void JsonPatchOperation_Validate_SucceedsForValidReplace()
    {
        var op = JsonPatchOperation.Replace("/path", "value");

        var act = () => op.Validate();

        act.Should().NotThrow();
    }

    [Fact]
    public void JsonPatchDocument_AddOperation_Adds()
    {
        var doc = new JsonPatchDocument();
        var op = JsonPatchOperation.Replace("/name", "John");

        doc.AddOperation(op);

        doc.Operations.Should().HaveCount(1);
        doc.OperationCount.Should().Be(1);
    }

    [Fact]
    public void JsonPatchDocument_Replace_AddsReplaceOperation()
    {
        var doc = new JsonPatchDocument();
        doc.Replace("/age", 30);

        doc.Operations.Should().HaveCount(1);
        doc.Operations[0].Operation.Should().Be("replace");
    }

    [Fact]
    public void JsonPatchDocument_Add_AddsAddOperation()
    {
        var doc = new JsonPatchDocument();
        doc.Add("/email", "test@example.com");

        doc.Operations.Should().HaveCount(1);
        doc.Operations[0].Operation.Should().Be("add");
    }

    [Fact]
    public void JsonPatchDocument_Remove_AddsRemoveOperation()
    {
        var doc = new JsonPatchDocument();
        doc.Remove("/tempField");

        doc.Operations.Should().HaveCount(1);
        doc.Operations[0].Operation.Should().Be("remove");
    }

    [Fact]
    public void JsonPatchDocument_Clear_RemovesAllOperations()
    {
        var doc = new JsonPatchDocument();
        doc.Replace("/a", 1);
        doc.Replace("/b", 2);

        doc.Clear();

        doc.Operations.Should().BeEmpty();
    }

    [Fact]
    public void JsonPatchDocument_IsEmpty_ReturnsTrueWhenNoOps()
    {
        var doc = new JsonPatchDocument();

        doc.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void JsonPatchDocument_IsEmpty_ReturnsFalseWhenOpsExist()
    {
        var doc = new JsonPatchDocument();
        doc.Replace("/field", "value");

        doc.IsEmpty.Should().BeFalse();
    }

    [Fact]
    public void JsonPatchDocument_ThrowsOnNullOperation()
    {
        var doc = new JsonPatchDocument();

        var act = () => doc.AddOperation(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    // Version Control Tests
    [Fact]
    public void SnapshotVersion_IsRoot_ReturnsTrueWhenNoParent()
    {
        var version = new SnapshotVersion { VersionId = "v1", ParentVersionId = null };

        version.IsRoot.Should().BeTrue();
    }

    [Fact]
    public void SnapshotVersion_IsRoot_ReturnsFalseWhenParentExists()
    {
        var version = new SnapshotVersion { VersionId = "v2", ParentVersionId = "v1" };

        version.IsRoot.Should().BeFalse();
    }

    [Fact]
    public void SnapshotVersion_IsBranchingPoint_ReturnsTrueWhenMultipleChildren()
    {
        var version = new SnapshotVersion
        {
            VersionId = "v1",
            ChildVersionIds = new List<string> { "v2", "v3", "v4" }
        };

        version.IsBranchingPoint.Should().BeTrue();
    }

    [Fact]
    public void SnapshotVersion_IsBranchingPoint_ReturnsFalseWhenOneOrNoChildren()
    {
        var version = new SnapshotVersion { VersionId = "v1", ChildVersionIds = new List<string> { "v2" } };

        version.IsBranchingPoint.Should().BeFalse();
    }

    [Fact]
    public void SnapshotVersion_StoresAttributes()
    {
        var version = new SnapshotVersion
        {
            VersionId = "v-123",
            BranchName = "feature/auth",
            SequenceNumber = 42,
            EntityId = "user-456",
            EntityType = "User",
            Author = "john@example.com",
            Message = "Updated email address"
        };

        version.VersionId.Should().Be("v-123");
        version.BranchName.Should().Be("feature/auth");
        version.SequenceNumber.Should().Be(42);
        version.EntityId.Should().Be("user-456");
        version.Author.Should().Be("john@example.com");
        version.Message.Should().Be("Updated email address");
    }

    [Fact]
    public void SnapshotVersion_IsMergeCommit_TracksMerges()
    {
        var version = new SnapshotVersion
        {
            VersionId = "merge-v1",
            IsMergeCommit = true,
            MergeParentIds = new List<string> { "v-main", "v-feature" }
        };

        version.IsMergeCommit.Should().BeTrue();
        version.MergeParentIds.Should().HaveCount(2);
    }

    [Fact]
    public void SnapshotBranch_IsMainBranch_ReturnsTrueForMainBranches()
    {
        var mainBranch = new SnapshotBranch { BranchName = "main", HeadVersionId = "v1" };
        var masterBranch = new SnapshotBranch { BranchName = "master", HeadVersionId = "v1" };
        var trunkBranch = new SnapshotBranch { BranchName = "trunk", HeadVersionId = "v1" };

        mainBranch.IsMainBranch.Should().BeTrue();
        masterBranch.IsMainBranch.Should().BeTrue();
        trunkBranch.IsMainBranch.Should().BeTrue();
    }

    [Fact]
    public void SnapshotBranch_IsMainBranch_ReturnsFalseForFeatureBranches()
    {
        var featureBranch = new SnapshotBranch { BranchName = "feature/auth", HeadVersionId = "v1" };

        featureBranch.IsMainBranch.Should().BeFalse();
    }

    [Fact]
    public void SnapshotBranch_IsMerged_ReturnsTrueWhenMergedAtSet()
    {
        var branch = new SnapshotBranch
        {
            BranchName = "feature",
            HeadVersionId = "v1",
            MergedAt = DateTime.UtcNow
        };

        branch.IsMerged.Should().BeTrue();
    }

    [Fact]
    public void SnapshotBranch_IsMerged_ReturnsFalseWhenMergedAtNull()
    {
        var branch = new SnapshotBranch { BranchName = "feature", HeadVersionId = "v1", MergedAt = null };

        branch.IsMerged.Should().BeFalse();
    }

    [Fact]
    public void SnapshotBranch_Validate_ThrowsOnNullBranchName()
    {
        var branch = new SnapshotBranch { BranchName = null!, HeadVersionId = "v1" };

        var act = () => branch.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*BranchName*");
    }

    [Fact]
    public void SnapshotBranch_Validate_ThrowsOnNullHeadVersionId()
    {
        var branch = new SnapshotBranch { BranchName = "main", HeadVersionId = null! };

        var act = () => branch.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*HeadVersionId*");
    }

    [Fact]
    public void SnapshotBranch_Validate_ThrowsOnNegativeCommitCount()
    {
        var branch = new SnapshotBranch { BranchName = "main", HeadVersionId = "v1", CommitCount = -1 };

        var act = () => branch.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*CommitCount*");
    }

    [Fact]
    public void SnapshotBranch_Validate_SucceedsWithValidValues()
    {
        var branch = new SnapshotBranch
        {
            BranchName = "feature/auth",
            HeadVersionId = "v-123",
            CommitCount = 5
        };

        var act = () => branch.Validate();

        act.Should().NotThrow();
    }
}
