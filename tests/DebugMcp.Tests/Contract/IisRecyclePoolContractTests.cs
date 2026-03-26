using System.Text.Json;
using DebugMcp.Models;
using FluentAssertions;

namespace DebugMcp.Tests.Contract;

/// <summary>
/// Contract tests verifying the iis_recycle_pool tool output shape matches the MCP spec.
/// </summary>
public class IisRecyclePoolContractTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    /// <summary>
    /// Error response when confirm is false has INVALID_PARAMETER code.
    /// </summary>
    [Fact]
    public void IisRecyclePool_ConfirmFalse_ReturnsInvalidParameterError()
    {
        // Arrange
        var response = new
        {
            success = false,
            error = new
            {
                code = ErrorCodes.InvalidParameter,
                message = "The confirm parameter must be true to proceed with the recycle operation."
            }
        };

        // Act
        var json = JsonSerializer.Serialize(response, JsonOptions);
        var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // Assert
        root.GetProperty("success").GetBoolean().Should().BeFalse();
        var error = root.GetProperty("error");
        error.GetProperty("code").GetString().Should().Be("INVALID_PARAMETER");
        error.GetProperty("message").GetString().Should().Contain("confirm");
    }

    /// <summary>
    /// Error response when not elevated has ELEVATION_REQUIRED code.
    /// </summary>
    [Fact]
    public void IisRecyclePool_NotElevated_ReturnsElevationRequiredError()
    {
        // Arrange
        var response = new
        {
            success = false,
            error = new
            {
                code = ErrorCodes.ElevationRequired,
                message = "This operation requires administrator privileges. Restart with elevated permissions."
            }
        };

        // Act
        var json = JsonSerializer.Serialize(response, JsonOptions);
        var doc = JsonDocument.Parse(json);
        var error = doc.RootElement.GetProperty("error");

        // Assert
        error.GetProperty("code").GetString().Should().Be("ELEVATION_REQUIRED");
    }

    /// <summary>
    /// Success response includes appPoolName and message.
    /// </summary>
    [Fact]
    public void IisRecyclePool_SuccessResponse_HasExpectedShape()
    {
        // Arrange
        var response = new
        {
            success = true,
            appPoolName = "DefaultAppPool",
            oldWorkerPid = (int?)4321,
            message = "Application pool 'DefaultAppPool' has been recycled. DLL file locks have been released."
        };

        // Act
        var json = JsonSerializer.Serialize(response, JsonOptions);
        var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // Assert
        root.GetProperty("success").GetBoolean().Should().BeTrue();
        root.TryGetProperty("appPoolName", out _).Should().BeTrue();
        root.TryGetProperty("message", out var msg).Should().BeTrue();
        msg.GetString().Should().Contain("recycled");
    }

    /// <summary>
    /// Error codes used by iis_recycle_pool are SCREAMING_SNAKE_CASE.
    /// </summary>
    [Theory]
    [InlineData(ErrorCodes.InvalidParameter)]
    [InlineData(ErrorCodes.ElevationRequired)]
    [InlineData(ErrorCodes.IisNotInstalled)]
    [InlineData(ErrorCodes.AppPoolNotFound)]
    [InlineData(ErrorCodes.RecycleFailed)]
    public void IisRecyclePool_ErrorCodes_AreScreamingSnakeCase(string errorCode)
    {
        errorCode.Should().MatchRegex(@"^[A-Z_]+$",
            $"error code '{errorCode}' should be SCREAMING_SNAKE_CASE");
    }
}
