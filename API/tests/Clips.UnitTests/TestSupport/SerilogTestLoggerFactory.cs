using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Extensions.Logging;

namespace Clips.UnitTests.TestSupport;

public static class SerilogTestLoggerFactory
{
    public static (Serilog.ILogger Logger, TestSink Sink) CreateLogger()
    {
        var sink = new TestSink();

        var logger = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .Enrich.FromLogContext()
            .WriteTo.Sink(sink)
            .CreateLogger();

        return (logger, sink);
    }

    public static (ILoggerFactory Factory, TestSink Sink) Create()
    {
        var (logger, sink) = CreateLogger();

        return (new SerilogLoggerFactory(logger), sink);
    }
}
