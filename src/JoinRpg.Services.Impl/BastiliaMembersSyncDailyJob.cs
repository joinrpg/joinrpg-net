using System.Data.Entity;
using JoinRpg.Common.BastiliaRatingClient;
using JoinRpg.Data.Write.Interfaces;
using JoinRpg.DataModel;
using JoinRpg.Domain;

namespace JoinRpg.Services.Impl;

/// <summary>
/// Переносит с сайта рейтинга, кто сейчас состоит в клубе «Бастилия», и приводит к этому отображаемые имена.
/// Сохраняет только тех, у кого признак или имя разошлись со списком.
/// </summary>
public class BastiliaMembersSyncDailyJob(
    IBastiliaRatingClient bastiliaRatingClient,
    IUnitOfWork unitOfWork,
    ILogger<BastiliaMembersSyncDailyJob> logger
    ) : IJob
{
    public async Task RunOnce(CancellationToken cancellationToken)
    {
        var memberIds = await bastiliaRatingClient.GetBastiliaActualMembers();
        if (memberIds.Length == 0)
        {
            // Клуб без единого члена — это сбой рейтинга, а не повод снять признак со всех.
            throw new InvalidOperationException("Сайт рейтинга вернул пустой список бастильцев");
        }

        var users = await unitOfWork.GetDbSet<User>()
            .Where(u => u.IsBastiliaMember || memberIds.Contains(u.UserId))
            .ToListAsync(cancellationToken);

        foreach (var unknownId in memberIds.Except(users.Select(u => u.UserId)))
        {
            logger.LogWarning("Бастилец {userId} не найден среди пользователей", unknownId);
        }

        // Имя сверяем тоже: профиль могли сохранить одновременно с джобой, ещё по старому признаку.
        var changed = users
            .Select(u => (User: u, IsMember: memberIds.Contains(u.UserId)))
            .Where(x => x.User.IsBastiliaMember != x.IsMember
                || x.User.PrefferedName != BastiliaNameMark.Apply(x.User.PrefferedName, x.IsMember))
            .ToList();
        foreach (var (user, isMember) in changed)
        {
            user.SetBastiliaMember(isMember);
            logger.LogInformation("Пользователь {userId}: признак бастильца теперь {isBastiliaMember}", user.UserId, user.IsBastiliaMember);
        }

        if (changed.Count > 0)
        {
            await unitOfWork.SaveChangesAsync();
        }
        logger.LogInformation("Бастильцев на сайте рейтинга {memberCount}, изменилось {changedCount}", memberIds.Length, changed.Count);
    }
}
