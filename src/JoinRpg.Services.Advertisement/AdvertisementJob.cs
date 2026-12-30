using JoinRpg.Common.WebInfrastructure.Job;
using JoinRpg.Data.Interfaces.Characters;
using JoinRpg.Web.ProjectCommon;
using Microsoft.Extensions.Logging;

namespace JoinRpg.Services.Advertisement;

[JobDelay(9)] // 09:00 UTC = 12:00 МСК
internal class AdvertisementJob(
    IAdvertisementScheduleRepository scheduleRepository,
    IAdvertisementLogRepository logRepository,
    IProjectRepository projectRepository,
    IProjectMetadataRepository projectMetadataRepository,
    ICharacterInfoRepository characterInfoRepository,
    IAdvSenderFactory advSenderFactory,
    ICharacterUriLocator characterUriLocator,
    ILogger<AdvertisementJob> logger) : IJob
{
    private const int MinOtherAdvertisementsBetweenRepeats = 3;
    private const int MaxProjectsInDigest = 10;

    /// <summary>Единый префикс логов джобы: расписание / название канала / метод рассылки.</summary>
    private static string DescribeSchedule(AdvertisementScheduleInfo schedule)
        => $"{schedule.ScheduleId} / {schedule.Channel.Name} / {schedule.Method}";

    public async Task RunOnce(CancellationToken cancellationToken)
    {
        var schedules = await scheduleRepository.GetActiveSchedules();
        if (schedules.Count == 0)
        {
            logger.LogInformation("Активных расписаний рекламы нет — джоба ничего не делает");
            return;
        }

        var today = DateTime.UtcNow.DayOfWeek;
        foreach (var schedule in schedules)
        {
            if (!schedule.Days.Contains(today))
            {
                logger.LogInformation(
                    "Расписание {schedule}: сегодня ({today}) не входит в дни рассылки {days}, пропускаем",
                    DescribeSchedule(schedule), today, schedule.Days);
                continue;
            }

            try
            {
                await ProcessSchedule(schedule);
            }
            catch (Exception ex) when (ex is not (OperationCanceledException or AdvertisementLogWriteException))
            {
                // Реклама не отправлена: упавшее расписание отработает в следующий свой день рассылки.
                logger.LogError(ex, "Расписание {schedule}: ошибка обработки, переходим к следующему", DescribeSchedule(schedule));
            }
        }
    }

    private async Task ProcessSchedule(AdvertisementScheduleInfo schedule)
    {
        switch (schedule.Method)
        {
            case AdvertisementMethod.SingleHotRole:
                var sender = advSenderFactory.Create(schedule.Channel);
                if (sender is null)
                {
                    logger.LogWarning(
                        "Расписание {schedule}: канал {channelId} не поддерживается (неизвестный вид или некорректные настройки), пропускаем",
                        DescribeSchedule(schedule), schedule.Channel.ChannelId);
                    break;
                }

                if (schedule.Channel.BoundProjectId is not null)
                {
                    await ProcessProjectBoundScheduleSingleHotRole(schedule, sender);
                }
                else
                {
                    await ProcessCommonSingleHotRole(schedule, sender);
                }
                break;
            case AdvertisementMethod.NewlyOpenedProjectsDigest:
                var digestSender = advSenderFactory.CreateNewlyOpenedProjectsDigestSender(schedule.Channel);
                if (digestSender is null)
                {
                    logger.LogWarning(
                        "Расписание {schedule}: канал {channelId} не поддерживается (неизвестный вид или некорректные настройки), пропускаем",
                        DescribeSchedule(schedule), schedule.Channel.ChannelId);
                    break;
                }

                await ProcessNewlyOpenedProjectsDigest(schedule, digestSender);
                break;
            default:
                logger.LogWarning("Расписание {schedule}: метод не реализован, пропускаем", DescribeSchedule(schedule));
                break;
        }
    }

    private async Task ProcessProjectBoundScheduleSingleHotRole(AdvertisementScheduleInfo schedule, ISingleHotRoleSender sender)
    {
        var projectId = schedule.Channel.BoundProjectId!;

        logger.LogInformation(
            "Расписание {schedule}: привязано к проекту {projectId}",
            DescribeSchedule(schedule), projectId);

        await TryAdvertiseProject(projectId, schedule, sender);
    }

    private async Task ProcessCommonSingleHotRole(AdvertisementScheduleInfo schedule, ISingleHotRoleSender sender)
    {
        var candidates = await projectRepository.GetPublicProjectsOpenForHotRoleAdvertisement(schedule.Regions);
        if (candidates.Count == 0)
        {
            logger.LogInformation("Расписание {schedule}: нет проектов с горячими ролями для рекламы", DescribeSchedule(schedule));
            return;
        }

        foreach (var candidate in AdvertisementGameRanking.OrderByPriority(candidates))
        {
            logger.LogInformation(
                "Расписание {schedule}: наиболее приоритетный проект {projectId}",
                DescribeSchedule(schedule), candidate.ProjectId);

            if (await TryAdvertiseProject(candidate.ProjectId, schedule, sender))
            {
                return;
            }
            // проект не подошёл (нет карточки КогдаИгры в будущем со статусом Ок или не осталось горячих ролей) — пробуем следующий по приоритету
        }

        logger.LogInformation("Расписание {schedule}: не нашлось ни одной подходящей роли ни в одном проекте", DescribeSchedule(schedule));
    }

    /// <returns>true, если для проекта была выбрана и отправлена роль; false — если проект не подошёл (не открыт для рекламы, нет карточки КогдаИгры в будущем со статусом Ок или горячих ролей).</returns>
    private async Task<bool> TryAdvertiseProject(ProjectIdentification projectId, AdvertisementScheduleInfo schedule, ISingleHotRoleSender sender)
    {
        if (await ValidateForAdvertisement(projectId, schedule) is not { } details)
        {
            return false;
        }

        var characterId = await TrySelectSingleHotRoleForProject(projectId, schedule);
        if (characterId is null)
        {
            logger.LogInformation(
                "Расписание {schedule}: в проекте {projectId} не осталось подходящих горячих ролей",
                DescribeSchedule(schedule), projectId);
            return false;
        }

        logger.LogInformation(
            "Расписание {schedule}: выбрана роль {characterId} в проекте {projectId} для отправки",
            DescribeSchedule(schedule), characterId, projectId);

        await SendSingleHotRole(characterId, details.ProjectInfo, details, sender, schedule);
        return true;
    }

    /// <summary>
    /// Общие проверки перед рекламой проекта — используются и для одиночной горячей роли, и для
    /// дайджеста: проект сейчас публичный и открыт для заявок, не на кулдауне в этом расписании,
    /// есть карточка КогдаИгры в будущем со статусом Ок.
    /// </summary>
    private async Task<DomainTypes.ProjectMetadata.ProjectDetails?> ValidateForAdvertisement(
        ProjectIdentification projectId, AdvertisementScheduleInfo schedule)
    {
        var details = await projectMetadataRepository.GetProjectDetails(projectId);
        var projectInfo = details.ProjectInfo;
        if (projectInfo.ProjectStatus != ProjectLifecycleStatus.ActiveClaimsOpen || !projectInfo.ClaimSettings.IsPublicProject)
        {
            logger.LogInformation(
                "Расписание {schedule}: проект {projectId} сейчас не открыт для рекламы (не публичный или не принимает заявки), пропускаем",
                DescribeSchedule(schedule), projectId);
            return null;
        }

        if (await logRepository.WasProjectAdvertisedAmongLastN(schedule.ScheduleId, projectId, MinOtherAdvertisementsBetweenRepeats))
        {
            logger.LogInformation(
                "Расписание {schedule}: проект {projectId} на кулдауне (рекламировался среди последних {n} реклам в канале), пропускаем",
                DescribeSchedule(schedule), projectId, MinOtherAdvertisementsBetweenRepeats);
            return null;
        }

        if (details.NearestFutureOkKogdaIgraCard is null)
        {
            logger.LogInformation(
                "Расписание {schedule}: у проекта {projectId} нет карточки КогдаИгры в будущем со статусом Ок (привязано карточек: {cardCount}), пропускаем",
                DescribeSchedule(schedule), projectId, details.KogdaIgraCards.Count);
            return null;
        }

        if (schedule.Channel.BoundProjectId is null && schedule.Regions is { } regions)
        {
            // Каналы с привязанным проектом фильтром не ограничиваются; для остальных —
            // страхующая проверка: регион именно той карточки, что будет показана,
            // должен входить в фильтр (запрос отбирает по существованию подходящей карточки,
            // а показывается ближайшая будущая — она может быть из другого региона).
            var cardRegion = details.NearestFutureOkKogdaIgraCard.RegionId;
            if (cardRegion is null || !regions.Contains(cardRegion.Value))
            {
                logger.LogInformation(
                    "Расписание {schedule}: регион показываемой карточки КогдаИгры ({cardRegion}) не входит в фильтр расписания, проект {projectId} пропускаем",
                    DescribeSchedule(schedule), cardRegion, projectId);
                return null;
            }
        }

        return details;
    }

    private async Task ProcessNewlyOpenedProjectsDigest(AdvertisementScheduleInfo schedule, INewlyOpenedProjectsDigestSender sender)
    {
        var candidates = await projectRepository.GetPublicProjectsOpenedForClaimsInLastWeek(schedule.Regions);

        var digest = new List<(ProjectAdvertisementCandidate Project, KogdaIgraGameData Game)>();
        foreach (var candidate in AdvertisementGameRanking.OrderByPriority(candidates))
        {
            if (digest.Count >= MaxProjectsInDigest)
            {
                break;
            }

            if (await ValidateForAdvertisement(candidate.ProjectId, schedule) is not { } details)
            {
                continue;
            }

            digest.Add((candidate, details.NearestFutureOkKogdaIgraCard!));
        }

        if (digest.Count == 0)
        {
            logger.LogInformation("Расписание {schedule}: нет недавно открывшихся проектов для дайджеста", DescribeSchedule(schedule));
            return;
        }

        logger.LogInformation(
            "Расписание {schedule}: отправка дайджеста из {count} проектов",
            DescribeSchedule(schedule), digest.Count);

        var result = await sender.Send(digest);
        var status = result.Succeeded ? AdvertisementLogStatus.Sent : AdvertisementLogStatus.Failed;

        await WriteLog(schedule, () => logRepository.RecordAdvertisementBatch(
            schedule.ScheduleId, schedule.Method, status, DateTimeOffset.UtcNow,
            [.. digest.Select(d => d.Project.ProjectId)]));
    }

    private async Task<CharacterIdentification?> TrySelectSingleHotRoleForProject(ProjectIdentification projectId, AdvertisementScheduleInfo schedule)
    {
        var roles = await logRepository.GetHotCharactersAdvertisementInfo(schedule.ScheduleId, projectId);
        var candidates = roles.Where(r => !r.AlreadySentForSchedule).ToList();

        logger.LogInformation(
            "Расписание {schedule}: в проекте {projectId} {totalCount} горячих ролей, {candidateCount} ещё не рекламировались",
            DescribeSchedule(schedule), projectId, roles.Count, candidates.Count);

        return HotRoleSelector.SelectLeastAdvertised(candidates)?.Character.CharacterId;
    }

    private async Task SendSingleHotRole(
        CharacterIdentification characterId, ProjectInfo projectInfo, DomainTypes.ProjectMetadata.ProjectDetails details, ISingleHotRoleSender sender, AdvertisementScheduleInfo schedule)
    {
        var character = await characterInfoRepository.GetCharacterInfo(characterId);
        var result = await sender.Send(projectInfo, details, character, characterUriLocator.GetAddClaimUri(characterId));
        var status = result.Succeeded ? AdvertisementLogStatus.Sent : AdvertisementLogStatus.Failed;

        logger.LogInformation(
            "Расписание {schedule}: отправка роли {characterId} — {status}",
            DescribeSchedule(schedule), characterId, status);

        await WriteLog(schedule, () => logRepository.RecordAdvertisement(new AdvertisementLogEntryInfo(
            schedule.ScheduleId, schedule.Method, characterId.ProjectId, characterId, status, DateTimeOffset.UtcNow)));
    }

    private static async Task WriteLog(AdvertisementScheduleInfo schedule, Func<Task> write)
    {
        try
        {
            await write();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new AdvertisementLogWriteException(DescribeSchedule(schedule), ex);
        }
    }

    /// <summary>
    /// Реклама уже отправлена, а в журнал не попала. Останавливает джобу целиком: от повторов защищает
    /// только журнал, и без него остальные расписания слали бы одно и то же.
    /// </summary>
    internal class AdvertisementLogWriteException(string schedule, Exception innerException)
        : Exception($"Расписание {schedule}: не удалось записать отправку в журнал рекламы", innerException);
}
