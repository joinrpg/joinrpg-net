using JoinRpg.Data.Interfaces.Characters;
using JoinRpg.DataModel;
using JoinRpg.Domain.CharacterFields;
using JoinRpg.DomainTypes.Characters;

namespace JoinRpg.Services.Impl.Characters;

/// <summary>
/// База контекста доменной операции над персонажем: согласованное время операции, текущий
/// пользователь и снимок метаданных проекта.
/// </summary>
internal abstract record CharacterOperationContext(
    ProjectInfo ProjectInfo,
    DateTime Now,
    ICurrentUserAccessor CurrentUser,
    FieldSaveHelper FieldSaveHelper)
{
    /// <summary>
    /// Операция решила, что менять нечего: сервис не будет ни сохранять, ни рассылать.
    /// </summary>
    internal bool IsNoOp { get; private set; }

    /// <summary>
    /// Объявляет операцию холостой: сервис пропустит <c>SaveChanges</c>. Нужно там, где так вело
    /// себя и до миграции — например, назначение ответственным того же мастера, который и так
    /// ответственный: лишнее сохранение породило бы лишний комментарий и уведомление.
    /// </summary>
    /// <remarks>
    /// Вызывать <b>до</b> любой мутации: изменения, сделанные до вызова, молча не сохранятся.
    /// </remarks>
    public void NothingChanged() => IsNoOp = true;

    /// <summary>
    /// Сохраняет значения полей персонажа. Отметку полей использованными сохранение не ставит — это
    /// метаданные проекта, их до входа в операцию отмечает
    /// <see cref="IFieldSetupService.MarkFieldsUsedIfNotUsedYet"/>.
    /// </summary>
    /// <param name="character">Персонаж, чьи поля сохраняются.</param>
    /// <param name="fieldsToSet">
    /// Дельта, а не полный слой. Пустой слой не означает «ничего не делать»: пересохранение пустым
    /// слоем нужно ради побочных эффектов — генерации значений по умолчанию, переноса значений
    /// заявка→персонаж и пересчёта спецгрупп.
    /// </param>
    /// <param name="regularGroupIds">
    /// Обычные группы, в которых персонаж должен оказаться по итогам операции — уже проверенные
    /// (<see cref="ProjectGroupTree.ValidateGroupListForCharacter"/>). <c>null</c> — операция группы
    /// не меняет. Спецгруппы сюда не передаются: их пересчитывает само сохранение по значениям полей.
    /// </param>
    /// <param name="mode">Режим сохранения; задают его только восстановление (DRP, #5529) и копирование проекта.</param>
    /// <returns>Изменившиеся поля.</returns>
    protected IReadOnlyCollection<FieldWithPreviousAndNewValue> SaveFieldsCore(
        Character character,
        FieldLayerContainer fieldsToSet,
        IReadOnlyCollection<CharacterGroupIdentification>? regularGroupIds = null,
        FieldSaveMode mode = FieldSaveMode.Normal)
        => FieldSaveHelper.SaveCharacterFields(CurrentUser.UserId, character, fieldsToSet, ProjectInfo, regularGroupIds, mode);

    /// <summary>
    /// То же, но через заявку: персонаж берётся из неё, а выбор стратегии в
    /// <see cref="JoinRpg.Domain.CharacterFields.FieldSaveHelper"/> зависит от того, утверждена ли заявка.
    /// </summary>
    /// <param name="claim">Заявка, через которую сохраняются поля.</param>
    /// <param name="fieldsToSet">
    /// Дельта, а не полный слой. Пустой слой не означает «ничего не делать»: пересохранение пустым
    /// слоем нужно ради побочных эффектов — генерации значений по умолчанию, переноса значений
    /// заявка→персонаж и пересчёта спецгрупп.
    /// </param>
    /// <param name="mode">Режим сохранения; задаёт его только восстановление (DRP, #5529).</param>
    /// <returns>Изменившиеся поля.</returns>
    protected IReadOnlyCollection<FieldWithPreviousAndNewValue> SaveFieldsCore(
        Claim claim,
        FieldLayerContainer fieldsToSet,
        FieldSaveMode mode = FieldSaveMode.Normal)
        => FieldSaveHelper.SaveCharacterFields(CurrentUser.UserId, claim, fieldsToSet, ProjectInfo, mode);
}

