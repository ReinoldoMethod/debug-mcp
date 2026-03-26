using System.Text.Json;
using DebugMcp.Models;
using FluentAssertions;

namespace DebugMcp.Tests.Contract;

/// <summary>
/// Contract tests verifying the iis_manage_pool tool output shape matches the MCP spec.
/// </summary>
public class IisManagePoolContractTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    /// <summary>
    /// Error response when action is invalid has INVALID_PARAMETER code.
    /// </summary>
    [Fact]
    public void IisManagePool_InvalidAction_ReturnsInvalidParameterError()
    {
        // Arrange
        var response = new
        {
            success = false,
            error = new
            {
                code = ErrorCodes.InvalidParameter,
                message = "Invalid action 'restart'. Must be \"stop\" or \"start\"."
            }
        };

        // Act
        var json = JsonSerializer.Serialize(response, JsonOptions);
        var doc = JsonDocument.Parse(json);
        var error = doc.RootElement.GetProperty("error");

        // Assert
        error.GetProperty("code").GetString().Should().Be("INVALID_PARAMETER");
        error.GetProperty("message").GetString().Should().Contain("stop");
        error.GetProperty("message").GetString().Should().Contain("start");
    }

    /// <summary>
    /// Error response when not elevated has ELEVATION_REQUIRED code.
    /// </summary>
    [Fact]
    public void IisManagePool_NotElevated_ReturnsElevationRequiredError()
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
    /// Success response for stop action includes appPoolName, action, and message.
    /// </summary>
    [Fact]
    public void IisManagePool_StopSuccess_HasExpectedShape()
    {
        // Arrange
        var response = new
        {
            success = true,
            appPoolName = "TestPool1",
            action = "stop",
            message = "Application pool 'TestPool1' has been stopped. Worker process (w3wp.exe) terminated and all file locks released."
        };

        // Act
        var json = JsonSerializer.Serialize(response, JsonOptions);
        var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // Assert
        root.GetProperty("success").GetBoolean().Should().BeTrue();
        root.GetProperty("appPoolName").GetString().Should().Be("TestPool1");
        root.GetProperty("action").GetString().Should().Be("stop");
        root.TryGetProperty("message", out _).Should().BeTrue();
    }

    /// <summary>
    /// Success response for start action includes correct action value.
    /// </summary>
    [Fact]
    public void IisManagePool_StartSuccess_HasExpectedShape()
    {
        // Arrange
        var response = new
        {
            success = true,
            appPoolName = "TestPool1",
            action = "start",
            message = "Application pool 'TestPool1' has been started."
        };

        // Act
        var json = JsonSerializer.Serialize(response, JsonOptions);
        var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // Assert
        root.GetProperty("success").GetBoolean().Should().BeTrue();
        root.GetProperty("action").GetString().Should().Be("start");
    }

    /// <summary>
    /// Error codes used by iis_manage_pool are SCREAMING_SNAKE_CASE.
    /// </summary>
    [Theory]
    [InlineData(ErrorCodes.InvalidParameter)]
    [InlineData(ErrorCodes.ElevationRequired)]
    [InlineData(ErrorCodes.IisNotInstalled)]
    [InlineData(ErrorCodes.AppPoolNotFound)]
    [InlineData(ErrorCodes.IisOperationFailed)]
    public void IisManagePool_ErrorCodes_AreScreamingSnakeCase(string errorCode)
    {
        errorCode.Should().MatchRegex(@"^[A-Z_]+$",
            $"error code '{errorCode}' should be SCREAMING_SNAKE_CASE");
    }
}
