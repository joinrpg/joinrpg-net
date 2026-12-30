using JoinRpg.DataModel.Mocks;
using JoinRpg.DataModel.Mocks.Fakes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.Web.ProjectCommon;
using Microsoft.Extensions.Logging;

namespace JoinRpg.Services.Advertisement.Test;

public class AdvertisementJobTests
{
    private readonly MockedProject mock = new() { Project = { ProjectId = 1 } };
    private readonly CharacterIdentification characterId;
    private readonly FakeSender sender = new();
    private readonly RecordingLogger logger = new();

    public AdvertisementJobTests()
    {
        mock.Project.Details.IsPublicProject = true;
        mock.ReInitProjectInfo();
        characterId = new CharacterIdentification(mock.ProjectInfo.ProjectId, mock.Character.CharacterId);
    }

    private AdvertisementJob CreateJob(FakeLogRepository logRepository, params AdvertisementScheduleInfo[] schedules) => new(
        new FakeScheduleRepository(schedules),
        logRepository,
        new FakeProjectRepository(),
        new StubMetadataRepository(mock.ProjectInfo),
        new FakeCharacterInfoRepository(mock),
        sender,
        new FakeCharacterUriLocator(),
        logger);

    [Fact]
    public async Task RunOnce_FailureOnOneSchedule_StillSendsForOthers()
    {
        var missingCharacterId = new CharacterIdentification(mock.ProjectInfo.ProjectId, 100500);
        var failing = CreateSchedule(1, mock.ProjectInfo.ProjectId);
        var healthy = CreateSchedule(2, mock.ProjectInfo.ProjectId);

        var logRepository = new FakeLogRepository(new()
        {
            // Персонажа нет в репозитории, поэтому его загрузка бросит исключение
            [failing.ScheduleId] = missingCharacterId,
            [healthy.ScheduleId] = characterId,
        });

        await CreateJob(logRepository, failing, healthy).RunOnce(CancellationToken.None);

        sender.Sent.ShouldBe([characterId]);
        var entry = logRepository.Recorded.ShouldHaveSingleItem();
        entry.ScheduleId.ShouldBe(healthy.ScheduleId);
        entry.Status.ShouldBe(AdvertisementLogStatus.Sent);

        var (message, exception) = logger.Errors.ShouldHaveSingleItem();
        exception.ShouldBeOfType<JoinRpgEntityNotFoundException>();
        message.ShouldContain(failing.Channel.Name);
    }

    [Fact]
    public async Task RunOnce_SentButNotLogged_StopsJob()
    {
        var writeFailure = new InvalidOperationException("Запись в журнал не работает");

        var exception = await Should.ThrowAsync<AdvertisementJob.AdvertisementLogWriteException>(RunWithLogFailure(writeFailure));

        exception.InnerException.ShouldBe(writeFailure);
        sender.Sent.ShouldBe([characterId]);
    }

    [Fact]
    public async Task RunOnce_Cancelled_StopsJob()
    {
        _ = await Should.ThrowAsync<OperationCanceledException>(RunWithLogFailure(new OperationCanceledException()));

        sender.Sent.ShouldBe([characterId]);
    }

    private Task RunWithLogFailure(Exception writeFailure)
    {
        var first = CreateSchedule(1, mock.ProjectInfo.ProjectId);
        var second = CreateSchedule(2, mock.ProjectInfo.ProjectId);
        var logRepository = new FakeLogRepository(new()
        {
            [first.ScheduleId] = characterId,
            [second.ScheduleId] = characterId,
        })
        {
            WriteFailure = writeFailure,
        };

        return CreateJob(logRepository, first, second).RunOnce(CancellationToken.None);
    }

    private static AdvertisementScheduleInfo CreateSchedule(int id, ProjectIdentification projectId) => new(
        new AdvertisementScheduleIdentification(id),
        new PostingChannelInfo(
            new PostingChannelIdentification(id), Name: $"Канал {id}", projectId, new TelegramChannelSettings(new TelegramChatId(-100))),
        AdvertisementMethod.SingleHotRole,
        // Джоба смотрит на сегодняшний день недели
        Enum.GetValues<DayOfWeek>().ToHashSet());

