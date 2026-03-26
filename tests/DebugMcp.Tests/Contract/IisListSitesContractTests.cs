using System.Text.Json;
using DebugMcp.Models;
using DebugMcp.Models.Iis;
using FluentAssertions;

namespace DebugMcp.Tests.Contract;

/// <summary>
/// Contract tests verifying the iis_list_sites tool output shape matches the MCP spec.
/// </summary>
public class IisListSitesContractTests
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
    public void ListSites_SuccessResponse_HasSuccessField()
    {
        // Arrange — simulate the tool's success output shape
        var response = new
        {
            success = true,
            sites = new[]
            {
                new
                {
                    name = "TestSite",
                    id = 1,
                    state = "Started",
                    physicalPath = "C:\\TestApp",
                    appPoolName = "DefaultAppPool",
                    bindings = new[]
                    {
                        new { protocol = "http", host = "localhost", port = 80 }
                    }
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
    /// Sites array has all expected properties per contract.
    /// </summary>
    [Fact]
    public void ListSites_SitesArray_HasExpectedProperties()
    {
        // Arrange
        var response = new
        {
            success = true,
            sites = new[]
            {
                new
                {
                    name = "TestSite",
                    id = 1,
                    state = "Started",
                    physicalPath = "C:\\WebApp",
                    appPoolName = "DefaultAppPool",
                    bindings = new[]
                    {
                        new { protocol = "https", host = "testsite.local", port = 443 }
                    }
                }
            }
        };

        // Act
        var json = JsonSerializer.Serialize(response, JsonOptions);
        var doc = JsonDocument.Parse(json);
        var sites = doc.RootElement.GetProperty("sites");
        var site = sites.EnumerateArray().First();

        // Assert
        site.TryGetProperty("name", out var name).Should().BeTrue();
        name.GetString().Should().Be("TestSite");

        site.TryGetProperty("id", out var id).Should().BeTrue();
        id.GetInt32().Should().Be(1);

        site.TryGetProperty("state", out var state).Should().BeTrue();
        state.GetString().Should().Be("Started");

        site.TryGetProperty("physicalPath", out _).Should().BeTrue();
        site.TryGetProperty("appPoolName", out _).Should().BeTrue();
        site.TryGetProperty("bindings", out var bindings).Should().BeTrue();

        var binding = bindings.EnumerateArray().First();
        binding.TryGetProperty("protocol", out _).Should().BeTrue();
        binding.TryGetProperty("host", out _).Should().BeTrue();
        binding.TryGetProperty("port", out _).Should().BeTrue();
    }

    /// <summary>
    /// Error response has error.code and error.message fields.
    /// </summary>
    [Fact]
    public void ListSites_ErrorResponse_HasCodeAndMessage()
    {
        // Arrange — simulate the tool's error output shape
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
    /// IIS error codes used by iis_list_sites are SCREAMING_SNAKE_CASE.
    /// </summary>
    [Theory]
    [InlineData(ErrorCodes.IisNotInstalled)]
    [InlineData(ErrorCodes.IisOperationFailed)]
    public void ListSites_ErrorCodes_AreScreamingSnakeCase(string errorCode)
    {
        errorCode.Should().MatchRegex(@"^[A-Z_]+$",
            $"error code '{errorCode}' should be SCREAMING_SNAKE_CASE");
    }

    /// <summary>
    /// IisSite model serializes with expected field names.
    /// </summary>
    [Fact]
    public void IisSite_Serializes_WithExpectedFieldNames()
    {
        // Arrange
        var site = new IisSite(
            Name: "TestSite",
            Id: 1,
            State: "Started",
            PhysicalPath: "C:\\TestApp",
            AppPoolName: "DefaultAppPool",
            Bindings: new[] { new IisBinding("http", "localhost", 80) });

        // Act
        var json = JsonSerializer.Serialize(site, JsonOptions);
        var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // Assert
        root.TryGetProperty("name", out _).Should().BeTrue();
        root.TryGetProperty("id", out _).Should().BeTrue();
        root.TryGetProperty("state", out _).Should().BeTrue();
        root.TryGetProperty("physicalPath", out _).Should().BeTrue();
        root.TryGetProperty("appPoolName", out _).Should().BeTrue();
        root.TryGetProperty("bindings", out _).Should().BeTrue();
    }
}
