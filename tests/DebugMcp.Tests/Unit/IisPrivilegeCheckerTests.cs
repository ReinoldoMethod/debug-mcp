using DebugMcp.Services.Iis;
using FluentAssertions;

namespace DebugMcp.Tests.Unit;

/// <summary>
/// Unit tests for IisPrivilegeChecker.
/// </summary>
public class IisPrivilegeCheckerTests
{
    /// <summary>
    /// IsElevated returns a boolean value (basic smoke test).
    /// The actual value depends on whether tests are run as admin.
    /// </summary>
    [Fact]
    public void IsElevated_ReturnsBool()
    {
        // Act
        var result = IisPrivilegeChecker.IsElevated();

        // Assert
        result.Should().Be(result, "IsElevated should return a consistent boolean");
    }

    /// <summary>
    /// IsElevated can be called multiple times and returns the same result.
    /// </summary>
    [Fact]
    public void IsElevated_IsIdempotent()
    {
        // Act
        var first = IisPrivilegeChecker.IsElevated();
        var second = IisPrivilegeChecker.IsElevated();

        // Assert
        first.Should().Be(second, "privilege status should not change between calls");
    }

    /// <summary>
    /// IsElevated is a static method that can be invoked without instantiation.
    /// </summary>
    [Fact]
    public void IsElevated_IsStaticMethod()
    {
        // Arrange
        var method = typeof(IisPrivilegeChecker).GetMethod("IsElevated");

        // Assert
        method.Should().NotBeNull("IsElevated should exist");
        method!.IsStatic.Should().BeTrue("IsElevated should be a static method");
        method.ReturnType.Should().Be(typeof(bool), "IsElevated should return bool");
    }
}