    private sealed class FakeScheduleRepository(IReadOnlyCollection<AdvertisementScheduleInfo> schedules) : IAdvertisementScheduleRepository
    {
        public Task<IReadOnlyCollection<AdvertisementScheduleInfo>> GetActiveSchedules() => Task.FromResult(schedules);
        public Task<IReadOnlyCollection<AdvertisementScheduleInfo>> GetAllSchedules() => throw new NotSupportedException();
    }

    private sealed class FakeLogRepository(Dictionary<AdvertisementScheduleIdentification, CharacterIdentification> hotCharacters) : IAdvertisementLogRepository
    {
        public List<AdvertisementLogEntryInfo> Recorded { get; } = [];

        public Exception? WriteFailure { get; init; }

        public Task<IReadOnlyCollection<CharacterAdvertisementInfo>> GetHotCharactersAdvertisementInfo(
            AdvertisementScheduleIdentification scheduleId, ProjectIdentification projectId)
            => Task.FromResult<IReadOnlyCollection<CharacterAdvertisementInfo>>(
            [
                new(
                    new CharacterWithProject(
                        hotCharacters[scheduleId],
                        CharacterName: "Роль",
                        IsPublic: true,
                        IsActive: true,
                        new ProjectName("Проект"),
                        new DataModel.MarkdownDbValue(),
                        new DataModel.MarkdownDbValue(),
                        []),
                    AdvertisementCount: 0,
                    AlreadySentForSchedule: false),
            ]);

        public Task<bool> WasProjectAdvertisedAmongLastN(
            AdvertisementScheduleIdentification scheduleId, ProjectIdentification projectId, int n) => Task.FromResult(false);

        public Task RecordAdvertisement(AdvertisementLogEntryInfo entry)
        {
            if (WriteFailure is not null)
            {
                return Task.FromException(WriteFailure);
            }
            Recorded.Add(entry);
            return Task.CompletedTask;
        }

        public Task RecordAdvertisementBatch(
            AdvertisementScheduleIdentification scheduleId,
            AdvertisementMethod method,
            AdvertisementLogStatus status,
            DateTimeOffset sentAt,
            IReadOnlyCollection<ProjectIdentification> projectIds) => throw new NotSupportedException();
    }

    /// <summary>В отличие от общего фейка отдаёт карточку КогдаИгры в будущем: без неё проект не рекламируется.</summary>
    private sealed class StubMetadataRepository(ProjectInfo projectInfo) : IProjectMetadataRepository
    {
        public Task<ProjectInfo> GetProjectMetadata(ProjectIdentification projectId, bool ignoreCache = false) => Task.FromResult(projectInfo);

        public Task<ProjectDetails> GetProjectDetails(ProjectInfo projectInfo)
        {
            var begin = DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(1);
            var card = new KogdaIgraGameData(
                new KogdaIgraIdentification(1), "Игра", begin, begin.AddDays(2), "Регион", "МГ", SiteUri: null, IsActive: true, Status: KogdaIgraGameStatus.Ok);
            return Task.FromResult(new ProjectDetails(
                projectInfo, new MarkdownString(""), new MarkdownString(""), [card], false, new MarkdownString(""), []));
        }

        public void PrimeCache(ProjectInfo projectInfo) => throw new NotSupportedException();
    }

    private sealed class FakeSender : IAdvSenderFactory, ISingleHotRoleSender
    {
        public List<CharacterIdentification> Sent { get; } = [];

        public ISingleHotRoleSender Create(PostingChannelInfo channel) => this;
        public INewlyOpenedProjectsDigestSender CreateNewlyOpenedProjectsDigestSender(PostingChannelInfo channel) => throw new NotSupportedException();

        public Task<SendingResult> Send(ProjectInfo project, ProjectDetails details, CharacterInfo character, Uri addClaimUri)
        {
            Sent.Add(character.Id);
            return Task.FromResult(SendingResult.Success());
        }
    }

    private sealed class FakeCharacterUriLocator : ICharacterUriLocator
    {
        public Uri GetDetailsUri(CharacterIdentification characterId) => throw new NotSupportedException();
        public Uri GetAddClaimUri(CharacterIdentification characterId) => new("https://joinrpg.ru/addclaim");
        public Uri GetEditUri(CharacterIdentification characterId) => throw new NotSupportedException();
    }

    private sealed class RecordingLogger : ILogger<AdvertisementJob>
    {
        public List<(string Message, Exception? Exception)> Errors { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error)
            {
                Errors.Add((formatter(state, exception), exception));
            }
        }
    }
}
