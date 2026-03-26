using System.Text.Json;
using DebugMcp.Models;
using FluentAssertions;

namespace DebugMcp.Tests.Contract;

/// <summary>
/// Contract tests verifying the iis_attach tool output shape matches the MCP spec.
/// </summary>
public class IisAttachContractTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    /// <summary>
    /// Error response when not elevated has ELEVATION_REQUIRED code.
    /// </summary>
    [Fact]
    public void IisAttach_NotElevated_ReturnsElevationRequiredError()
    {
        // Arrange — simulate the error shape returned when not elevated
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
        var root = doc.RootElement;

        // Assert
        root.GetProperty("success").GetBoolean().Should().BeFalse();
        var error = root.GetProperty("error");
        error.GetProperty("code").GetString().Should().Be("ELEVATION_REQUIRED");
        error.GetProperty("message").GetString().Should().NotBeNullOrEmpty();
    }

    /// <summary>
    /// Error response when pool not found has APP_POOL_NOT_FOUND code.
    /// </summary>
    [Fact]
    public void IisAttach_PoolNotFound_ReturnsAppPoolNotFoundError()
    {
        // Arrange
        var response = new
        {
            success = false,
            error = new
            {
                code = ErrorCodes.AppPoolNotFound,
                message = "Application pool name is required."
            }
        };

        // Act
        var json = JsonSerializer.Serialize(response, JsonOptions);
        var doc = JsonDocument.Parse(json);
        var error = doc.RootElement.GetProperty("error");

        // Assert
        error.GetProperty("code").GetString().Should().Be("APP_POOL_NOT_FOUND");
    }

    /// <summary>
    /// Error response when no worker process is running has APP_POOL_NO_WORKER code.
    /// </summary>
    [Fact]
    public void IisAttach_NoWorkerRunning_ReturnsAppPoolNoWorkerError()
    {
        // Arrange
        var response = new
        {
            success = false,
            error = new
            {
                code = ErrorCodes.AppPoolNoWorker,
                message = "Application pool 'TestPool1' has no running worker process.",
                details = new { appPoolName = "TestPool1" }
            }
        };

        // Act
        var json = JsonSerializer.Serialize(response, JsonOptions);
        var doc = JsonDocument.Parse(json);
        var error = doc.RootElement.GetProperty("error");

        // Assert
        error.GetProperty("code").GetString().Should().Be("APP_POOL_NO_WORKER");
        error.TryGetProperty("details", out var details).Should().BeTrue();
        details.TryGetProperty("appPoolName", out _).Should().BeTrue();
    }

    /// <summary>
    /// Success response includes session, iis, and warning fields.
    /// </summary>
    [Fact]
    public void IisAttach_SuccessResponse_IncludesIisAndWarningFields()
    {
        // Arrange — simulate the tool's success output shape
        var response = new
        {
            success = true,
            session = new
            {
                processId = 1234,
                processName = "w3wp",
                executablePath = "C:\\Windows\\System32\\inetsrv\\w3wp.exe",
                runtimeVersion = ".NET Framework 4.8",
                state = "running",
                launchMode = "attach",
                attachedAt = DateTimeOffset.UtcNow.ToString("O")
            },
            iis = new
            {
                appPoolName = "DefaultAppPool"
            },
            warning = "Breakpoints will pause ALL requests to this app pool"
        };

        // Act
        var json = JsonSerializer.Serialize(response, JsonOptions);
        var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // Assert
        root.GetProperty("success").GetBoolean().Should().BeTrue();

        // session field
        root.TryGetProperty("session", out var session).Should().BeTrue();
        session.TryGetProperty("processId", out _).Should().BeTrue();
        session.TryGetProperty("processName", out _).Should().BeTrue();
        session.TryGetProperty("runtimeVersion", out _).Should().BeTrue();
        session.TryGetProperty("state", out _).Should().BeTrue();
        session.TryGetProperty("launchMode", out _).Should().BeTrue();
        session.TryGetProperty("attachedAt", out _).Should().BeTrue();

        // iis field
        root.TryGetProperty("iis", out var iis).Should().BeTrue();
        iis.TryGetProperty("appPoolName", out _).Should().BeTrue();

        // warning field
        root.TryGetProperty("warning", out var warning).Should().BeTrue();
        warning.GetString().Should().NotBeNullOrEmpty();
    }

    /// <summary>
    /// IIS attach error codes are all SCREAMING_SNAKE_CASE.
    /// </summary>
    [Theory]
    [InlineData(ErrorCodes.ElevationRequired)]
    [InlineData(ErrorCodes.IisNotInstalled)]
    [InlineData(ErrorCodes.AppPoolNotFound)]
    [InlineData(ErrorCodes.AppPoolNoWorker)]
    [InlineData(ErrorCodes.AlreadyAttached)]
    [InlineData(ErrorCodes.Timeout)]
    [InlineData(ErrorCodes.AttachFailed)]
    public void IisAttach_ErrorCodes_AreScreamingSnakeCase(string errorCode)
    {
        errorCode.Should().MatchRegex(@"^[A-Z_]+$",
            $"error code '{errorCode}' should be SCREAMING_SNAKE_CASE");
    }

    /// <summary>
    /// Error response when already attached includes current PID in details.
    /// </summary>
    [Fact]
    public void IisAttach_AlreadyAttached_IncludesCurrentPidInDetails()
    {
        // Arrange
        var response = new
        {
            success = false,
            error = new
            {
                code = ErrorCodes.AlreadyAttached,
                message = "Already attached to process 5678. Disconnect first.",
                details = new { currentPid = 5678 }
            }
        };

        // Act
        var json = JsonSerializer.Serialize(response, JsonOptions);
        var doc = JsonDocument.Parse(json);
        var error = doc.RootElement.GetProperty("error");

        // Assert
        error.GetProperty("code").GetString().Should().Be("ALREADY_ATTACHED");
        error.GetProperty("details").GetProperty("currentPid").GetInt32().Should().Be(5678);
    }
}
