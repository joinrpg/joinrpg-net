using System.Reflection;
using JoinRpg.IdPortal.OAuthServer;
using Microsoft.Extensions.Logging.Abstractions;
using OpenIddict.Abstractions;

namespace JoinRpg.IdPortal.Test.OAuthServer;

/// <summary>Предел времени на запуск. Что именно удаляется — в <see cref="Scenarios.PruneOAuthTokensScenario"/>.</summary>
public class PruneOAuthTokensJobTest
{
    private readonly ManualTimeProvider time = new();
    private readonly IOpenIddictTokenManager tokens = DispatchProxy.Create<IOpenIddictTokenManager, PruneProxy>();
    private readonly IOpenIddictAuthorizationManager authorizations = DispatchProxy.Create<IOpenIddictAuthorizationManager, PruneProxy>();

    private PruneOAuthTokensJob CreateJob()
        => new(tokens, authorizations, time, NullLogger<PruneOAuthTokensJob>.Instance);

    [Fact]
    public async Task TimeLimitReached_FailsWithTimeout()
    {
        ((PruneProxy)tokens).Hangs = true;

        var run = CreateJob().RunOnce(CancellationToken.None);
        time.DueTime.ShouldBe(PruneOAuthTokensJob.TimeLimit);
        run.IsCompleted.ShouldBeFalse();
        time.Elapse();

        // Не OperationCanceledException: её легко принять за штатную остановку приложения.
        _ = await Should.ThrowAsync<TimeoutException>(run);
        ((PruneProxy)authorizations).Calls.ShouldBe(0);
    }

    /// <summary>Предел общий: авторизациям достаётся то, что осталось от токенов.</summary>
    [Fact]
    public async Task TimeLimitReachedOnAuthorizations_FailsWithTimeout()
    {
        ((PruneProxy)authorizations).Hangs = true;

        var run = CreateJob().RunOnce(CancellationToken.None);
        time.TimersCreated.ShouldBe(1);
        time.Elapse();

        _ = await Should.ThrowAsync<TimeoutException>(run);
        ((PruneProxy)tokens).Calls.ShouldBe(1);
    }

    [Fact]
    public async Task ApplicationStopping_IsPropagatedAsCancellation()
    {
        ((PruneProxy)tokens).Hangs = true;
        using var stopping = new CancellationTokenSource();

        var run = CreateJob().RunOnce(stopping.Token);
        await stopping.CancelAsync();

        _ = await Should.ThrowAsync<OperationCanceledException>(run);
    }

    /// <summary>Менеджер OpenIddict, у которого есть только <c>PruneAsync</c>: сразу готово или ждёт отмены.</summary>
    public class PruneProxy : DispatchProxy
    {
        public bool Hangs { get; set; }

        public int Calls { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            targetMethod.ShouldNotBeNull().Name.ShouldBe(nameof(IOpenIddictTokenManager.PruneAsync));
            Calls++;
            return PruneAsync((CancellationToken)args.ShouldNotBeNull()[1]!);
        }

        private async ValueTask<long> PruneAsync(CancellationToken cancellationToken)
        {
            if (Hangs)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return 0;
        }
    }

    /// <summary>Время стоит, таймер срабатывает по команде теста.</summary>
    private sealed class ManualTimeProvider : TimeProvider
    {
        private Action? elapse;

        public TimeSpan? DueTime { get; private set; }

        public int TimersCreated { get; private set; }

        public void Elapse() => elapse.ShouldNotBeNull()();

        public override DateTimeOffset GetUtcNow() => new(2026, 12, 31, 0, 0, 0, TimeSpan.Zero);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            TimersCreated++;
            DueTime = dueTime;
            elapse = () => callback(state);
            return new ManualTimer();
        }

        private sealed class ManualTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose() { }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
