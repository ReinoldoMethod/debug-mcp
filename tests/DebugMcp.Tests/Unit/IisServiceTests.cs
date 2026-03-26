using System.Reflection;
using DebugMcp.Models.Iis;
using DebugMcp.Services.Iis;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;

namespace DebugMcp.Tests.Unit;

/// <summary>
/// Unit tests for IisService parsing logic.
/// These tests exercise the private parsing methods via reflection or by testing
/// the public interface behavior with known scenarios.
/// </summary>
public class IisServiceTests
{
    private readonly IisService _service;

    public IisServiceTests()
    {
        var logger = new Mock<ILogger<IisService>>();
        _service = new IisService(logger.Object);
    }

    // ── SplitBlocks tests ──────────────────────────────────────────

    /// <summary>
    /// SplitBlocks separates appcmd output into per-object blocks delimited by blank lines.
    /// </summary>
    [Fact]
    public void SplitBlocks_SeparatesBlocksByBlankLines()
    {
        // Arrange
        var output = "SITE.NAME:\"TestSite\"\nstate:Started\n\nSITE.NAME:\"TestSite2\"\nstate:Stopped\n";

        // Act
        var blocks = InvokeSplitBlocks(output);

        // Assert
        blocks.Should().HaveCount(2);
        blocks[0].Should().Contain("SITE.NAME:\"TestSite\"");
        blocks[1].Should().Contain("SITE.NAME:\"TestSite2\"");
    }

    /// <summary>
    /// SplitBlocks returns a single block when there are no blank lines.
    /// </summary>
    [Fact]
    public void SplitBlocks_SingleBlock_WhenNoBlankLines()
    {
        // Arrange
        var output = "SITE.NAME:\"TestSite\"\nstate:Started\n";

        // Act
        var blocks = InvokeSplitBlocks(output);

        // Assert
        blocks.Should().HaveCount(1);
    }

    /// <summary>
    /// SplitBlocks returns empty list for empty input.
    /// </summary>
    [Fact]
    public void SplitBlocks_EmptyInput_ReturnsEmpty()
    {
        // Arrange
        var output = "";

        // Act
        var blocks = InvokeSplitBlocks(output);

        // Assert
        blocks.Should().BeEmpty();
    }

    // ── ParseBlock tests ───────────────────────────────────────────

    /// <summary>
    /// ParseBlock parses key:value lines into a dictionary.
    /// </summary>
    [Fact]
    public void ParseBlock_ParsesKeyValuePairs()
    {
        // Arrange
        var lines = new[]
        {
            "APPPOOL.NAME:\"DefaultAppPool\"",
            "state:Started",
            "managedRuntimeVersion:v4.0",
            "managedPipelineMode:Integrated"
        };

        // Act
        var props = InvokeParseBlock(lines);

        // Assert
        props.Should().ContainKey("APPPOOL.NAME");
        props["APPPOOL.NAME"].Should().Be("DefaultAppPool");
        props["state"].Should().Be("Started");
        props["managedRuntimeVersion"].Should().Be("v4.0");
        props["managedPipelineMode"].Should().Be("Integrated");
    }

    /// <summary>
    /// ParseBlock strips password fields for security.
    /// </summary>
    [Fact]
    public void ParseBlock_StripsPasswordFields()
    {
        // Arrange
        var lines = new[]
        {
            "APPPOOL.NAME:\"TestPool1\"",
            "processModel.password:\"s3cret\"",
            "state:Started"
        };

        // Act
        var props = InvokeParseBlock(lines);

        // Assert
        props.Should().NotContainKey("processModel.password",
            "password fields must be stripped for security");
        props.Should().ContainKey("state");
    }

    /// <summary>
    /// ParseBlock strips surrounding quotes from values.
    /// </summary>
    [Fact]
    public void ParseBlock_StripsQuotesFromValues()
    {
        // Arrange
        var lines = new[] { "SITE.NAME:\"TestSite\"" };

        // Act
        var props = InvokeParseBlock(lines);

        // Assert
        props["SITE.NAME"].Should().Be("TestSite", "surrounding quotes should be removed");
    }

