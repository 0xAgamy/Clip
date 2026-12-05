using Microsoft.Extensions.Logging;

namespace Clips.UnitTests.TestSupport;

public sealed record CapturedLog(
    LogLevel Level,
    EventId EventId,
    string Message,
    Exception? Exception,
    IReadOnlyDictionary<string, object?> State,
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Scopes);

public sealed class TestLogger<T> : ILogger<T>
{
    private readonly object _gate = new();
    private readonly List<CapturedLog> _entries = [];
    private readonly List<IReadOnlyDictionary<string, object?>> _scopes = [];

    public IReadOnlyList<CapturedLog> Entries
    {
        get
        {
            lock (_gate)
            {
                return _entries.ToArray();
            }
        }
    }

    public IDisposable BeginScope<TState>(TState state) where TState : notnull
    {
        var scope = ToDictionary(state);

        lock (_gate)
        {
            _scopes.Add(scope);
        }

        return new Scope(this, scope);
    }

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var entry = new CapturedLog(
            logLevel,
            eventId,
            formatter(state, exception),
            exception,
            ToDictionary(state),
            SnapshotScopes());

        lock (_gate)
        {
            _entries.Add(entry);
        }
    }

    private IReadOnlyList<IReadOnlyDictionary<string, object?>> SnapshotScopes()
    {
        lock (_gate)
        {
            return _scopes.ToArray();
        }
    }

    private static IReadOnlyDictionary<string, object?> ToDictionary<TState>(TState state)
    {
        if (state is IEnumerable<KeyValuePair<string, object?>> properties)
        {
            return properties.ToDictionary(pair => pair.Key, pair => pair.Value);
        }

        return new Dictionary<string, object?> { ["State"] = state };
    }

    private sealed class Scope : IDisposable
    {
        private readonly TestLogger<T> _owner;
        private readonly IReadOnlyDictionary<string, object?> _scope;
        private bool _disposed;

        public Scope(TestLogger<T> owner, IReadOnlyDictionary<string, object?> scope)
        {
            _owner = owner;
            _scope = scope;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            lock (_owner._gate)
            {
                var index = _owner._scopes.LastIndexOf(_scope);
                if (index >= 0)
                {
                    _owner._scopes.RemoveAt(index);
                }
            }
        }
    }
}
