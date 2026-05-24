using FluentAssertions;
using NSubstitute;
using SensitiveFlow.Core.Attributes;
using SensitiveFlow.Core.Correlation;
using SensitiveFlow.Core.Discovery;
using SensitiveFlow.Core.Enums;
using SensitiveFlow.Core.Exceptions;
using SensitiveFlow.Core.Export;
using SensitiveFlow.Core.Interfaces;
using SensitiveFlow.Core.Models;
using SensitiveFlow.Core.Policies;
using SensitiveFlow.Core.Profiles;
using Xunit;

namespace SensitiveFlow.Core.Tests;

public sealed class CoreContractTests
{
    [Fact]
    public void PersonalDataAttribute_DefaultsToOtherCategory()
    {
        var attribute = new PersonalDataAttribute();
        attribute.Category.Should().Be(DataCategory.Other);
    }

    [Fact]
    public void SensitiveDataAttribute_DefaultsToOtherCategory()
    {
        var attribute = new SensitiveDataAttribute();
        attribute.Category.Should().Be(SensitiveDataCategory.Other);
        attribute.Sensitivity.Should().Be(DataSensitivity.High);
    }

    [Fact]
    public void SensitiveDataAttribute_AcceptsProperSensitiveCategory()
    {
        var attribute = new SensitiveDataAttribute { Category = SensitiveDataCategory.Health };
        attribute.Category.Should().Be(SensitiveDataCategory.Health);
    }

    [Fact]
    public void DataCategory_DoesNotContainSensitiveCategories()
    {
        var names = Enum.GetNames<DataCategory>();
        names.Should().NotContain(["Health", "Biometric", "Genetic", "Ethnicity",
            "PoliticalOpinion", "ReligiousBelief", "SexualOrientation"]);
    }

    [Fact]
    public void SensitiveDataCategory_ContainsAllExpectedCategories()
    {
        var names = Enum.GetNames<SensitiveDataCategory>();
        names.Should().Contain([
            nameof(SensitiveDataCategory.Health),
            nameof(SensitiveDataCategory.Biometric),
            nameof(SensitiveDataCategory.Genetic),
            nameof(SensitiveDataCategory.Ethnicity),
            nameof(SensitiveDataCategory.PoliticalOpinion),
            nameof(SensitiveDataCategory.ReligiousBelief),
            nameof(SensitiveDataCategory.SexualOrientation),
            nameof(SensitiveDataCategory.Network),
        ]);
    }

    [Fact]
    public void DataCategory_ContainsTechnicalCategory()
    {
        var names = Enum.GetNames<DataCategory>();
        names.Should().Contain(nameof(DataCategory.Technical));
    }

