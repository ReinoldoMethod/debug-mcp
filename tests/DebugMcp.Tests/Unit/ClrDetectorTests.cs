using Microsoft.Extensions.Logging.Abstractions;
using System.Diagnostics;
using DebugMcp.Models;
using DebugMcp.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;

namespace DebugMcp.Tests.Unit;

/// <summary>
/// Unit tests for the ClrDetector service.
/// </summary>
public class ClrDetectorTests
{
    private readonly ClrDetector _detector;

    public ClrDetectorTests()
    {
        var logger = new Mock<ILogger<ClrDetector>>();
        _detector = new ClrDetector(logger.Object);
    }

    /// <summary>
    /// Detect returns a valid ClrType when given the current process PID.
    /// The current test process runs on CoreCLR so we expect CoreClr.
    /// </summary>
    [Fact]
    public void Detect_WithCurrentProcessPid_ReturnsCoreClr()
    {
        // Arrange
        var pid = Environment.ProcessId;

        // Act
        var result = _detector.Detect(pid);

        // Assert
        result.Should().Be(ClrType.CoreClr, "the test host runs on .NET (CoreCLR)");
    }

    /// <summary>
    /// Detect returns ClrType.None when the PID does not correspond to any running process.
    /// </summary>
    [Fact]
    public void Detect_WithInvalidPid_ReturnsNone()
    {
        // Arrange — use a PID that almost certainly does not exist
        var invalidPid = 999999;

        // Act
        var result = _detector.Detect(invalidPid);

        // Assert
        result.Should().Be(ClrType.None, "a non-existent PID should yield None");
    }

    /// <summary>
    /// Detect returns ClrType.None when given a negative PID.
    /// </summary>
    [Fact]
    public void Detect_WithNegativePid_ReturnsNone()
    {
        // Arrange
        var negativePid = -1;

        // Act
        var result = _detector.Detect(negativePid);

        // Assert
        result.Should().Be(ClrType.None, "negative PIDs are invalid and should yield None");
    }

    /// <summary>
    /// Detect returns ClrType.None when given PID zero.
    /// </summary>
    [Fact]
    public void Detect_WithZeroPid_ReturnsNone()
    {
        // Arrange
        var zeroPid = 0;

        // Act
        var result = _detector.Detect(zeroPid);

        // Assert
        result.Should().Be(ClrType.None, "PID 0 (Idle) should yield None");
    }

    /// <summary>
    /// ClrType enum defines all expected values.
    /// </summary>
    [Theory]
    [InlineData(ClrType.None)]
    [InlineData(ClrType.FrameworkV2)]
    [InlineData(ClrType.FrameworkV4)]
    [InlineData(ClrType.CoreClr)]
    public void ClrType_HasExpectedValues(ClrType clrType)
    {
        clrType.Should().BeDefined("all expected ClrType values must be defined in the enum");
    }
}
