using Microsoft.Extensions.Logging;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Что остров покажет вместо вечной загрузки, если первичная загрузка не удалась (#5756),
/// и что попадёт в лог.
/// </summary>
public class LoadFailureExtensionsTest
{
    private sealed class RecordingLogger : ILogger
    {
        public List<(LogLevel Level, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, exception));
    }

    [Fact]
    public async Task Success_ReturnsNull()
    {
        var logger = new RecordingLogger();
        var loaded = false;

        var error = await logger.TryLoadAsync(() =>
        {
            loaded = true;
            return Task.CompletedTask;
        });

        error.ShouldBeNull();
        loaded.ShouldBeTrue();
        logger.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task ServerRefusal_ShowsReasonWithoutLogging()
    {
        var logger = new RecordingLogger();

        var error = await logger.TryLoadAsync(() => throw new ServerProblemException("Недостаточно прав для этого действия"));

        error.ShouldBe("Не удалось загрузить: Недостаточно прав для этого действия");
        logger.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task Failure_ShowsGenericTextAndLogsError()
    {
        var logger = new RecordingLogger();
        var failure = new HttpRequestException("500");

        var error = await logger.TryLoadAsync(() => throw failure);

        error.ShouldBe(LoadFailureExtensions.UnknownFailureMessage);
        logger.Entries.ShouldHaveSingleItem().ShouldBe((LogLevel.Error, failure));
    }
}
