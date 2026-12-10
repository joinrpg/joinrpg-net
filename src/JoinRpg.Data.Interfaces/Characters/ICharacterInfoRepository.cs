using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;

namespace JoinRpg.Data.Interfaces.Characters;

/// <summary>
/// Загрузка доменного агрегата персонажа (ADR013).
/// </summary>
/// <remarks>
/// Отдельный интерфейс, а не расширение <see cref="ICharacterRepository"/>: тот отдаёт
/// EF-сущности <c>Character</c>, а его реализация прогревает контекст всем проектом целиком
/// (см. ADR011). Здесь этого нет — каждый метод делает ровно один запрос.
/// Заявки грузятся всегда все, включая отклонённые: <see cref="CharacterInfo"/> несёт полную
/// правду о персонаже, а фильтрация сломала бы его инварианты.
/// </remarks>
public interface ICharacterInfoRepository
{
    Task<CharacterInfo?> GetCharacterInfoOrDefault(CharacterIdentification characterId);

    /// <summary>
    /// Версия для пути записи: ProjectInfo приходит снаружи, а не из кеша. Иначе нарушится
    /// инвариант CharacterInfo о единственном экземпляре ProjectInfo (ADR013).
    /// </summary>
    Task<CharacterInfo?> GetCharacterInfoOrDefault(CharacterIdentification characterId, ProjectInfo projectInfo);

    Task<IReadOnlyCollection<CharacterInfo>> GetCharacterInfos(IReadOnlyCollection<CharacterIdentification> characterIds);

    /// <summary>
    /// Персонажи, на которых поданы указанные заявки — одним запросом.
    /// </summary>
    /// <remarks>
    /// Нужен там, где на руках только идентификаторы заявок: так устроен, например, план поселения
    /// (ADR018), который несёт жильцов как <c>ClaimIdentification</c>. Отдельный метод, а не связка
    /// «сначала узнать персонажей по заявкам, потом загрузить их» — иначе на страницу приходится
    /// два запроса вместо одного.
    /// </remarks>
    Task<IReadOnlyCollection<CharacterInfo>> GetCharacterInfosByClaims(IReadOnlyCollection<ClaimIdentification> claimIds);

    /// <summary>
    /// Персонажи проекта, на которых у игрока есть заявки в статусе <paramref name="claimStatusSpec"/> — одним
    /// запросом.
    /// </summary>
    /// <remarks>
    /// Нужен, например, проверке доступа игрока к теме форума (ADR026 §1): видна ли тема, решают
    /// группы персонажей его принятых заявок. Отдельный метод, а не связка «заголовки заявок игрока,
    /// потом их персонажи», — по той же причине, что и <see cref="GetCharacterInfosByClaims"/>.
    /// Заявки в агрегате — все, включая заявки других игроков: статус фильтрует только выбор
    /// персонажей.
    /// </remarks>
    Task<IReadOnlyCollection<CharacterInfo>> GetCharacterInfosByPlayer(
        ProjectIdentification projectId,
        UserIdentification playerId,
        ClaimStatusSpec claimStatusSpec);

    /// <summary>
    /// Персонаж одной заявки. <c>null</c>, если такой заявки нет.
    /// </summary>
    /// <remarks>
    /// Странице одной заявки агрегат рассказывает о ней всё — и персонажа, и игрока, и статус, —
    /// поэтому отдельная загрузка EF-сущности ей не нужна. Суффикс <c>OrDefault</c> — по здешнему
    /// соглашению: версия без него (<see cref="GetCharacterInfo"/>) бросает.
    /// </remarks>
    async Task<CharacterInfo?> GetCharacterInfoByClaimOrDefault(ClaimIdentification claimId)
        => (await GetCharacterInfosByClaims([claimId])).SingleOrDefault();

    /// <summary>
    /// Персонажи, лежащие непосредственно в любой из указанных групп. Раскрытие дерева групп —
    /// на стороне вызывающего (<c>ProjectInfo.GetChildGroupIdsIncludingThis</c>).
    /// </summary>
    /// <param name="spec">
    /// Какие персонажи нужны. По умолчанию все: собирать агрегат (поля, заявки) на удалённых,
    /// которые вызывающему не нужны, — лишняя работа, поэтому спискам стоит просить
    /// <see cref="CharacterStatusSpec.Active"/> явно.
    /// </param>
    Task<IReadOnlyCollection<CharacterInfo>> GetCharacterInfosByGroups(
        ProjectIdentification projectId,
        IReadOnlyCollection<CharacterGroupIdentification> groupIds,
        CharacterStatusSpec spec = CharacterStatusSpec.Any);

    /// <summary>Все персонажи проекта — по умолчанию включая удалённых.</summary>
    Task<IReadOnlyCollection<CharacterInfo>> GetAllCharacterInfos(
        ProjectIdentification projectId,
        CharacterStatusSpec spec = CharacterStatusSpec.Any);

    async Task<CharacterInfo> GetCharacterInfo(CharacterIdentification characterId)
        => await GetCharacterInfoOrDefault(characterId)
            ?? throw new JoinRpgEntityNotFoundException(characterId.CharacterId, "character");

    /// <summary>
    /// Персонажи проекта в виде лёгкой проекции для списков выбора.
    /// </summary>
    /// <remarks>
    /// Отдельно от <see cref="GetAllCharacterInfos"/>: спискам не нужны ни поля, ни финансы, ни
    /// комментарии, а агрегат тянет их на каждого персонажа. Фильтрация — на стороне вызывающего,
    /// доменными правилами: отдельного SQL-предиката «доступен для заявки» тут сознательно нет,
    /// иначе он разъедется с правилами (так уже было, см. issue #4766).
    /// </remarks>
    Task<IReadOnlyCollection<CharacterListEntry>> GetCharactersForList(
        ProjectIdentification projectId,
        CharacterStatusSpec spec = CharacterStatusSpec.Any);

    /// <summary>
    /// Персонажи для директив в тексте вводных — одним запросом: перечисленные по id (любые, в том
    /// числе удалённые) и активные персонажи, лежащие непосредственно в любой из групп
    /// <paramref name="activeInGroupIds"/>. Раскрытие дерева групп — на стороне вызывающего.
    /// </summary>
    /// <remarks>
    /// Лёгкая проекция без агрегата: директивам нужны только имя, тип, группы и контакты игрока
    /// утверждённой заявки (#6351).
    /// </remarks>
    Task<IReadOnlyCollection<CharacterLinkEntry>> GetCharactersForLinks(
        ProjectIdentification projectId,
        IReadOnlyCollection<CharacterIdentification> characterIds,
        IReadOnlyCollection<CharacterGroupIdentification> activeInGroupIds);

    /// <summary>
    /// Последнее изменение (UTC) среди персонажей проекта, <c>null</c> — если таких нет. Одно
    /// значение из БД, без загрузки агрегатов: например, чтобы учесть удалённых персонажей
    /// в отметке изменения расписания — удаление тоже ставит отметку.
    /// </summary>
    Task<DateTime?> GetLastUpdatedAt(ProjectIdentification projectId, CharacterStatusSpec spec);
}