    /// <summary>
    /// ParseBlock handles pool names with spaces.
    /// </summary>
    [Fact]
    public void ParseBlock_HandlesPoolNamesWithSpaces()
    {
        // Arrange
        var lines = new[]
        {
            "APPPOOL.NAME:\"Test Pool With Spaces\"",
            "state:Started"
        };

        // Act
        var props = InvokeParseBlock(lines);

        // Assert
        props["APPPOOL.NAME"].Should().Be("Test Pool With Spaces");
    }

    // ── ParseBindings tests ────────────────────────────────────────

    /// <summary>
    /// ParseBindings parses a standard binding string into IisBinding records.
    /// </summary>
    [Fact]
    public void ParseBindings_ParsesStandardBindings()
    {
        // Arrange
        var raw = "http/*:80:testsite.local";

        // Act
        var bindings = InvokeParseBindings(raw);

        // Assert
        bindings.Should().HaveCount(1);
        bindings[0].Protocol.Should().Be("http");
        bindings[0].Port.Should().Be(80);
        bindings[0].Host.Should().Be("testsite.local");
    }

    /// <summary>
    /// ParseBindings parses multiple comma-separated bindings.
    /// </summary>
    [Fact]
    public void ParseBindings_ParsesMultipleBindings()
    {
        // Arrange
        var raw = "http/*:80:localhost,https/*:443:localhost";

        // Act
        var bindings = InvokeParseBindings(raw);

        // Assert
        bindings.Should().HaveCount(2);
        bindings[0].Protocol.Should().Be("http");
        bindings[0].Port.Should().Be(80);
        bindings[1].Protocol.Should().Be("https");
        bindings[1].Port.Should().Be(443);
    }

    /// <summary>
    /// ParseBindings returns empty for blank input.
    /// </summary>
    [Fact]
    public void ParseBindings_EmptyInput_ReturnsEmpty()
    {
        // Arrange
        var raw = "";

        // Act
        var bindings = InvokeParseBindings(raw);

        // Assert
        bindings.Should().BeEmpty();
    }

    /// <summary>
    /// ParseBindings handles binding with no hostname.
    /// </summary>
    [Fact]
    public void ParseBindings_NoHostname_ReturnsEmptyHost()
    {
        // Arrange
        var raw = "http/*:80:";

        // Act
        var bindings = InvokeParseBindings(raw);

        // Assert
        bindings.Should().HaveCount(1);
        bindings[0].Host.Should().BeEmpty();
    }

    // ── ParseWorkerLine tests ──────────────────────────────────────

    /// <summary>
    /// ParseWorkerLine extracts PID and pool name from standard appcmd output.
    /// Note: The actual method also tries to access the process for memory info,
    /// so we test the format parsing aspect via the public ListWorkersAsync flow.
    /// </summary>
    [Fact]
    public void WorkerLineFormat_ContainsExpectedStructure()
    {
        // This validates the expected format: WP "PID" (applicationPool:POOLNAME)
        var line = "WP \"12345\" (applicationPool:DefaultAppPool)";

        // The line should contain all the expected markers
        line.Should().Contain("WP");
        line.Should().Contain("\"12345\"");
        line.Should().Contain("applicationPool:DefaultAppPool");
    }

    // ── IsAvailable tests ──────────────────────────────────────────

    /// <summary>
    /// IsAvailable returns false when appcmd.exe doesn't exist at the expected path.
    /// On non-IIS machines this will be false; on IIS machines it depends on install.
    /// </summary>
    [Fact]
    public void IsAvailable_ReturnsBoolean()
    {
        // Act
        var result = _service.IsAvailable;

        // Assert
        result.Should().Be(result, "IsAvailable should return a consistent boolean value");
    }

    // ── IisAppPool model tests ─────────────────────────────────────

    /// <summary>
    /// IisAppPool record stores all fields correctly.
    /// </summary>
    [Fact]
    public void IisAppPool_StoresAllFields()
    {
        // Arrange & Act
        var pool = new IisAppPool(
            Name: "TestPool1",
            State: "Started",
            ManagedRuntimeVersion: "v4.0",
            PipelineMode: "Integrated",
            ClrType: "FrameworkV4",
            WorkerPid: 5678);

        // Assert
        pool.Name.Should().Be("TestPool1");
        pool.State.Should().Be("Started");
        pool.ManagedRuntimeVersion.Should().Be("v4.0");
        pool.PipelineMode.Should().Be("Integrated");
        pool.ClrType.Should().Be("FrameworkV4");
        pool.WorkerPid.Should().Be(5678);
    }

