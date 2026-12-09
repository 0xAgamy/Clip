using FluentAssertions;
using Microsoft.Extensions.Configuration;

namespace Clips.UnitTests.Api.Logging;

public class SerilogConfigurationTests
{
    [Fact]
    public void AppSettings_ContainsSerilogSectionWithSinks()
    {
        var configuration = LoadConfiguration(includeDevelopment: false);

        configuration.GetSection("Serilog").Exists().Should().BeTrue();
        configuration["Serilog:MinimumLevel:Default"].Should().Be("Information");
        configuration.GetSection("Serilog:WriteTo").GetChildren().Should().NotBeEmpty();
    }

    [Fact]
    public void AppSettings_EnrichesWithMachineThreadAndProcess()
    {
        var configuration = LoadConfiguration(includeDevelopment: false);

        var enrichers = configuration
            .GetSection("Serilog:Enrich")
            .GetChildren()
            .Select(section => section.Value)
            .ToArray();

        enrichers.Should().Contain(
            ["WithMachineName", "WithThreadId", "WithProcessId"]);
    }

    [Fact]
    public void DevelopmentSettings_OverridesClipsToDebug()
    {
        var configuration = LoadDevelopmentConfiguration();

        configuration["Serilog:MinimumLevel:Override:Clips"].Should().Be("Debug");
    }

    [Fact]
    public void DevelopmentSettings_KeepsConsoleAndFileSinks()
    {
        var configuration = LoadDevelopmentConfiguration();

        var sinkNames = configuration
            .GetSection("Serilog:WriteTo")
            .GetChildren()
            .Select(section => section["Name"])
            .ToArray();

        sinkNames.Should().Contain(["Console", "File"]);
    }

    [Fact]
    public void CombinedConfiguration_CanBeReadWithoutThrowing()
    {
        var configuration = LoadConfiguration(includeDevelopment: true);

        configuration["Serilog:Properties:Application"].Should().Be("Clips.Api");
        configuration["Serilog:MinimumLevel:Override:Clips"].Should().Be("Debug");

        var act = () => configuration
            .GetSection("Serilog")
            .GetChildren()
            .SelectMany(section => section.GetChildren())
            .ToArray();

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FileSink_DoesNotEnableBufferedAndSharedTogether(
        bool includeDevelopment)
    {
        var configuration = LoadConfiguration(includeDevelopment);

        var fileSinks = configuration
            .GetSection("Serilog:WriteTo")
            .GetChildren()
            .Where(section => section["Name"] == "File");

        foreach (var sink in fileSinks)
        {
            var shared = sink.GetValue<bool>("Args:shared");
            var buffered = sink.GetValue<bool>("Args:buffered");

            (shared && buffered).Should().BeFalse(
                "Serilog.Sinks.File rejects buffered writes when file sharing is enabled");
        }
    }

    private static IConfigurationRoot LoadConfiguration(bool includeDevelopment)
    {
        var builder = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false);

        if (includeDevelopment)
        {
            builder.AddJsonFile(
                "appsettings.Development.json",
                optional: false,
                reloadOnChange: false);
        }

        return builder.Build();
    }

    private static IConfigurationRoot LoadDevelopmentConfiguration()
    {
        return new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile(
                "appsettings.Development.json",
                optional: false,
                reloadOnChange: false)
            .Build();
    }
}
