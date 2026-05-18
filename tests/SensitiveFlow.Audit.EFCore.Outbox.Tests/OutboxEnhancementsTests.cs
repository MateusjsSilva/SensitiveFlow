using FluentAssertions;
using SensitiveFlow.Audit.EFCore.Outbox.Backpressure;
using SensitiveFlow.Audit.EFCore.Outbox.DeadLetterQueue;
using SensitiveFlow.Audit.EFCore.Outbox.EventFiltering;
using Xunit;

namespace SensitiveFlow.Audit.EFCore.Outbox.Tests;

public class OutboxEnhancementsTests
{
    // Event Routing Tests
    [Fact]
    public void EventRoutingOptions_MapTypeToTopic_RegistersMapping()
    {
        var options = new EventRoutingOptions();
        options.MapTypeToTopic("UserCreated", "user-events");

        options.TypeToTopicMappings.Should().ContainKey("UserCreated");
        options.TypeToTopicMappings["UserCreated"].Should().Be("user-events");
    }

    [Fact]
    public void EventRoutingOptions_MapTypeToTopic_IsCaseInsensitive()
    {
        var options = new EventRoutingOptions();
        options.MapTypeToTopic("UserCreated", "user-events");

        options.GetTopicForType("usercreated").Should().Be("user-events");
        options.GetTopicForType("USERCREATED").Should().Be("user-events");
    }

    [Fact]
    public void EventRoutingOptions_MapTypeToTopic_ThrowsOnNullRecordType()
    {
        var options = new EventRoutingOptions();

        var act = () => options.MapTypeToTopic(null!, "topic");

        act.Should().Throw<ArgumentException>().WithParameterName("recordType");
    }

    [Fact]
    public void EventRoutingOptions_MapTypeToTopic_ThrowsOnNullTopic()
    {
        var options = new EventRoutingOptions();

        var act = () => options.MapTypeToTopic("Event", null!);

        act.Should().Throw<ArgumentException>().WithParameterName("topic");
    }

    [Fact]
    public void EventRoutingOptions_GetTopicForType_ReturnsDefaultForUnmappedType()
    {
        var options = new EventRoutingOptions();

        var topic = options.GetTopicForType("UnmappedEvent");

        topic.Should().Be("audit-events");
    }

    [Fact]
    public void EventRoutingOptions_GetTopicForType_ReturnsDefaultForNullType()
    {
        var options = new EventRoutingOptions();

        var topic = options.GetTopicForType(null!);

        topic.Should().Be("audit-events");
    }

    [Fact]
    public void EventRoutingOptions_GetTopicForType_ReturnsCustomDefault()
    {
        var options = new EventRoutingOptions { DefaultTopic = "custom-default" };

        var topic = options.GetTopicForType("Unknown");

        topic.Should().Be("custom-default");
    }

    [Fact]
    public void EventRoutingOptions_MultipleTypeMappings_RoutesDifferently()
    {
        var options = new EventRoutingOptions();
        options.MapTypeToTopic("UserCreated", "user-events");
        options.MapTypeToTopic("OrderCreated", "order-events");
        options.MapTypeToTopic("PaymentProcessed", "payment-events");

        options.GetTopicForType("UserCreated").Should().Be("user-events");
        options.GetTopicForType("OrderCreated").Should().Be("order-events");
        options.GetTopicForType("PaymentProcessed").Should().Be("payment-events");
        options.GetTopicForType("Unknown").Should().Be("audit-events");
    }

