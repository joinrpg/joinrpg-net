using System.Collections.Concurrent;

namespace JoinRpg.IdPortal.Test.Infrastructure;

public sealed class CapturingLogger<T> : ILogger<T>
{
    public ConcurrentQueue<LogLevel> Levels { get; } = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        => Levels.Enqueue(logLevel);
}