/// <summary>
/// Контекст изменения существующего персонажа. Негенерик — чтобы приватные хелперы сервисов
/// принимали его без параметра типа (как <c>ProjectMutationContext</c>, ADR009).
/// </summary>
/// <param name="Character">Трекаемая EF-сущность персонажа; её и нужно мутировать.</param>
/// <param name="CharacterInfo">Доменный снимок персонажа строго ДО изменения.</param>
/// <param name="Scope">Что операции разрешено делать с БД: добавить, удалить, догрузить соседей.</param>
internal abstract record CharacterMutationContext(
    Character Character,
    CharacterInfo CharacterInfo,
    ProjectInfo ProjectInfo,
    DateTime Now,
    ICurrentUserAccessor CurrentUser,
    IAggregateMutationScope Scope,
    FieldSaveHelper FieldSaveHelper)
    : CharacterOperationContext(ProjectInfo, Now, CurrentUser, FieldSaveHelper)
{
    /// <summary>Добавляет сущность в тот же <c>DbContext</c>, через который идёт сохранение.</summary>
    public void AddEntity(object entity) => Scope.Add(entity);

    /// <summary>Окончательно удаляет сущность из того же <c>DbContext</c>.</summary>
    public void RemoveEntity(object entity) => Scope.Remove(entity);

    /// <inheritdoc cref="CharacterOperationContext.SaveFieldsCore(Character, FieldLayerContainer, IReadOnlyCollection{CharacterGroupIdentification}, FieldSaveMode)" path="/summary|/param[@name!='mode']|/returns"/>
    public IReadOnlyCollection<FieldWithPreviousAndNewValue> SaveFields(
        FieldLayerContainer fieldsToSet,
        IReadOnlyCollection<CharacterGroupIdentification>? regularGroupIds = null)
        => SaveFieldsCore(Character, fieldsToSet, regularGroupIds);

    /// <summary>
    /// То же, но в режиме восстановления (<see cref="FieldSaveMode.Restore"/>, DRP, #5529): значения
    /// записываются как были — без проверки обязательности и без значений по умолчанию. Права на поле и
    /// проверка значений остаются.
    /// </summary>
    /// <inheritdoc cref="CharacterOperationContext.SaveFieldsCore(Character, FieldLayerContainer, IReadOnlyCollection{CharacterGroupIdentification}, FieldSaveMode)" path="/param[@name='fieldsToSet']|/param[@name='regularGroupIds']|/returns"/>
    public IReadOnlyCollection<FieldWithPreviousAndNewValue> SaveRestoredFields(
        FieldLayerContainer fieldsToSet,
        IReadOnlyCollection<CharacterGroupIdentification>? regularGroupIds = null)
        => SaveFieldsCore(Character, fieldsToSet, regularGroupIds, FieldSaveMode.Restore);
}

/// <summary>
/// Контекст изменения персонажа с типизированными аргументами операции (<see cref="Request"/>).
/// </summary>
internal sealed record CharacterMutationContext<TArgs>(
    Character Character,
    CharacterInfo CharacterInfo,
    ProjectInfo ProjectInfo,
    DateTime Now,
    ICurrentUserAccessor CurrentUser,
    IAggregateMutationScope Scope,
    FieldSaveHelper FieldSaveHelper,
    TArgs Request)
    : CharacterMutationContext(Character, CharacterInfo, ProjectInfo, Now, CurrentUser, Scope, FieldSaveHelper);

/// <summary>
/// Контекст создания персонажа: самого персонажа ещё нет, фабрика строит сущность с нуля.
/// </summary>
/// <param name="Project">Трекаемая EF-сущность проекта, в который добавляется персонаж.</param>
internal abstract record CharacterCreationContext(
    Project Project,
    ProjectInfo ProjectInfo,
    DateTime Now,
    ICurrentUserAccessor CurrentUser,
    FieldSaveHelper FieldSaveHelper)
    : CharacterOperationContext(ProjectInfo, Now, CurrentUser, FieldSaveHelper)
{
    /// <inheritdoc cref="CharacterOperationContext.SaveFieldsCore(Character, FieldLayerContainer, IReadOnlyCollection{CharacterGroupIdentification}, FieldSaveMode)"/>
    public IReadOnlyCollection<FieldWithPreviousAndNewValue> SaveFields(
        Character character,
        FieldLayerContainer fieldsToSet,
        IReadOnlyCollection<CharacterGroupIdentification>? regularGroupIds = null,
        FieldSaveMode mode = FieldSaveMode.Normal)
        => SaveFieldsCore(character, fieldsToSet, regularGroupIds, mode);
}

/// <summary>
/// Контекст создания персонажа с типизированными аргументами операции (<see cref="Request"/>).
/// </summary>
internal sealed record CharacterCreationContext<TArgs>(
    Project Project,
    ProjectInfo ProjectInfo,
    DateTime Now,
    ICurrentUserAccessor CurrentUser,
    FieldSaveHelper FieldSaveHelper,
    TArgs Request)
    : CharacterCreationContext(Project, ProjectInfo, Now, CurrentUser, FieldSaveHelper);