    [Fact]
    public void RetentionDataAttribute_GetExpirationDate_UsesCalendarAccurateArithmetic()
    {
        var attribute = new RetentionDataAttribute { Years = 1, Months = 2 };
        var from = new DateTimeOffset(2024, 1, 31, 0, 0, 0, TimeSpan.Zero);

        var expiration = attribute.GetExpirationDate(from);

        expiration.Should().Be(new DateTimeOffset(2025, 3, 31, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void RetentionDataAttribute_GetExpirationDate_HandlesLeapYear()
    {
        var attribute = new RetentionDataAttribute { Years = 1 };
        var from = new DateTimeOffset(2024, 2, 29, 0, 0, 0, TimeSpan.Zero);

        var expiration = attribute.GetExpirationDate(from);

        expiration.Should().Be(new DateTimeOffset(2025, 2, 28, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void RetentionDataAttribute_NegativeYears_Throws()
    {
        // §4.1.5: a negative retention silently produced an expiration in the past,
        // making the evaluator believe every annotated field was already expired.
        var act = () => new RetentionDataAttribute { Years = -1 };
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void RetentionDataAttribute_NegativeMonths_Throws()
    {
        var act = () => new RetentionDataAttribute { Months = -3 };
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void RetentionPolicy_UsesExpirationNaming()
    {
        Enum.GetNames<RetentionPolicy>().Should().Contain(
            nameof(RetentionPolicy.AnonymizeOnExpiration),
            nameof(RetentionPolicy.DeleteOnExpiration),
            nameof(RetentionPolicy.BlockOnExpiration));
    }

    [Fact]
    public void AuditRecord_HasUniqueIdByDefault()
    {
        var r1 = new AuditRecord { DataSubjectId = "u1", Entity = "E", Field = "F" };
        var r2 = new AuditRecord { DataSubjectId = "u2", Entity = "E", Field = "F" };

        r1.Id.Should().NotBeEmpty();
        r2.Id.Should().NotBeEmpty();
        r1.Id.Should().NotBe(r2.Id);
    }

    [Fact]
    public void AuditRecord_CapturesTypedAuditOperationAndContext()
    {
        var timestamp = DateTimeOffset.UtcNow;
        var record = new AuditRecord
        {
            DataSubjectId  = "user-123",
            Entity         = "Customer",
            Field          = "Email",
            Operation      = AuditOperation.Export,
            Timestamp      = timestamp,
            ActorId        = "operator-1",
            IpAddressToken = "pseudonymized-token",
            Details        = "Export requested by data subject.",
        };

        record.DataSubjectId.Should().Be("user-123");
        record.Operation.Should().Be(AuditOperation.Export);
        record.ActorId.Should().Be("operator-1");
        record.IpAddressToken.Should().Be("pseudonymized-token");
        record.Details.Should().Be("Export requested by data subject.");
    }

    [Fact]
    public void AuditOperation_ContainsAllExpectedValues()
    {
        Enum.GetNames<AuditOperation>().Should().Contain([
            nameof(AuditOperation.Access),
            nameof(AuditOperation.Create),
            nameof(AuditOperation.Update),
            nameof(AuditOperation.Delete),
            nameof(AuditOperation.Export),
            nameof(AuditOperation.Anonymize),
            nameof(AuditOperation.Pseudonymize),
        ]);
    }

    [Fact]
    public void PseudonymizerContract_ExposesReverseMethod()
    {
        var pseudonymizer = Substitute.For<IPseudonymizer>();
        pseudonymizer.Pseudonymize("123.456.789-09").Returns("token-1");
        pseudonymizer.Reverse("token-1").Returns("123.456.789-09");

        var token    = pseudonymizer.Pseudonymize("123.456.789-09");
        var original = pseudonymizer.Reverse(token);

        original.Should().Be("123.456.789-09");
    }

    [Fact]
    public void DataNotFoundException_ExposesEntityAndId()
    {
        var ex = new DataNotFoundException("Customer", "customer-123");

        ex.Entity.Should().Be("Customer");
        ex.Id.Should().Be("customer-123");
        ex.Message.Should().Contain("Customer").And.Contain("customer-123");
    }

    [Fact]
    public void RetentionExpiredException_ExposesFields()
    {
        var expiredAt = DateTimeOffset.UtcNow;
        var ex = new RetentionExpiredException("Order", "CardData", expiredAt);

        ex.Entity.Should().Be("Order");
        ex.Field.Should().Be("CardData");
        ex.ExpiredAt.Should().Be(expiredAt);
    }

    [Fact]
    public async Task AuditStore_Contract_AppendAndQuery()
    {
        var store = Substitute.For<IAuditStore>();
        var record = new AuditRecord { DataSubjectId = "u1", Entity = "E", Field = "F" };

        await store.AppendAsync(record);
        await store.QueryAsync(cancellationToken: default);
        await store.QueryByDataSubjectAsync("u1", cancellationToken: default);

        await store.Received(1).AppendAsync(record);
        await store.Received(1).QueryAsync(cancellationToken: default);
        await store.Received(1).QueryByDataSubjectAsync("u1", cancellationToken: default);
    }

    [Fact]
    public void IAuditContext_Contract_ExposesActorAndIpToken()
    {
        var ctx = Substitute.For<IAuditContext>();
        ctx.ActorId.Returns("actor-1");
        ctx.IpAddressToken.Returns("token-x");

        ctx.ActorId.Should().Be("actor-1");
        ctx.IpAddressToken.Should().Be("token-x");
    }

    [Fact]
    public void SensitiveFlowOptions_StrictProfile_RequiresAuditForSensitiveCategories()
    {
        var options = new SensitiveFlowOptions().UseProfile(SensitiveFlowProfile.Strict);

        var rule = options.Policies.Find(SensitiveDataCategory.Health);

        rule.Should().NotBeNull();
        (rule!.Actions & SensitiveFlowPolicyAction.OmitInJson).Should().Be(SensitiveFlowPolicyAction.OmitInJson);
        (rule.Actions & SensitiveFlowPolicyAction.RequireAudit).Should().Be(SensitiveFlowPolicyAction.RequireAudit);
    }

    [Fact]
    public void SensitiveFlowDefaults_AreDocumented()
    {
        SensitiveFlowDefaults.Profile.Should().Be(SensitiveFlowProfile.Balanced);
        SensitiveFlowDefaults.RedactedPlaceholder.Should().Be("[REDACTED]");
        SensitiveFlowDefaults.AnonymousValue.Should().Be("[ANONYMIZED]");
        SensitiveFlowDefaults.AuditStoreHealthCheckName.Should().Be("sensitiveflow-audit-store");
        SensitiveFlowDefaults.TokenStoreHealthCheckName.Should().Be("sensitiveflow-token-store");
        SensitiveFlowDefaults.AuditOutboxHealthCheckName.Should().Be("sensitiveflow-audit-outbox");
    }

    [Theory]
    [InlineData(SensitiveFlowProfile.Development)]
    [InlineData(SensitiveFlowProfile.Balanced)]
    [InlineData(SensitiveFlowProfile.Strict)]
    [InlineData(SensitiveFlowProfile.AuditOnly)]
    public void SensitiveFlowOptions_AllBuiltInProfiles_AddRules(SensitiveFlowProfile profile)
    {
        var options = new SensitiveFlowOptions().UseProfile(profile);

        options.Profile.Should().Be(profile);
        options.Policies.Rules.Should().NotBeEmpty();
    }

    [Fact]
    public void SensitiveFlowOptions_UnknownProfile_Throws()
    {
        var act = () => new SensitiveFlowOptions().UseProfile((SensitiveFlowProfile)999);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("profile");
    }

    [Fact]
    public void SensitiveFlowPolicyConfiguration_Create_AppliesCallback()
    {
        var options = SensitiveFlowPolicyConfiguration.Create(o =>
            o.Policies.ForCategory(DataCategory.Contact).RedactInJson());

        options.Policies.Find(DataCategory.Contact)!.Actions
            .Should().Be(SensitiveFlowPolicyAction.RedactInJson);
    }

    [Fact]
    public void JsonDataExportFormatter_FormatsRows()
    {
        var formatter = new JsonDataExportFormatter();

        var json = formatter.Format([
            new Dictionary<string, object?> { ["Email"] = "alice@example.com" },
        ]);

        json.Should().Contain("alice@example.com");
    }

    [Fact]
    public void SensitiveFlowCorrelation_StoresAsyncLocalSnapshot()
    {
        var snapshot = new AuditCorrelationSnapshot
        {
            CorrelationId = "corr-1",
            RequestId = "req-1",
            TraceId = "trace-1",
        };

        SensitiveFlowCorrelation.Current = snapshot;

        SensitiveFlowCorrelation.Current.Should().Be(snapshot);
        SensitiveFlowCorrelation.Current = null;
    }

    [Fact]
    public void SensitiveDataDiscovery_Scan_ReturnsAnnotatedMembers()
    {
        var report = SensitiveDataDiscovery.Scan(typeof(CoreContractTests).Assembly);

        report.Entries.Should().Contain(e => e.TypeName == nameof(DiscoveryCustomer)
            && e.MemberName == nameof(DiscoveryCustomer.Email)
            && e.Category == DataCategory.Contact);
        report.ToMarkdown().Should().Contain("DiscoveryCustomer.Email");
        report.ToJson().Should().Contain("DiscoveryCustomer");
    }

    [Fact]
    public void SensitiveDataDiscovery_ScanMany_ReturnsAnnotatedMembers()
    {
        var report = SensitiveDataDiscovery.Scan([typeof(CoreContractTests).Assembly]);

        report.Entries.Should().Contain(e => e.TypeName == nameof(DiscoveryCustomer));
    }

    [Fact]
    public void SensitiveFlowExceptionSanitizer_RemovesCommonRawValues()
    {
        var exception = new SensitiveFlowConfigurationException(
            "Failed for alice@example.com and 123.456.789-09.",
            "SF_CONFIG_001");

        var sanitized = SensitiveFlowExceptionSanitizer.Sanitize(exception);

        sanitized.Code.Should().Be("SF_CONFIG_001");
        sanitized.Message.Should().NotContain("alice@example.com");
        sanitized.Message.Should().NotContain("123.456.789-09");
    }

    [Fact]
    public void CsvDataExportFormatter_PrefixesFormulaValues()
    {
        var formatter = new CsvDataExportFormatter();

        var csv = formatter.Format([
            new Dictionary<string, object?> { ["Name"] = "=cmd" },
        ]);

        csv.Should().Contain("\"'=cmd\"");
    }

    [Fact]
    public void CsvDataExportFormatter_HandlesEmptyNullAndQuotedValues()
    {
        var formatter = new CsvDataExportFormatter();

        formatter.Format([]).Should().BeEmpty();
        var csv = formatter.Format([
            new Dictionary<string, object?>
            {
                ["Name"] = "Maria \"M\"",
                ["Phone"] = null,
            },
            new Dictionary<string, object?>
            {
                ["Extra"] = "+formula",
            },
        ]);

        csv.Should().Contain("\"Maria \"\"M\"\"\"");
        csv.Should().Contain("\"Phone\"");
        csv.Should().Contain("\"'+formula\"");
    }

    [Fact]
    public void CsvDataExportFormatter_NullRows_Throws()
    {
        var formatter = new CsvDataExportFormatter();

        var act = () => formatter.Format(null!);

        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("rows");
    }

    [Fact]
    public void AuditOutboxEntry_DefaultsAreStable()
    {
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);
        var record = new AuditRecord
        {
            DataSubjectId = "subject-1",
            Entity = "Customer",
            Field = "Email",
        };

        var entry = new AuditOutboxEntry { Record = record };

        entry.Id.Should().NotBeEmpty();
        entry.Record.Should().Be(record);
        entry.Attempts.Should().Be(0);
        entry.EnqueuedAt.Should().BeOnOrAfter(before);
        entry.LastAttemptAt.Should().BeNull();
        entry.LastError.Should().BeNull();
    }

    private sealed class DiscoveryCustomer
    {
        [PersonalData(Category = DataCategory.Contact)]
        [RetentionData(Years = 5, Policy = RetentionPolicy.AnonymizeOnExpiration)]
        public string Email { get; set; } = string.Empty;
    }
}
