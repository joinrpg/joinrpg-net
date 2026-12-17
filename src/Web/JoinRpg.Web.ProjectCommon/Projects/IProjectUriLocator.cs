namespace JoinRpg.Web.ProjectCommon.Projects;

public interface IProjectUriLocator
{
    Uri GetMyClaimUri(ProjectIdentification projectId);
    Uri GetAddClaimUri(ProjectIdentification projectId);
    Uri GetCreatePlotUri(ProjectIdentification projectId);

    Uri GetRolesListUri(ProjectIdentification projectId);
    Uri GetCaptainCabinetUri(ProjectIdentification projectId);

    /// <summary>Снятие блокировки проекта (ADR023): мастеру с правом менять настройки или админу.</summary>
    Uri GetUnblockUri(ProjectIdentification projectId);

    /// <summary>Создание персонажа без привязки к группе. Для группы — <see cref="ICharacterGroupUriLocator.GetCreateCharacterUri"/>.</summary>
    Uri GetCreateCharacterUri(ProjectIdentification projectId);

    /// <summary>Рассылка по выбранным заявкам.</summary>
    Uri GetMassMailUri(ProjectIdentification projectId, IReadOnlyCollection<ClaimIdentification> claimIds);

    /// <summary>Печать выбранных персонажей.</summary>
    Uri GetPrintCharactersUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds);

    /// <summary>Бейджи выбранных персонажей; шаблон выбирается на открывшейся странице, если их несколько.</summary>
    Uri GetPrintBadgesUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds);

    /// <summary>Только раздатка выбранных персонажей.</summary>
    Uri GetPrintHandoutUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds);

    /// <summary>Наклейки на конверты выбранных персонажей.</summary>
    Uri GetPrintStickersUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds);

    /// <summary>Настройки сохранённой сетки ролей.</summary>
    Uri GetRoleGridEditUri(ProjectRolesListIdentification rolesListId);

    /// <summary>Печатная версия сохранённой сетки ролей (ADR029).</summary>
    Uri GetRoleGridPrintUri(ProjectRolesListIdentification rolesListId);

    /// <summary>Печатная версия классической сетки ролей (ADR029).</summary>
    Uri GetClassicRoleGridPrintUri(ProjectIdentification projectId, CharacterGroupIdentification? groupId, bool hotOnly);
}
