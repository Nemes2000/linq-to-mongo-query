using FluentAssertions;
using LinqToMongoDB.Domain.ValueObjects;
using Xunit;

namespace LinqToMongoDB.UnitTests.Domain;

public sealed class LinqToMongoDbOptionsTests
{
    [Fact]
    public void Default_HasExpectedDefaults()
    {
        var opts = LinqToMongoDbOptions.Default;
        opts.TranslationTimeoutMs.Should().Be(500);
        opts.MaxExpressionDepth.Should().Be(64);
        opts.IncludeValuesInDiagnostics.Should().BeFalse();
        opts.DiagnosticsSink.Should().BeNull();
    }

    [Fact]
    public void Options_WithInitOverride_SetsValues()
    {
        var opts = new LinqToMongoDbOptions
        {
            TranslationTimeoutMs = 1000,
            MaxExpressionDepth = 32,
            IncludeValuesInDiagnostics = true
        };
        opts.TranslationTimeoutMs.Should().Be(1000);
        opts.MaxExpressionDepth.Should().Be(32);
        opts.IncludeValuesInDiagnostics.Should().BeTrue();
    }
}
