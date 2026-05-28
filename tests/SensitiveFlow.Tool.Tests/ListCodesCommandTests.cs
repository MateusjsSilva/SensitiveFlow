using FluentAssertions;

namespace SensitiveFlow.Tool.Tests;

public sealed class ListCodesCommandTests
{
    [Fact]
    public void ListCodes_Prints_All_DocumentedCodes_And_Exits_Zero()
    {
        // Smoke test: `sensitiveflow list-codes` is the canonical reference for users greping
        // the output looking for a code they saw in their logs. The format and the inclusion
        // of every code family is part of the user-facing contract.
        var output = new StringWriter();
        var error = new StringWriter();

        var exitCode = SensitiveFlowToolRunner.Run(["list-codes"], output, error);

        exitCode.Should().Be(0);
        var text = output.ToString();
        text.Should().Contain("SF-CONFIG-001");
        text.Should().Contain("SF-CONFIG-FAIL");
        text.Should().Contain("SF-DI-001");
        text.Should().Contain("SF-CLI-001");
        text.Should().Contain("SF1010");
        // Headers — they organize the output by category and are also part of the contract.
        text.Should().Contain("SF-CONFIG-***");
        text.Should().Contain("SF-DI-***");
    }

    [Fact]
    public void Missing_Command_PrintsUsageWithListCodes()
    {
        // When the user invokes the tool with no/unknown args, the usage block must mention
        // every available subcommand — otherwise list-codes is invisible.
        var output = new StringWriter();
        var error = new StringWriter();

        var exitCode = SensitiveFlowToolRunner.Run([], output, error);

        exitCode.Should().Be(2);
        error.ToString().Should().Contain("list-codes");
        error.ToString().Should().Contain("scan");
    }
}
