using JoinRpg.DataModel;
using JoinRpg.Domain;
using JoinRpg.Domain.Schedules;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Interfaces;

namespace JoinRpg.Services.Impl.Projects.Metadata;

internal class FieldSetupServiceImpl(
    IProjectPropsService projectPropsService)
    : IFieldSetupService
{
    public async Task<ProjectFieldIdentification> AddField(CreateFieldRequest request)
    {
        var field = await projectPropsService.ChangeProjectProperties(
            request.ProjectId,
            Permission.CanChangeFields,
            ProjectActiveRequirement.AllowBlocked, // поля заводят заново при восстановлении (ADR023)
            request,
            ctx =>
            {
                // Специальных полей расписания (время, место, ведущий) в проекте не больше
                // одного каждого типа
                if (ctx.Request.FieldType.IsScheduleField()
                    && ctx.Project.GetScheduleFieldOrDefault(ctx.Request.FieldType) is not null)
                {
                    throw new JoinFieldScheduleShouldBeUniqueException(ctx.Project);
                }

                CreateDraftFieldInfo(ctx, ctx.Request).EnsureSettingsValid();

                var field = new ProjectField
                {
                    ProjectId = ctx.Request.ProjectId,
                    Project = ctx.Project,
                    FieldType = ctx.Request.FieldType,
                    FieldBoundTo = ctx.Request.FieldBoundTo,
                    // Значения таких полей генерирует само сохранение (IFieldDefaultValueGenerator),
                    // их нет во входном слое, и MarkFieldsUsedIfNotUsedYet их не увидит. Поэтому
                    // поле использовано с момента создания. Тип поля после создания не меняется.
                    WasEverUsed = HasGeneratedValues(ctx.Request.FieldType),
                };
                ctx.MarkCreatedNow(field);

                SetFieldPropertiesFromRequest(ctx, ctx.Request, field);

                ctx.Project.ProjectFields.Add(field);

                SetScheduleStatusBasedOnFields(ctx.Project);

                return field;
            });

        // ProjectFieldId генерируется БД при SaveChanges — читаем уже после возврата из сервиса.
        return field.GetId();
    }

    /// <summary>
    /// Типы полей, значения которых проставляет <c>FieldDefaultValueGenerator</c>. Поле имени тоже
    /// генерируется, но это не тип, а выбор в настройках — его отмечает <see cref="SetFieldSettingsAsync"/>.
    /// </summary>
    private static bool HasGeneratedValues(ProjectFieldType fieldType)
        => fieldType is ProjectFieldType.PinCode or ProjectFieldType.ScheduleAuthorField;

    /// <summary>
    /// Черновик доменного поля из запроса на создание: перекрёстные правила
    /// (<see cref="FieldSettingsRules"/>) проверяют <see cref="ProjectFieldInfo"/>, а поля ещё нет —
    /// проверяем черновик до того, как заводить сущность.
    /// </summary>
    /// <remarks>
    /// Идентификатор ненастоящий (0): настоящий выдаст БД при сохранении. Поэтому черновик не
    /// годится ни для чего, кроме проверки настроек: ни поле-имя, ни поле-описание он не опознает,
    /// а искать его в <see cref="ProjectInfo"/> бессмысленно. Значений у нового поля нет.
    /// </remarks>
    private static ProjectFieldInfo CreateDraftFieldInfo(ProjectMutationContext ctx, CreateFieldRequest request)
    {
        var now = ctx.Now.UtcDateTime;
        return new ProjectFieldInfo(
            new ProjectFieldIdentification(request.ProjectId, 0),
            request.Name,
            request.FieldType,
            request.FieldBoundTo,
            Variants: [],
            Ordering: "",
            request.Price,
            request.EditAccess,
            request.MandatoryStatus,
            request.ValidForNpc,
            IsActive: true,
            request.ShowForGroups,
            new MarkdownString(request.FieldHint),
            new MarkdownString(request.MasterFieldHint),
            request.IncludeInPrint,
            ctx.ProjectInfo.ProjectFieldSettings,
            request.ProgrammaticValue,
            request.Visibility,
            SpecialGroupId: null,
            WasEverUsed: HasGeneratedValues(request.FieldType),
            ctx.ProjectInfo.TimeZone,
            // Правилам отметки не нужны; автора не берём — ToUserInfoHeader требует claims имени
            new CreateUpdateMarksInfo(now, null, now, null));
    }

    public async Task UpdateFieldParams(UpdateFieldRequest request)
    {
        await projectPropsService.ChangeProjectProperties(
            request.ProjectId,
            Permission.CanChangeFields,
            ProjectActiveRequirement.AllowBlocked, // поля заводят заново при восстановлении (ADR023)
            request,
            ctx =>
            {
                var field = GetField(ctx.Project, ctx.Request.ProjectFieldId.ProjectFieldId);

                if (field.IsName() && field.IsPublic && ctx.Request.Visibility != ProjectFieldVisibility.Public)
                {
                    // Снять публичность с поля-имени нельзя (#965). Проверка только на снятие:
                    // непубличные поля-имена из старых проектов должны остаться редактируемыми.
                    throw new JoinRpgNameFieldShouldBePublicException(field);
                }

                // Проверяем поле таким, каким оно станет, — до изменения сущности. Значения поля в запросе
                // не меняются, поэтому правило о взносе видит цены уже заведённых значений.
                var request = ctx.Request;
                (ctx.ProjectInfo.GetFieldById(request.ProjectFieldId) with
                {
                    Name = request.Name,
                    Description = new MarkdownString(request.FieldHint),
                    MasterDescription = new MarkdownString(request.MasterFieldHint),
                    EditAccess = request.EditAccess,
                    ProjectFieldVisibility = request.Visibility,
                    MandatoryStatus = request.MandatoryStatus,
                    GroupsAvailableForIds = request.ShowForGroups,
                    ValidForNpc = request.ValidForNpc,
                    IncludeInPrint = request.IncludeInPrint,
                    Price = request.Price,
                    ProgrammaticValue = request.ProgrammaticValue,
                }).EnsureSettingsValid();

                // Игрок получает или теряет право менять поле — варианты приводим в соответствие.
                // Переключение между Player и PlayerAfterApproval варианты не трогает.
                var canPlayerEdit = request.EditAccess.CanPlayerEdit();
                if (field.EditAccess.CanPlayerEdit() != canPlayerEdit)
                {
                    foreach (var variant in field.DropdownValues)
                    {
                        variant.PlayerSelectable = canPlayerEdit;
                    }
                }

                SetFieldPropertiesFromRequest(ctx, ctx.Request, field);
                ctx.MarkChanged(field);
            });
    }

    public async Task DeleteField(int projectId, int projectFieldId)
    {
        await projectPropsService.ChangeProjectProperties(
            new ProjectIdentification(projectId),
            Permission.CanChangeFields,
            ProjectActiveRequirement.AllowBlocked, // поля заводят заново при восстановлении (ADR023)
            projectFieldId,
            ctx =>
            {
                var field = GetField(ctx.Project, ctx.Request);

                if (field.IsName())
                {
                    throw new JoinRpgNameFieldDeleteException(field);
                }

                if (field.IsDescription())
                {
                    ctx.Project.Details.CharacterDescription = null;
                }

                foreach (var fieldValueVariant in field.DropdownValues.ToArray()) //Required, cause we modify fields inside.
                {
                    DeleteFieldVariantValueImpl(ctx, fieldValueVariant);
                }

                // Поле из сетки ролей окончательно не удаляем: сетка показывает его, пока его не уберут из
                // настроек (#6407). Сетки, сохранённые до этого правила, ещё не пометили поле использованным.
                if (ctx.Project.ProjectRolesLists.Any(l => l.FieldIds.Contains(field.ProjectFieldId)))
                {
                    field.WasEverUsed = true;
                }

                // Использованное поле не удаляется, а выключается — отметка показывает когда и кем
                ctx.MarkChanged(field);

                var characterGroup = field.CharacterGroup; // SmartDelete will nullify all depend properties
                if (ctx.SmartDelete(field))
                {
                    _ = ctx.SmartDelete(characterGroup);
                }
                else if (characterGroup != null)
                {
                    characterGroup.IsActive = false;
                }

                SetScheduleStatusBasedOnFields(ctx.Project);
            });
    }

    public async Task<ProjectFieldVariantIdentification> CreateFieldValueVariant(CreateFieldValueVariantRequest request)
    {
        var variant = await projectPropsService.ChangeProjectProperties(
            request.ProjectFieldId.ProjectId,
            Permission.CanChangeFields,
            ProjectActiveRequirement.AllowBlocked, // поля заводят заново при восстановлении (ADR023)
            request,
            ctx =>
            {
                var field = GetField(ctx.Project, ctx.Request.ProjectFieldId.ProjectFieldId);
                return CreateFieldValueVariantImpl(ctx, ctx.Request, field);
            });

        return new ProjectFieldVariantIdentification(request.ProjectFieldId, variant.ProjectFieldDropdownValueId);
    }

    public async Task UpdateFieldValueVariant(UpdateFieldValueVariantRequest request)
    {
        await projectPropsService.ChangeProjectProperties(
            request.ProjectFieldId.ProjectId,
            Permission.CanChangeFields,
            ProjectActiveRequirement.AllowBlocked, // поля заводят заново при восстановлении (ADR023)
            request,
            ctx =>
            {
                var variant = GetFieldValue(ctx.Project, ctx.Request.ProjectFieldId.ProjectFieldId, ctx.Request.ProjectFieldDropdownValueId);
                SetFieldVariantPropsFromRequest(ctx, ctx.Request, variant);
            });
    }

    public async Task<ProjectFieldDropdownValue> DeleteFieldValueVariant(int projectId, int projectFieldId, int valueId)
    {
        return await projectPropsService.ChangeProjectProperties(
            new ProjectIdentification(projectId),
            Permission.CanChangeFields,
            ProjectActiveRequirement.AllowBlocked, // поля заводят заново при восстановлении (ADR023)
            (projectFieldId, valueId),
            ctx =>
            {
                var field = GetField(ctx.Project, ctx.Request.projectFieldId);
                var value = field.DropdownValues.Single(v => v.ProjectFieldDropdownValueId == ctx.Request.valueId);
                DeleteFieldVariantValueImpl(ctx, value);
                ctx.MarkChanged(field);
                return value;
            });
    }

    public async Task<int> DeleteUnusedFieldValueVariants(ProjectFieldIdentification projectFieldId)
    {
        return await projectPropsService.ChangeProjectProperties(
            projectFieldId.ProjectId,
            Permission.CanChangeFields,
            ProjectActiveRequirement.AllowBlocked, // поля заводят заново при восстановлении (ADR023)
            projectFieldId.ProjectFieldId,
            ctx =>
            {
                // Копия обязательна: EF при удалении сразу вычищает сущность из DropdownValues.
                var field = GetField(ctx.Project, ctx.Request);
                var unused = field.DropdownValues
                    .Where(v => v.IsActive && !v.WasEverUsed)
                    .ToList();
                foreach (var value in unused)
                {
                    DeleteFieldVariantValueImpl(ctx, value);
                }
                if (unused.Count > 0)
                {
                    ctx.MarkChanged(field);
                }
                return unused.Count;
            });
    }

    public async Task MarkFieldsUsedIfNotUsedYet(FieldLayerContainer fields)
    {
        var filled = fields.LayerData.Values.Where(f => f.HasEditableValue).ToList();

        if (filled.All(f => f.Field.WasEverUsed && f.GetDropdownValues().All(v => v.WasEverUsed)))
        {
            return;
        }

        var usage = new FieldsUsage(
            [.. filled.Select(f => f.Field.Id)],
            [.. filled.SelectMany(f => f.GetDropdownValues()).Select(v => v.Id)]);

        await projectPropsService.ChangeProjectProperties(
            fields.ProjectInfo.ProjectId,
            requiredPermission: null,
            // значения полей пишет восстановление из выгрузки (ADR023, DRP #5529); обычные сохранения
            // в заблокированном проекте всё равно отказывают — их операции требуют MustBeActive
            ProjectActiveRequirement.AllowBlocked,
            usage,
            ctx =>
            {
                foreach (var fieldId in ctx.Request.Fields)
                {
                    GetField(ctx.Project, fieldId.ProjectFieldId).WasEverUsed = true;
                }

                foreach (var variantId in ctx.Request.Variants)
                {
                    GetFieldValue(ctx.Project, variantId.FieldId.ProjectFieldId, variantId.ProjectFieldVariantId).WasEverUsed = true;
                }
            });
    }

    /// <summary>Аргументы отметки использованных полей; <see cref="ToString"/> — ради лога.</summary>
    private record FieldsUsage(
        IReadOnlyCollection<ProjectFieldIdentification> Fields,
        IReadOnlyCollection<ProjectFieldVariantIdentification> Variants)
    {
        public override string ToString() => $"поля [{string.Join(", ", Fields)}], значения [{string.Join(", ", Variants)}]";
    }

    public async Task MoveField(int projectId, int projectcharacterfieldid, short direction)
    {
        await projectPropsService.ChangeProjectProperties(
            new ProjectIdentification(projectId),
            Permission.CanChangeFields,
            ProjectActiveRequirement.AllowBlocked, // поля заводят заново при восстановлении (ADR023)
            (projectcharacterfieldid, direction),
            ctx =>
            {
                var field = GetField(ctx.Project, ctx.Request.projectcharacterfieldid);
                ctx.Project.Details.FieldsOrdering
                    = ctx.Project.GetFieldsContainer().Move(field, ctx.Request.direction).GetStoredOrder();

                if (field.CharacterGroup != null)
                {
                    var rootGroup = ctx.Project.RootGroup;
                    rootGroup.ChildGroupsOrdering = rootGroup.GetCharacterGroupsContainer()
                        .Move(field.CharacterGroup, ctx.Request.direction).GetStoredOrder();
                }
            });
    }

    public async Task<IReadOnlyList<ProjectFieldVariantIdentification>> MoveFieldVariantAfter(ProjectFieldVariantIdentification variantId, ProjectFieldVariantIdentification? afterVariantId)
    {
        return await projectPropsService.ChangeProjectProperties(
            variantId.FieldId.ProjectId,
            Permission.CanChangeFields,
            ProjectActiveRequirement.AllowBlocked, // поля заводят заново при восстановлении (ADR023)
            (variantId, afterVariantId),
            ctx =>
            {
                var field = GetField(ctx.Project, ctx.Request.variantId.FieldId.ProjectFieldId);
                var variant = field.DropdownValues.Single(v => v.ProjectFieldDropdownValueId == ctx.Request.variantId.ProjectFieldVariantId);
                var afterVariant = ctx.Request.afterVariantId == null
                    ? null
                    : field.DropdownValues.Single(v => v.ProjectFieldDropdownValueId == ctx.Request.afterVariantId.ProjectFieldVariantId);

                var container = field.GetFieldValuesContainer().MoveAfter(variant, afterVariant);
                field.ValuesOrdering = container.GetStoredOrder();
                ctx.MarkChanged(field);

                if (field.CharacterGroup != null && variant.CharacterGroup != null)
                {
                    var afterGroup = afterVariant?.CharacterGroup;
                    field.CharacterGroup.ChildGroupsOrdering = field.CharacterGroup.GetCharacterGroupsContainer()
                        .MoveAfter(variant.CharacterGroup, afterGroup).GetStoredOrder();
                }

                return container.OrderedItems
                    .Select(v => v.GetId())
                    .ToList();
            });
    }

    public async Task CreateFieldValueVariants(ProjectFieldIdentification projectFieldId, string valuesToAdd)
    {
        await projectPropsService.ChangeProjectProperties(
            projectFieldId.ProjectId,
            Permission.CanChangeFields,
            ProjectActiveRequirement.AllowBlocked, // поля заводят заново при восстановлении (ADR023)
            (projectFieldId, valuesToAdd),
            ctx =>
            {
                var field = GetField(ctx.Project, ctx.Request.projectFieldId.ProjectFieldId);

                foreach (var label in ctx.Request.valuesToAdd.Split('\n').Select(v => v.Trim()).Where(v => !string.IsNullOrEmpty(v)))
                {
                    CreateFieldValueVariantImpl(ctx, new CreateFieldValueVariantRequest(
                            ctx.Request.projectFieldId,
                            label,
                            null,
                            null,
                            null,
                            0,
                            field.EditAccess.CanPlayerEdit(),
                            timeSlotOptions: null),
                        field);
                }
            });
    }

    public async Task CreateTimeSlotVariants(CreateTimeSlotVariantsRequest request)
    {
        await projectPropsService.ChangeProjectProperties(
            request.ProjectFieldId.ProjectId,
            Permission.CanChangeFields,
            ProjectActiveRequirement.AllowBlocked, // поля заводят заново при восстановлении (ADR023)
            request,
            ctx =>
            {
                var field = GetField(ctx.Project, ctx.Request.ProjectFieldId.ProjectFieldId);
                if (!field.IsTimeSlot())
                {
                    throw new ArgumentException("Поле не является таймслотом", nameof(request)); // TODO[Localize]
                }

                var slots = TimeSlotBatch.Generate(
                    ctx.Request.Prefix,
                    ctx.Request.Date,
                    ctx.Request.StartTime,
                    ctx.Request.EndTime,
                    ctx.Request.TimeSlotInMinutes,
                    ctx.Request.BreakInMinutes);
                if (slots.Count == 0)
                {
                    throw new ArgumentException("В указанный промежуток не помещается ни одного таймслота", nameof(request)); // TODO[Localize]
                }

                foreach (var slot in slots)
                {
                    _ = CreateFieldValueVariantImpl(ctx, new CreateFieldValueVariantRequest(
                            ctx.Request.ProjectFieldId,
                            slot.Label,
                            description: null,
                            masterDescription: null,
                            programmaticValue: null,
                            price: 0,
                            field.EditAccess.CanPlayerEdit(),
                            slot.Options),
                        field);
                }
            });
    }

    public async Task<IReadOnlyList<ProjectFieldIdentification>> MoveFieldAfter(int projectId, int projectFieldId, int? afterFieldId)
    {
        return await projectPropsService.ChangeProjectProperties(
            new ProjectIdentification(projectId),
            Permission.CanChangeFields,
            ProjectActiveRequirement.AllowBlocked, // поля заводят заново при восстановлении (ADR023)
            (projectFieldId, afterFieldId),
            ctx =>
            {
                var field = GetField(ctx.Project, ctx.Request.projectFieldId);
                var afterField = ctx.Request.afterFieldId == null
                    ? null
                    : GetField(ctx.Project, (int)ctx.Request.afterFieldId);

                var container = ctx.Project.GetFieldsContainer().MoveAfter(field, afterField);
                ctx.Project.Details.FieldsOrdering = container.GetStoredOrder();

                if (field.CharacterGroup != null)
                {
                    var rootGroup = ctx.Project.RootGroup;
                    var afterGroup = afterField?.CharacterGroup;
                    rootGroup.ChildGroupsOrdering = rootGroup.GetCharacterGroupsContainer()
                        .MoveAfter(field.CharacterGroup, afterGroup).GetStoredOrder();
                }

                var pid = new ProjectIdentification(ctx.Project.ProjectId);
                return container.OrderedItems
                    .Select(f => f.GetId())
                    .ToList();
            });
    }

    public async Task SetFieldSettingsAsync(FieldSettingsRequest request)
    {
        await projectPropsService.ChangeProjectProperties(
            request.ProjectId,
            Permission.CanChangeFields,
            ProjectActiveRequirement.AllowBlocked, // поля заводят заново при восстановлении (ADR023)
            request,
            ctx =>
            {
                var nameField = ctx.Project.ProjectFields.SingleOrDefault(e => e.ProjectFieldId == ctx.Request.NameField?.ProjectFieldId);
                if (nameField is not null
                    && !nameField.IsPublic
                    && !ReferenceEquals(ctx.Project.Details.CharacterNameField, nameField))
                {
                    // Имя персонажа показывается всем посетителям (поиск, сетки ролей, расписание),
                    // поэтому поле-имя обязано быть публичным (#965). Отказ только при смене привязки:
                    // сохранение настроек в старом проекте с непубличным полем-именем не должно
                    // падать, пока мастер его не трогает.
                    throw new JoinRpgNameFieldShouldBePublicException(nameField);
                }
                if (nameField is not null)
                {
                    ctx.ProjectInfo.GetFieldById(nameField.GetId()).EnsureCanBeNameField();
                }

                ctx.Project.Details.CharacterNameField = nameField;
                if (nameField is not null)
                {
                    // Значение поля имени генерирует само сохранение (из CharacterName), мимо
                    // MarkFieldsUsedIfNotUsedYet, — поэтому поле использовано с момента выбора.
                    nameField.WasEverUsed = true;
                }
                ctx.Project.Details.CharacterDescription = ctx.Project.ProjectFields.SingleOrDefault(e => e.ProjectFieldId == ctx.Request.DescriptionField?.ProjectFieldId);
            });
    }

    public async Task SortFieldVariants(int projectId, int projectFieldId)
    {
        await projectPropsService.ChangeProjectProperties(
            new ProjectIdentification(projectId),
            Permission.CanChangeFields,
            ProjectActiveRequirement.AllowBlocked, // поля заводят заново при восстановлении (ADR023)
            projectFieldId,
            ctx =>
            {
                var field = GetField(ctx.Project, ctx.Request);
                SortVariants(field, x => x.Label);
                ctx.MarkChanged(field);
            });
    }

    public async Task SortTimeSlotVariantsByStartTime(ProjectFieldIdentification projectFieldId)
    {
        await projectPropsService.ChangeProjectProperties(
            projectFieldId.ProjectId,
            Permission.CanChangeFields,
            ProjectActiveRequirement.AllowBlocked, // поля заводят заново при восстановлении (ADR023)
            projectFieldId,
            ctx =>
            {
                var field = GetField(ctx.Project, ctx.Request.ProjectFieldId);
                if (!field.IsTimeSlot())
                {
                    throw new ArgumentException("Поле не является таймслотом", nameof(projectFieldId)); // TODO[Localize]
                }

                // Варианты без разбираемого времени — в конец; одинаковое начало (параллельные слоты) — по названию,
                // иначе порядок не определён: сортировка в контейнере нестабильная
                SortVariants(field, x => TimeSlotOptions.TryFromJson(x.ProgrammaticValue) is { } options
                    ? (false, options.LocalStartTime, x.Label)
                    : (true, DateTime.MinValue, x.Label));
                ctx.MarkChanged(field);
            });
    }

    /// <summary>
    /// Сортирует варианты поля, а спецгруппы вариантов выстраивает в том же порядке
    /// </summary>
    private static void SortVariants<TKey>(ProjectField field, Func<ProjectFieldDropdownValue, TKey> key)
        where TKey : IComparable<TKey>
    {
        var container = field.GetFieldValuesContainer();
        container.SortBy(key);
        field.ValuesOrdering = container.GetStoredOrder();

        if (field.CharacterGroup != null)
        {
            var variantIndex = container.OrderedItems
                .Select((variant, index) => (variant.CharacterGroup, index))
                .Where(x => x.CharacterGroup is not null)
                .ToDictionary(x => x.CharacterGroup!.CharacterGroupId, x => x.index);
            var groupContainer = field.CharacterGroup.GetCharacterGroupsContainer();
            groupContainer.SortBy(g => variantIndex.GetValueOrDefault(g.CharacterGroupId, int.MaxValue));
            field.CharacterGroup.ChildGroupsOrdering = groupContainer.GetStoredOrder();
        }
    }

    private static ProjectField GetField(Project project, int projectFieldId)
        => project.ProjectFields.Single(f => f.ProjectFieldId == projectFieldId);

    private static ProjectFieldDropdownValue GetFieldValue(Project project, int projectFieldId, int valueId)
        => GetField(project, projectFieldId).DropdownValues.Single(v => v.ProjectFieldDropdownValueId == valueId);

    private static void DeleteFieldVariantValueImpl(ProjectMutationContext ctx, ProjectFieldDropdownValue value)
    {
        var characterGroup = value.CharacterGroup; // SmartDelete will nullify all depend properties
        if (ctx.SmartDelete(value))
        {
            _ = ctx.SmartDelete(characterGroup);
        }
        else
        {
            if (characterGroup != null)
            {
                characterGroup.IsActive = false;
            }
        }
    }


    private static void SetScheduleStatusBasedOnFields(Project project)
    {
        project.Details.ScheduleEnabled =
            project.GetTimeSlotFieldOrDefault() is not null && project.GetRoomFieldOrDefault() is not null;
    }

    private static void SetFieldPropertiesFromRequest(ProjectMutationContext ctx, FieldRequestBase request, ProjectField field)
    {
        field.IsActive = true;

        field.FieldName = ServiceValidation.Required(request.Name);
        field.Description = new MarkdownDbValue(request.FieldHint);
        field.MasterDescription = new MarkdownDbValue(request.MasterFieldHint);
        field.EditAccess = request.EditAccess;
        field.CanPlayerView = request.Visibility.CanPlayerView();
        field.ValidForNpc = request.ValidForNpc;
        field.IsPublic = request.Visibility.IsPublic();
        field.MandatoryStatus = request.MandatoryStatus;
        field.AvailableForCharacterGroupIds =
            ctx.ProjectInfo.GroupTree.ValidateCharacterGroupList(request.ShowForGroups).ToIntArray();
        field.IncludeInPrint = request.IncludeInPrint;
        field.Price = request.Price;
        field.ProgrammaticValue = request.ProgrammaticValue;

        CreateOrUpdateSpecialGroup(ctx, field);
    }

    private static void SetFieldVariantPropsFromRequest(ProjectMutationContext ctx, FieldValueVariantRequestBase request,
    ProjectFieldDropdownValue variant)
    {
        variant.Description = new MarkdownDbValue(request.Description);
        variant.Label = request.Label;
        variant.IsActive = true;
        variant.MasterDescription = new MarkdownDbValue(request.MasterDescription);

        variant.Price = request.Price;
        variant.PlayerSelectable = request.PlayerSelectable;
        if (variant.ProjectField.IsTimeSlot())
        {
            SetTimeSlotOptions(variant, request.TimeSlotOptions);
        }

        else
        {
            variant.ProgrammaticValue = request.ProgrammaticValue;
        }


        CreateOrUpdateSpecialGroup(ctx, variant);

        // Своих отметок у вариантов нет: правка варианта — правка поля
        ctx.MarkChanged(variant.ProjectField);
    }

    private static void SetTimeSlotOptions(ProjectFieldDropdownValue self, TimeSlotOptions? timeSlotOptions)
    {
        if (timeSlotOptions?.IsValid == false)
        {
            throw new ArgumentException("Начало таймслота должно быть с 2000 по 2099 год, а длина — больше нуля", nameof(timeSlotOptions)); // TODO[Localize]
        }

        self.ProgrammaticValue = timeSlotOptions?.ToJson();
    }

    private static ProjectFieldDropdownValue CreateFieldValueVariantImpl(ProjectMutationContext ctx, CreateFieldValueVariantRequest request, ProjectField field)
    {
        if (!field.HasValueList())
        {
            throw new FieldHasNoValueListException(field);
        }

        var fieldVariant = new ProjectFieldDropdownValue()
        {
            WasEverUsed = false,
            ProjectId = field.ProjectId,
            ProjectFieldId = field.ProjectFieldId,
            Project = field.Project,
            ProjectField = field,
        };

        SetFieldVariantPropsFromRequest(ctx, request, fieldVariant);

        field.DropdownValues.Add(fieldVariant);
        return fieldVariant;
    }


    private static void CreateOrUpdateSpecialGroup(ProjectMutationContext ctx, ProjectFieldDropdownValue fieldValue)
    {
        var field = fieldValue.ProjectField;
        if (!field.HasSpecialGroup())
        {
            return;
        }
        CreateOrUpdateSpecialGroup(ctx, field);

        if (fieldValue.CharacterGroup == null)
        {
            fieldValue.CharacterGroup = new CharacterGroup()
            {
                ParentCharacterGroupIds = [field.CharacterGroup!.CharacterGroupId], // CreateOrUpdateSpecialGroup (field) ensures this
                ProjectId = fieldValue.ProjectId,
                IsRoot = false,
                IsSpecial = true,
                ResponsibleMasterUserId = null,
            };
            ctx.MarkCreatedNow(fieldValue.CharacterGroup);
        }
        UpdateSpecialGroupProperties(ctx, fieldValue, fieldValue.CharacterGroup);
    }

    // Character group i bound into fieldValue here, but it passed implicitly for removing null warning
    private static void UpdateSpecialGroupProperties(ProjectMutationContext ctx, ProjectFieldDropdownValue fieldValue, CharacterGroup characterGroup)
    {
        var field = fieldValue.ProjectField;
        var specialGroupName = fieldValue.GetSpecialGroupName();

        if (characterGroup.IsPublic != field.IsPublic ||
            characterGroup.IsActive != fieldValue.IsActive ||
            characterGroup.Description != fieldValue.Description ||
            characterGroup.CharacterGroupName != specialGroupName)
        {
            characterGroup.IsPublic = field.IsPublic;
            characterGroup.IsActive = fieldValue.IsActive;
            characterGroup.Description = fieldValue.Description;
            characterGroup.CharacterGroupName = specialGroupName;
            ctx.MarkChanged(characterGroup);
        }
    }

    private static void CreateOrUpdateSpecialGroup(ProjectMutationContext ctx, ProjectField field)
    {
        if (!field.HasSpecialGroup())
        {
            return;
        }

        if (field.CharacterGroup == null)
        {
            field.CharacterGroup = new CharacterGroup()
            {
                CharacterGroupId = -field.ProjectFieldId, // We will need this if create both field and variant special group at once.
                ParentCharacterGroupIds = [field.Project.RootGroup.CharacterGroupId],
                ProjectId = field.ProjectId,
                IsRoot = false,
                IsSpecial = true,
                ResponsibleMasterUserId = null,
            };
            ctx.MarkCreatedNow(field.CharacterGroup);
        }

        foreach (var fieldValue in field.DropdownValues)
        {
            if (fieldValue.CharacterGroup == null)
            {
                continue; //We can't convert to LINQ because of RSRP-457084
            }

            UpdateSpecialGroupProperties(ctx, fieldValue, fieldValue.CharacterGroup);
        }

        UpdateSpecialGroupProperties(ctx, field, field.CharacterGroup);
    }

    private static void UpdateSpecialGroupProperties(ProjectMutationContext ctx, ProjectField field, CharacterGroup characterGroup)
    {
        var specialGroupName = field.GetSpecialGroupName();

        if (characterGroup.IsPublic != field.IsPublic || characterGroup.IsActive != field.IsActive ||
            characterGroup.Description != field.Description ||
            characterGroup.CharacterGroupName != specialGroupName)
        {
            characterGroup.IsPublic = field.IsPublic;
            characterGroup.IsActive = field.IsActive;
            characterGroup.Description = field.Description;
            characterGroup.CharacterGroupName = specialGroupName;
            ctx.MarkChanged(characterGroup);
        }
    }
}
