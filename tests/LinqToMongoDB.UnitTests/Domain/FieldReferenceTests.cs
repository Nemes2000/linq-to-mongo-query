using FluentAssertions;
using LinqToMongoDB.Domain.ValueObjects;
using Xunit;

namespace LinqToMongoDB.UnitTests.Domain;

public sealed class FieldReferenceTests
{
    [Fact]
    public void Constructor_SimpleField_SetsPathAndDepthOne()
    {
        var fieldRef = new FieldReference("name");
        fieldRef.Path.Should().Be("name");
        fieldRef.Depth.Should().Be(1);
    }

    [Fact]
    public void Constructor_NestedField_SetsCorrectDepth()
    {
        var fieldRef = new FieldReference("address.city");
        fieldRef.Depth.Should().Be(2);
    }

    [Fact]
    public void Constructor_EmptyPath_ThrowsArgumentException()
    {
        var act = () => new FieldReference(string.Empty);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ToString_Returnspath()
    {
        var fieldRef = new FieldReference("user.profile.age");
        fieldRef.ToString().Should().Be("user.profile.age");
    }

    [Fact]
    public void Equality_SamePath_AreEqual()
    {
        var a = new FieldReference("name");
        var b = new FieldReference("name");
        a.Should().Be(b);
    }
}