    // Dead Letter Queue Tests
    [Fact]
    public void DeadLetterQueueOptions_DefaultValues_AreValid()
    {
        var options = new DeadLetterQueueOptions();

        options.MaxRetries.Should().Be(3);
        options.DeadLetterTopic.Should().Be("audit-events-dlq");
        options.IncludeExceptionDetails.Should().BeTrue();
        options.RetryDelayMultiplier.Should().Be(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void DeadLetterQueueOptions_Validate_ThrowsWhenMaxRetriesInvalid()
    {
        var options = new DeadLetterQueueOptions { MaxRetries = 0 };

        var act = () => options.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*MaxRetries*");
    }

    [Fact]
    public void DeadLetterQueueOptions_Validate_ThrowsWhenDeadLetterTopicNull()
    {
        var options = new DeadLetterQueueOptions { DeadLetterTopic = null! };

        var act = () => options.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*DeadLetterTopic*");
    }

    [Fact]
    public void DeadLetterQueueOptions_Validate_ThrowsWhenRetryDelayNegative()
    {
        var options = new DeadLetterQueueOptions { RetryDelayMultiplier = TimeSpan.FromSeconds(-1) };

        var act = () => options.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*RetryDelayMultiplier*");
    }

    [Fact]
    public void DeadLetterQueueOptions_Validate_SucceedsWithValidConfig()
    {
        var options = new DeadLetterQueueOptions
        {
            MaxRetries = 5,
            DeadLetterTopic = "custom-dlq",
            RetryDelayMultiplier = TimeSpan.FromSeconds(10)
        };

        var act = () => options.Validate();

        act.Should().NotThrow();
    }

    [Fact]
    public void DeadLetterQueueEntry_StoresAllProperties()
    {
        var entry = new DeadLetterQueueEntry
        {
            OriginalOutboxId = "outbox-123",
            AttemptCount = 3,
            LastErrorMessage = "Connection timeout",
            LastErrorStackTrace = "at PublishAsync()",
            RecordContent = "{\"data\":\"value\"}",
            IsProcessed = false
        };

        entry.OriginalOutboxId.Should().Be("outbox-123");
        entry.AttemptCount.Should().Be(3);
        entry.LastErrorMessage.Should().Be("Connection timeout");
        entry.LastErrorStackTrace.Should().Be("at PublishAsync()");
        entry.RecordContent.Should().Be("{\"data\":\"value\"}");
        entry.IsProcessed.Should().BeFalse();
    }

    [Fact]
    public void DeadLetterQueueEntry_MovedToDlqAt_IsSetOnCreation()
    {
        var before = DateTime.UtcNow;
        var entry = new DeadLetterQueueEntry();
        var after = DateTime.UtcNow;

        entry.MovedToDlqAt.Should().BeOnOrAfter(before);
        entry.MovedToDlqAt.Should().BeOnOrBefore(after);
    }

    [Fact]
    public void DeadLetterQueueEntry_WithExceptionDetails()
    {
        var entry = new DeadLetterQueueEntry
        {
            LastErrorMessage = "HTTP 429 - Too Many Requests",
            LastErrorStackTrace = "Stack...",
            LastAttemptAt = DateTime.UtcNow
        };

        entry.LastErrorMessage.Should().NotBeNullOrEmpty();
        entry.LastErrorStackTrace.Should().NotBeNullOrEmpty();
        entry.LastAttemptAt.Should().NotBeNull();
    }

    // Backpressure Tests
    [Fact]
    public void BackpressurePolicy_DefaultValues_AreValid()
    {
        var policy = new BackpressurePolicy();

        policy.MaxBatchSize.Should().Be(100);
        policy.DelayBetweenBatches.Should().Be(TimeSpan.FromSeconds(1));
        policy.MaxConcurrency.Should().Be(5);
        policy.BackoffDelay.Should().Be(TimeSpan.FromSeconds(5));
        policy.EnableAdaptiveBackpressure.Should().BeTrue();
        policy.HighWaterMark.Should().Be(1000);
        policy.LowWaterMark.Should().Be(500);
    }

    [Fact]
    public void BackpressurePolicy_Validate_ThrowsWhenMaxBatchSizeInvalid()
    {
        var policy = new BackpressurePolicy { MaxBatchSize = 0 };

        var act = () => policy.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*MaxBatchSize*");
    }

    [Fact]
    public void BackpressurePolicy_Validate_ThrowsWhenMaxConcurrencyInvalid()
    {
        var policy = new BackpressurePolicy { MaxConcurrency = 0 };

        var act = () => policy.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*MaxConcurrency*");
    }

    [Fact]
    public void BackpressurePolicy_Validate_ThrowsWhenWaterMarksInvalid()
    {
        var policy = new BackpressurePolicy { HighWaterMark = 500, LowWaterMark = 500 };

        var act = () => policy.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*HighWaterMark*LowWaterMark*");
    }

    [Fact]
    public void BackpressurePolicy_Validate_SucceedsWithValidConfig()
    {
        var policy = new BackpressurePolicy
        {
            MaxBatchSize = 50,
            MaxConcurrency = 3,
            HighWaterMark = 800,
            LowWaterMark = 300
        };

        var act = () => policy.Validate();

        act.Should().NotThrow();
    }

    [Fact]
    public void BackpressureManager_InitializesPausedAsFalse()
    {
        var policy = new BackpressurePolicy();
        var manager = new BackpressureManager(policy);

        manager.IsPaused.Should().BeFalse();
    }

    [Fact]
    public void BackpressureManager_UpdateQueueSize_PausesAtHighWaterMark()
    {
        var policy = new BackpressurePolicy { HighWaterMark = 100, LowWaterMark = 50 };
        var manager = new BackpressureManager(policy);

        manager.UpdateQueueSize(99);
        manager.IsPaused.Should().BeFalse();

        manager.UpdateQueueSize(100);
        manager.IsPaused.Should().BeTrue();
    }

    [Fact]
    public void BackpressureManager_UpdateQueueSize_ResumesAtLowWaterMark()
    {
        var policy = new BackpressurePolicy { HighWaterMark = 100, LowWaterMark = 50 };
        var manager = new BackpressureManager(policy);
        manager.UpdateQueueSize(100);
        manager.IsPaused.Should().BeTrue();

        manager.UpdateQueueSize(50);
        manager.IsPaused.Should().BeFalse();
    }

    [Fact]
    public void BackpressureManager_GetNextDelay_ReturnsBackoffWhenPaused()
    {
        var policy = new BackpressurePolicy
        {
            BackoffDelay = TimeSpan.FromSeconds(10),
            DelayBetweenBatches = TimeSpan.FromSeconds(1),
            HighWaterMark = 100,
            LowWaterMark = 50
        };
        var manager = new BackpressureManager(policy);
        manager.UpdateQueueSize(100);

        var delay = manager.GetNextDelay();

        delay.Should().Be(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void BackpressureManager_GetNextDelay_ReturnsNormalDelayWhenNotPaused()
    {
        var policy = new BackpressurePolicy { DelayBetweenBatches = TimeSpan.FromSeconds(1) };
        var manager = new BackpressureManager(policy);

        var delay = manager.GetNextDelay();

        delay.Should().Be(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void BackpressureManager_GetMaxBatchSize_AccountsForConcurrency()
    {
        var policy = new BackpressurePolicy { MaxBatchSize = 100, MaxConcurrency = 5 };
        var manager = new BackpressureManager(policy);

        var batchSize = manager.GetMaxBatchSize();

        batchSize.Should().Be(20); // 100 / 5
    }

    [Fact]
    public void BackpressureManager_CurrentQueueSize_IsTracked()
    {
        var policy = new BackpressurePolicy();
        var manager = new BackpressureManager(policy);

        manager.UpdateQueueSize(42);

        manager.CurrentQueueSize.Should().Be(42);
    }

    [Fact]
    public void BackpressureManager_Reset_ClearsState()
    {
        var policy = new BackpressurePolicy { HighWaterMark = 100, LowWaterMark = 50 };
        var manager = new BackpressureManager(policy);
        manager.UpdateQueueSize(100);
        manager.IsPaused.Should().BeTrue();

        manager.Reset();

        manager.IsPaused.Should().BeFalse();
        manager.CurrentQueueSize.Should().Be(0);
    }

    [Fact]
    public void BackpressureManager_DisabledAdaptiveBackpressure_DoesNotPause()
    {
        var policy = new BackpressurePolicy
        {
            EnableAdaptiveBackpressure = false,
            HighWaterMark = 100,
            LowWaterMark = 50
        };
        var manager = new BackpressureManager(policy);

        manager.UpdateQueueSize(1000);

        manager.IsPaused.Should().BeFalse();
    }

    [Fact]
    public void BackpressureManager_ThrowsOnNullPolicy()
    {
        var act = () => new BackpressureManager(null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("policy");
    }

    [Fact]
    public void BackpressureManager_ThrowsWhenPolicyInvalid()
    {
        var policy = new BackpressurePolicy { MaxBatchSize = -1 };

        var act = () => new BackpressureManager(policy);

        act.Should().Throw<InvalidOperationException>();
    }
}
