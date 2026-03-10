using FluentAssertions;
using LinqToMongoDB.Domain.ValueObjects;
using Xunit;

namespace LinqToMongoDB.UnitTests.Domain;

public sealed class ConstantValueTests
{
    [Fact]
    public void ToString_Default_ReturnsRedacted()
    {
        var value = new ConstantValue("user@example.com", typeof(string));
        value.ToString().Should().Be("<redacted>");
    }

    [Fact]
    public void ToString_WithDiagnosticsEnabled_ReturnsRawValue()
    {
        var value = new ConstantValue("user@example.com", typeof(string), includeValuesInDiagnostics: true);
        value.ToString().Should().Be("user@example.com");
    }

    [Fact]
    public void ToString_NullValue_WithDiagnosticsEnabled_ReturnsNull()
    {
        var value = new ConstantValue(null, typeof(string), includeValuesInDiagnostics: true);
        value.ToString().Should().Be("null");
    }

    [Fact]
    public void RawValue_IsRetained()
    {
        var value = new ConstantValue(42, typeof(int));
        value.RawValue.Should().Be(42);
        value.ValueType.Should().Be(typeof(int));
    }
}
