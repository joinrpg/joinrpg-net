using JoinRpg.Common.Telegram;
using JoinRpg.Interfaces;
using JoinRpg.Services.Impl.Finances;
using JoinRpg.Services.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JoinRpg.Services.Impl.Test.Finances;

/// <summary>
/// Юнит-тесты джобы ежемесячного финансового отчёта в Telegram. Режим Monthly отправляет
/// только 16-го числа (день, когда месяц начинает показываться в виджете на /about),
/// режим Daily (отладка) — каждый день. Джоба берёт самый свежий завершённый месяц
/// и YearToDate из BudgetReport виджета.
/// </summary>
public class BudgetMonthlyReportJobTest
{
    // 22-е — не 16-е; 16-е — день отправки отчёта
    private static readonly DateTimeOffset Not16th = new(2026, 11, 22, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Day16th = new(2026, 11, 16, 9, 0, 0, TimeSpan.Zero);

    private const long TestChatId = -1004315256401;

    private static readonly BudgetReport Report = new(
    [
        new BudgetPeriodSums(BudgetPeriodKind.Month, new DateOnly(2026, 10, 1), Income: 100000m, Expense: 60000m),
        new BudgetPeriodSums(BudgetPeriodKind.Month, new DateOnly(2026, 9, 1), Income: 1m, Expense: 1m),
        new BudgetPeriodSums(BudgetPeriodKind.Month, new DateOnly(2026, 8, 1), Income: 1m, Expense: 1m),
        new BudgetPeriodSums(BudgetPeriodKind.YearToDate, new DateOnly(2026, 1, 1), Income: 500000m, Expense: 300000m),
        new BudgetPeriodSums(BudgetPeriodKind.CompletedYear, new DateOnly(2025, 1, 1), Income: 1m, Expense: 1m),
    ]);

    [Fact]
    public async Task RunOnce_Daily_Not16th_PreparesAndSendsFinalReport()
    {
        var widgetService = new FakeBudgetWidgetService(Report);
        var telegramService = new FakeTelegramServiceFactory();
        var htmlPreparer = new FakeTelegramHtmlPreparer(new TelegramHtmlString("prepared"));
        var job = CreateJob(widgetService, telegramService, BudgetMonthlyReportSchedule.Daily, Not16th, htmlPreparer);

        await job.RunOnce(CancellationToken.None);

        widgetService.WasCalled.ShouldBeTrue();
        telegramService.Sender.Message!.ChatId.ShouldBe(new TelegramChatId(TestChatId));
        htmlPreparer.Input.ShouldNotBeNull().ShouldContain("За октябрь 2026:");
        htmlPreparer.Input.ShouldContain("За весь 2026 год:");
        telegramService.Sender.Message.Text.ShouldBe("prepared");
        telegramService.Sender.Message.Format.ShouldBe(TelegramTextFormat.Html);
    }

    [Fact]
    public async Task RunOnce_Monthly_Not16th_SendsNothing()
    {
        var widgetService = new FakeBudgetWidgetService(Report);
        var telegramService = new FakeTelegramServiceFactory();
        var job = CreateJob(widgetService, telegramService, BudgetMonthlyReportSchedule.Monthly, Not16th);

        await job.RunOnce(CancellationToken.None);

        widgetService.WasCalled.ShouldBeFalse();
        telegramService.Sender.Message.ShouldBeNull();
    }

    [Fact]
    public async Task RunOnce_Monthly_16th_SendsReport()
    {
        var widgetService = new FakeBudgetWidgetService(Report);
        var telegramService = new FakeTelegramServiceFactory();
        var job = CreateJob(widgetService, telegramService, BudgetMonthlyReportSchedule.Monthly, Day16th);

        await job.RunOnce(CancellationToken.None);

        telegramService.Sender.Message.ShouldNotBeNull();
        telegramService.Sender.Message.Text.ShouldContain("За октябрь 2026:");
        telegramService.Sender.Message.Text.ShouldContain("За весь 2026 год:");
    }

    [Fact]
    public async Task RunOnce_PassesCancellationTokenToSender()
    {
        var telegramService = new FakeTelegramServiceFactory();
        var job = CreateJob(new FakeBudgetWidgetService(Report), telegramService, BudgetMonthlyReportSchedule.Daily, Not16th);
        using var cancellation = new CancellationTokenSource();

        await job.RunOnce(cancellation.Token);

        telegramService.Sender.CancellationToken.ShouldBe(cancellation.Token);
    }

    private static BudgetMonthlyReportJob CreateJob(
        FakeBudgetWidgetService widgetService,
        FakeTelegramServiceFactory telegramService,
        BudgetMonthlyReportSchedule schedule,
        DateTimeOffset now,
        FakeTelegramHtmlPreparer? htmlPreparer = null)
        => new(
            widgetService,
            telegramService,
            htmlPreparer ?? new FakeTelegramHtmlPreparer(),
            Options.Create(new BudgetOptions { Project = new ProjectIdentification(183) }),
            Options.Create(new BudgetMonthlyReportOptions { TelegramChatId = new TelegramChatId(TestChatId), Schedule = schedule }),
            new FixedTimeProvider(now),
            NullLogger<BudgetMonthlyReportJob>.Instance);

    private sealed class FakeBudgetWidgetService(BudgetReport report) : IBudgetWidgetService
    {
        public bool WasCalled { get; private set; }

        public Task<BudgetReport> LoadBudgetReport(ProjectIdentification budgetProject, DateOnly today)
        {
            WasCalled = true;
            return Task.FromResult(report);
        }
    }

    private sealed class FakeTelegramSender : ITelegramSender
    {
        public TelegramOutgoingMessage? Message { get; private set; }
        public CancellationToken CancellationToken { get; private set; }

        public Task<TelegramSendResult> SendAsync(
            TelegramOutgoingMessage message,
            CancellationToken cancellationToken = default)
        {
            Message = message;
            CancellationToken = cancellationToken;
            return Task.FromResult<TelegramSendResult>(new TelegramSendSucceeded(456));
        }
    }

    private sealed class FakeTelegramServiceFactory : ITelegramServiceFactory
    {
        public FakeTelegramSender Sender { get; } = new();

        public ITelegramSender GetSender(string? botKey = null) => Sender;

        public ITelegramBotInfoProvider GetBotInfo(string? botKey = null) => throw new NotSupportedException();

        public ITelegramChatService GetChats(string? botKey = null) => throw new NotSupportedException();
    }

    private sealed class FakeTelegramHtmlPreparer(TelegramHtmlString? result = null) : ITelegramHtmlPreparer
    {
        public string? Input { get; private set; }

        public TelegramHtmlString Prepare(string html)
        {
            Input = html;
            return result ?? new TelegramHtmlString(html);
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