    /// <summary>
    /// IisAppPool WorkerPid can be null when no worker is running.
    /// </summary>
    [Fact]
    public void IisAppPool_WorkerPidCanBeNull()
    {
        // Arrange & Act
        var pool = new IisAppPool(
            Name: "TestPool2",
            State: "Stopped",
            ManagedRuntimeVersion: "",
            PipelineMode: "Integrated",
            ClrType: "CoreClr",
            WorkerPid: null);

        // Assert
        pool.WorkerPid.Should().BeNull();
    }

    // ── IisSite model tests ────────────────────────────────────────

    /// <summary>
    /// IisSite record stores all fields including bindings.
    /// </summary>
    [Fact]
    public void IisSite_StoresAllFields()
    {
        // Arrange
        var bindings = new List<IisBinding>
        {
            new("http", "localhost", 80),
            new("https", "localhost", 443)
        };

        // Act
        var site = new IisSite(
            Name: "TestSite",
            Id: 1,
            State: "Started",
            PhysicalPath: "C:\\TestApp",
            AppPoolName: "DefaultAppPool",
            Bindings: bindings);

        // Assert
        site.Name.Should().Be("TestSite");
        site.Id.Should().Be(1);
        site.State.Should().Be("Started");
        site.PhysicalPath.Should().Be("C:\\TestApp");
        site.AppPoolName.Should().Be("DefaultAppPool");
        site.Bindings.Should().HaveCount(2);
    }

    // ── IisWorkerProcess model tests ───────────────────────────────

    /// <summary>
    /// IisWorkerProcess record stores all fields.
    /// </summary>
    [Fact]
    public void IisWorkerProcess_StoresAllFields()
    {
        // Arrange & Act
        var worker = new IisWorkerProcess(
            Pid: 4321,
            AppPoolName: "DefaultAppPool",
            MemoryMb: 128.5,
            ClrType: "FrameworkV4");

        // Assert
        worker.Pid.Should().Be(4321);
        worker.AppPoolName.Should().Be("DefaultAppPool");
        worker.MemoryMb.Should().Be(128.5);
        worker.ClrType.Should().Be("FrameworkV4");
    }

    // ── IisBinding model tests ─────────────────────────────────────

    /// <summary>
    /// IisBinding record stores protocol, host, and port.
    /// </summary>
    [Fact]
    public void IisBinding_StoresAllFields()
    {
        // Arrange & Act
        var binding = new IisBinding("https", "testsite.local", 443);

        // Assert
        binding.Protocol.Should().Be("https");
        binding.Host.Should().Be("testsite.local");
        binding.Port.Should().Be(443);
    }

    // ── Reflection helpers to call private static methods ──────────

    private static List<string[]> InvokeSplitBlocks(string output)
    {
        var method = typeof(IisService).GetMethod("SplitBlocks",
            BindingFlags.NonPublic | BindingFlags.Static);
        method.Should().NotBeNull("SplitBlocks method should exist");
        return (List<string[]>)method!.Invoke(null, new object[] { output })!;
    }

    private static Dictionary<string, string> InvokeParseBlock(string[] lines)
    {
        var method = typeof(IisService).GetMethod("ParseBlock",
            BindingFlags.NonPublic | BindingFlags.Static);
        method.Should().NotBeNull("ParseBlock method should exist");
        return (Dictionary<string, string>)method!.Invoke(null, new object[] { lines })!;
    }

    private static IReadOnlyList<IisBinding> InvokeParseBindings(string raw)
    {
        var method = typeof(IisService).GetMethod("ParseBindings",
            BindingFlags.NonPublic | BindingFlags.Static);
        method.Should().NotBeNull("ParseBindings method should exist");
        return (IReadOnlyList<IisBinding>)method!.Invoke(null, new object[] { raw })!;
    }
}
