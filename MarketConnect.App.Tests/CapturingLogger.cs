using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace MarketConnect.App.Tests;

// Records each log call's level and exception so a test can assert that a failure was logged.
internal sealed class CapturingLogger<T> : ILogger<T>
{
    public ConcurrentQueue<(LogLevel Level, Exception? Error)> Entries { get; } = new();
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter) => Entries.Enqueue((logLevel, exception));
}
