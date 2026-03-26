using System.Text.Json;
using DebugMcp.Models;
using DebugMcp.Models.Iis;
using FluentAssertions;

namespace DebugMcp.Tests.Contract;

/// <summary>
/// Contract tests verifying the iis_list_pools tool output shape matches the MCP spec.
/// </summary>
public class IisListPoolsContractTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    /// <summary>
    /// Successful response contains a success field set to true.
    /// </summary>
    [Fact]
    public void ListPools_SuccessResponse_HasSuccessField()
    {
        // Arrange — simulate the tool's success output shape
        var response = new
        {
            success = true,
            pools = new[]
            {
                new
                {
                    name = "DefaultAppPool",
                    state = "Started",
                    managedRuntimeVersion = "v4.0",
                    pipelineMode = "Integrated",
                    clrType = "FrameworkV4",
                    workerPid = (int?)1234
                }
            }
        };

        // Act
        var json = JsonSerializer.Serialize(response, JsonOptions);
        var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // Assert
        root.TryGetProperty("success", out var success).Should().BeTrue();
        success.GetBoolean().Should().BeTrue();
    }

    /// <summary>
    /// Pools array has all expected properties per contract.
    /// </summary>
    [Fact]
    public void ListPools_PoolsArray_HasExpectedProperties()
    {
        // Arrange
        var response = new
        {
            success = true,
            pools = new[]
            {
                new
                {
                    name = "TestPool1",
                    state = "Started",
                    managedRuntimeVersion = "v4.0",
                    pipelineMode = "Integrated",
                    clrType = "FrameworkV4",
                    workerPid = (int?)5678
                }
            }
        };

        // Act
        var json = JsonSerializer.Serialize(response, JsonOptions);
        var doc = JsonDocument.Parse(json);
        var pools = doc.RootElement.GetProperty("pools");
        var pool = pools.EnumerateArray().First();

        // Assert
        pool.TryGetProperty("name", out var name).Should().BeTrue();
        name.GetString().Should().Be("TestPool1");

        pool.TryGetProperty("state", out _).Should().BeTrue();
        pool.TryGetProperty("managedRuntimeVersion", out _).Should().BeTrue();
        pool.TryGetProperty("pipelineMode", out _).Should().BeTrue();
        pool.TryGetProperty("clrType", out _).Should().BeTrue();
        pool.TryGetProperty("workerPid", out _).Should().BeTrue();
    }

    /// <summary>
    /// Pool with no worker process has null workerPid.
    /// </summary>
    [Fact]
    public void ListPools_PoolWithNoWorker_HasNullWorkerPid()
    {
        // Arrange
        var response = new
        {
            success = true,
            pools = new[]
            {
                new
                {
                    name = "TestPool2",
                    state = "Stopped",
                    managedRuntimeVersion = "",
                    pipelineMode = "Integrated",
                    clrType = "CoreClr",
                    workerPid = (int?)null
                }
            }
        };

        // Act
        var json = JsonSerializer.Serialize(response, JsonOptions);
        var doc = JsonDocument.Parse(json);
        var pool = doc.RootElement.GetProperty("pools").EnumerateArray().First();

        // Assert
        pool.TryGetProperty("workerPid", out var pid).Should().BeTrue();
        pid.ValueKind.Should().Be(JsonValueKind.Null);
    }

    /// <summary>
    /// Error response has error.code and error.message fields.
    /// </summary>
    [Fact]
    public void ListPools_ErrorResponse_HasCodeAndMessage()
    {
        // Arrange
        var response = new
        {
            success = false,
            error = new
            {
                code = ErrorCodes.IisNotInstalled,
                message = "IIS is not installed or appcmd.exe was not found on this machine."
            }
        };

        // Act
        var json = JsonSerializer.Serialize(response, JsonOptions);
        var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // Assert
        root.TryGetProperty("success", out var success).Should().BeTrue();
        success.GetBoolean().Should().BeFalse();

        root.TryGetProperty("error", out var error).Should().BeTrue();
        error.TryGetProperty("code", out var code).Should().BeTrue();
        code.GetString().Should().Be(ErrorCodes.IisNotInstalled);

        error.TryGetProperty("message", out var message).Should().BeTrue();
        message.GetString().Should().NotBeNullOrEmpty();
    }

    /// <summary>
    /// IisAppPool model serializes with expected field names.
    /// </summary>
    [Fact]
    public void IisAppPool_Serializes_WithExpectedFieldNames()
    {
        // Arrange
        var pool = new IisAppPool(
            Name: "DefaultAppPool",
            State: "Started",
            ManagedRuntimeVersion: "v4.0",
            PipelineMode: "Integrated",
            ClrType: "FrameworkV4",
            WorkerPid: 9876);

        // Act
        var json = JsonSerializer.Serialize(pool, JsonOptions);
        var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // Assert
        root.TryGetProperty("name", out _).Should().BeTrue();
        root.TryGetProperty("state", out _).Should().BeTrue();
        root.TryGetProperty("managedRuntimeVersion", out _).Should().BeTrue();
        root.TryGetProperty("pipelineMode", out _).Should().BeTrue();
        root.TryGetProperty("clrType", out _).Should().BeTrue();
        root.TryGetProperty("workerPid", out _).Should().BeTrue();
    }

    /// <summary>
    /// IIS error codes used by iis_list_pools are SCREAMING_SNAKE_CASE.
    /// </summary>
    [Theory]
    [InlineData(ErrorCodes.IisNotInstalled)]
    [InlineData(ErrorCodes.IisOperationFailed)]
    public void ListPools_ErrorCodes_AreScreamingSnakeCase(string errorCode)
    {
        errorCode.Should().MatchRegex(@"^[A-Z_]+$",
            $"error code '{errorCode}' should be SCREAMING_SNAKE_CASE");
    }
}
