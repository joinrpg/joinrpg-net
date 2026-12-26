using System.Data.Entity.Core.Common.CommandTrees.ExpressionBuilder;
using System.Data.Entity.Validation;
using JoinRpg.Data.Interfaces.ProjectMetadata;
using JoinRpg.DataModel;
using JoinRpg.Domain;
using JoinRpg.Domain.CharacterFields;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Services.Interfaces.Characters;
using JoinRpg.Services.Interfaces.ProjectMetadata;
using JoinRpg.Services.Interfaces.Projects;

namespace JoinRpg.Services.Impl.Projects.Create;

internal class CloneProjectHelper(
    CloneProjectRequest cloneRequest,
    Project project,
    ProjectIdentification projectId,
    ProjectInfo original,
    Project originalEntity,
    IProjectService projectService,
    ICharacterGroupService characterGroupService,
    IFieldSetupService fieldSetupService,
    IProjectMetadataRepository projectMetadataRepository,
    ICharacterService characterService,
    IPlotService plotService,
    IProjectRolesListService projectRolesListService,
    IProjectBadgeTemplateRepository badgeTemplateRepository,
    IProjectBadgeTemplateService badgeTemplateService,
    ILogger logger)
{
    private readonly Dictionary<CharacterIdentification, CharacterIdentification> CharacterMapping = [];
    private List<CharacterIdentification> TryMapOriginalCharacterIds(IEnumerable<int> enumerable) => [.. CharacterIdentification.FromList(enumerable, original.ProjectId).Select(id => CharacterMapping.GetValueOrDefault(id)).WhereNotNull()];

    private readonly Dictionary<CharacterGroupIdentification, CharacterGroupIdentification> GroupMapping = [];
    private readonly Dictionary<CharacterGroupIdentification, CharacterGroupIdentification> SpecialGroupMapping = [];
    private List<CharacterGroupIdentification> TryMapGroups(IEnumerable<CharacterGroupIdentification> originalShowForGroups) => [.. originalShowForGroups.Select(g => GroupMapping.GetValueOrDefault(g)).WhereNotNull()];
    private List<CharacterGroupIdentification> TryMapOriginalGroupIds(IEnumerable<int> intList) => TryMapGroups(CharacterGroupIdentification.FromList(intList, original.ProjectId));

    private readonly Dictionary<ProjectFieldIdentification, ProjectFieldIdentification> FieldMapping = [];

    private readonly Dictionary<ProjectFieldVariantIdentification, ProjectFieldVariantIdentification> VariantMapping = [];

    /// <summary>Маппинг id сеток ролей для вводных-сеток (ADR029). Сетки копируются раньше сюжетов.</summary>
    private readonly Dictionary<ProjectRolesListIdentification, ProjectRolesListIdentification> RolesListMapping = [];

    private ProjectRolesListIdentification? TryMapRolesList(ProjectRolesListIdentification? originalRolesListId)
        => originalRolesListId is { } id ? RolesListMapping.GetValueOrDefault(id) : null;

    private bool everythingFine = true;
    public async Task<bool> Clone()
    {
        await CopyFields();

        // Шаблоны бейджей зависят только от полей — копируются на любом уровне копирования.
        await CopyBadgeTemplates();

        if (cloneRequest.CopySettings >= ProjectCopySettingsDto.SettingsFieldsGroupsAndTemplates)
        {
            await CopyGroups();
            await CopyRolesLists();
        }

        await FixupConditionalFields(); // Это надо делать даже если группы не копируются, чтобы поправить спецгруппы

        if (cloneRequest.CopySettings == ProjectCopySettingsDto.SettingsFieldsGroupsAndTemplates)
        {
            await CopyTemplates();
        }
        else if (cloneRequest.CopySettings >= ProjectCopySettingsDto.SettingsFieldsGroupsAndCharacters)
        {
            await CopyCharacters();
        }

        if (cloneRequest.CopySettings >= ProjectCopySettingsDto.SettingsFieldsGroupsCharactersAndPlot)
        {
            await CopyPlot();
        }

        await projectService.EditProject(
            new EditProjectRequest()
            {
                ProjectAnnounce = originalEntity.Details.ProjectAnnounce?.Contents ?? "",
                ProjectId = projectId,
                ProjectName = cloneRequest.ProjectName,
            });

        await projectService.SetPublishSettings(projectId, ProjectCloneSettings.CloneDisabled, publishEnabled: false);
        await projectService.SetContactSettings(projectId, original.ProfileRequirementSettings);
        await projectService.SetCheckInSettings(projectId, original.ProjectCheckInSettings with { InProgress = false });

        await projectService.SetAccommodationSettings(projectId, original.AccommodationSettings.Enabled, original.AccommodationSettings.PlayerInvitesEnabled);

        await projectService.SetTimeZone(projectId, original.TimeZone);

        await projectService.SetClaimSettings(projectId, original.ClaimSettings with { DefaultTemplate = original.ClaimSettings.DefaultTemplate is not null ? CharacterMapping.GetValueOrDefault(original.ClaimSettings.DefaultTemplate) : null },
            claimApplyRules: originalEntity.Details.ClaimApplyRules?.Contents ?? "");

        return everythingFine;
    }

    private async Task CopyGroups()
    {
        var originalRoot = originalEntity.RootGroup;

        var originalList = originalEntity.CharacterGroups
            .Where(cg => cg.IsActive
                 && !cg.IsSpecial // Спецгруппы уже скопированы, когда мы копировали поля
                 && !cg.IsRoot // Корневую группу копировать не надо, она уже есть
                 )
            .Select(cg => (group: cg, id: new CharacterGroupIdentification(new(originalEntity.ProjectId), cg.CharacterGroupId)))
            .ToList();

        var rootCharacterGroupId = new CharacterGroupIdentification(projectId, project.RootGroup.CharacterGroupId);

        GroupMapping.Add(originalRoot.GetId(), rootCharacterGroupId); // Добавим в меппер ссылку на корень


        // Первый проход — создаем группы
        foreach ((var originalGroup, var originalId) in originalList)
        {
            var groupId =
                await characterGroupService.AddCharacterGroup(
                    projectId,
                    originalGroup.CharacterGroupName,
                    originalGroup.IsPublic,
                    [rootCharacterGroupId], // Пока помещаем в корень
                    originalGroup.Description.Contents ?? "");
            GroupMapping.Add(originalId, groupId);
        }

        // Второй проход. Все группы уже созданы, указываем для них родителей.
        foreach ((var originalGroup, var originalId) in originalList)
        {
            var targetId = GroupMapping[originalId];
            List<CharacterGroupIdentification> parentGroupIds = TryMapOriginalGroupIds(originalGroup.ParentCharacterGroupIds);
            if (parentGroupIds.Count > 0)
            {
                await characterGroupService.EditCharacterGroup(
                targetId,
                originalGroup.CharacterGroupName,
                originalGroup.IsPublic,
                parentGroupIds,
                originalGroup.Description.Contents ?? "");
            }
            else
            {
                // Не смогли понять, где группа должна находится. Бросаем ее в корне
            }

        }
    }

    private async Task CopyFields()
    {
        ProjectFieldIdentification? description = null;
        ProjectFieldIdentification? name = null;
        foreach (var field in original.SortedActiveFields)
        {
            var copy = GetValidSettingsForCopy(field);
            var newId = await fieldSetupService.AddField(
                        new CreateFieldRequest(
                            projectId,
                            copy.Type,
                            copy.Name,
                            copy.Description?.Value ?? "",
                            copy.CanPlayerEdit,
                            copy.ProjectFieldVisibility,
                            copy.BoundTo,
                            copy.MandatoryStatus,
                            [], // Будут скопированы позже, если группы копируются
                            copy.ValidForNpc,
                            copy.IncludeInPrint,
                            copy.ShowOnUnApprovedClaims,
                            copy.Price,
                            copy.MasterDescription?.Value ?? "",
                            copy.ProgrammaticValue)
                        );

            FieldMapping.Add(field.Id, newId);
            if (field.HasValueList)
            {
                foreach (var variant in field.Variants.Where(v => v.IsActive))
                {
                    var newVariantId = await fieldSetupService.CreateFieldValueVariant(new CreateFieldValueVariantRequest(newId, variant.Label, variant.Description?.Value, variant.MasterDescription?.Value, variant.ProgrammaticValue, variant.Price, variant.IsPlayerSelectable, (variant as TimeSlotFieldVariant)?.TimeSlotOptions));
                    VariantMapping.Add(variant.Id, newVariantId);
                }
            }

            if (field.IsDescription)
            {
                description = newId;
            }

            if (field.IsName)
            {
                name = newId;
            }
        }

        await fieldSetupService.SetFieldSettingsAsync(new FieldSettingsRequest() { ProjectId = projectId, DescriptionField = description, NameField = name });

        var info = await projectMetadataRepository.GetProjectMetadata(projectId, ignoreCache: true);

        // При создании полей создались спецгруппы. Загрузим и сохраним их меппинг
        foreach (var originalField in original.SortedActiveFields)
        {
            var newField = info.GetFieldById(FieldMapping[originalField.Id]);
            if (originalField.SpecialGroupId is CharacterGroupIdentification originalGroupId && newField.SpecialGroupId is CharacterGroupIdentification newGroupId)
            {
                GroupMapping.Add(originalGroupId, newGroupId);
                SpecialGroupMapping.Add(originalGroupId, newGroupId);
            }
            if (originalField.HasValueList)
            {
                foreach (var originalVariant in originalField.Variants.Where(v => v.IsActive))
                {
                    ProjectFieldVariantIdentification newVariantId = VariantMapping[originalVariant.Id];
                    var newVariant = newField.Variants.Single(v => v.Id == newVariantId);
                    if (originalVariant.CharacterGroupId is CharacterGroupIdentification originalGroupId2
                        && newVariant.CharacterGroupId is CharacterGroupIdentification newGroupId2)
                    {
                        GroupMapping.Add(originalGroupId2, newGroupId2);
                        SpecialGroupMapping.Add(originalGroupId2, newGroupId2);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Настройки копии поля. Флаги исходного поля могли сохраниться до того, как сервис стал проверять
    /// перекрёстные правила (<see cref="FieldSettingsRules"/>), и с ними копирование упало бы. Поэтому
    /// копию сразу заводим исправленной — так же, как поле-имя.
    /// </summary>
    /// <returns>
    /// Исходное поле с исправленными настройками — из него собирается запрос на создание копии.
    /// Значения (<see cref="ProjectFieldInfo.Variants"/>) остаются исходными, включая неактивные.
    /// </returns>
    internal static ProjectFieldInfo GetValidSettingsForCopy(ProjectFieldInfo field)
    {
        // Поле-имя обязано быть публичным (#965): старые проекты с
        // непубличным полем-именем клонируем уже исправленными.
        var copy = field.IsName ? field with { ProjectFieldVisibility = ProjectFieldVisibility.Public } : field;
        // Копируются только активные значения, и копия будет влиять на взнос, только если платное есть среди них.
        // Их цены копия получит позже, при создании значений, а правило о взносе проверит уже
        // UpdateFieldParams из FixupConditionalFields — тоже по одним активным.
        var copyHasPrice = field.HasPrice
            && (field.SupportsPricingOnField || field.Variants.Any(v => v.IsActive && v.Price != 0));
        return FieldSettingsRules.MakeValid(copy, copyHasPrice);
    }

    private async Task FixupConditionalFields()
    {
        var info = await projectMetadataRepository.GetProjectMetadata(projectId, ignoreCache: true);

        foreach (var originalField in original.SortedActiveFields)
        {
            var newField = info.GetFieldById(FieldMapping[originalField.Id]);

            var originalShowForGroups = originalField.GroupsAvailableForIds;

            var mapped = TryMapGroups(originalShowForGroups);

            if (mapped.Count == 0)
            {
                continue;
            }

            var request = new UpdateFieldRequest(
                newField.Id,
                newField.Name,
                newField.Description?.Value ?? "",
                newField.CanPlayerEdit,
                newField.ProjectFieldVisibility,
                newField.MandatoryStatus,
                mapped,
                newField.ValidForNpc,
                newField.IncludeInPrint,
                newField.ShowOnUnApprovedClaims,
                newField.Price,
                newField.MasterDescription?.Value ?? "",
                newField.ProgrammaticValue ?? ""
                );
            await fieldSetupService.UpdateFieldParams(request);
        }

        // Нам нужно загрузить здесь все повторно, иначе кэш метаданных будет видеть дальше условные поля как безусловные, и это может привести к проблемам.
        _ = await projectMetadataRepository.GetProjectMetadata(projectId, ignoreCache: true);
    }

    private async Task CopyCharacters()
    {
        var target = await GetTargetMetadataForCharacters();
        foreach (var originalChar in originalEntity.Characters.Where(c => c.IsActive))
        {
            await CopyCharacter(originalChar, target);
        }
    }

    private async Task CopyTemplates()
    {
        var target = await GetTargetMetadataForCharacters();
        foreach (var originalChar in originalEntity.Characters.Where(c => c.IsActive && c.CharacterType == CharacterType.Slot))
        {
            await CopyCharacter(originalChar, target);
        }
    }

    /// <summary>
    /// Метаданные нового проекта на момент копирования персонажей.
    /// </summary>
    /// <remarks>
    /// Берутся один раз и из кеша сознательно. Поля и группы к этому моменту уже созданы, а кеш
    /// перечитан в конце <see cref="FixupConditionalFields"/> — то есть здесь уже актуальный
    /// экземпляр. Копирование персонажей определения полей и групп не меняет, поэтому обновлять
    /// метаданные на каждом персонаже незачем. Важно и то, что это тот же экземпляр
    /// <see cref="ProjectInfo"/>, который возьмёт <c>AddCharacter</c>: слой полей привязан
    /// к экземпляру.
    /// </remarks>
    private Task<ProjectInfo> GetTargetMetadataForCharacters()
        => projectMetadataRepository.GetProjectMetadata(projectId);

    private async Task CopyCharacter(Character originalChar, ProjectInfo target)
    {
        var oldCharacterId = new CharacterIdentification(original.ProjectId, originalChar.CharacterId);
        try
        {
            var fieldValues = originalChar.GetFields(original);
            var setFieldsRequest = new Dictionary<int, string?>();
            foreach (var originalFieldValue in fieldValues
                .Where(fv => fv.Field.BoundTo == FieldBoundTo.Character) // Только поля персонажей
                .Where(fv => fv.HasEditableValue) // Только те поля, у которых есть какое-то значение
                )
            {
                var newFieldId = FieldMapping.GetValueOrDefault(originalFieldValue.Field.Id);
                if (newFieldId is null)
                {
                    continue; // Это поле было удалено, следовательно его значение мы не переносим.
                }

                var value = MapFieldValue(originalFieldValue);
                if (string.IsNullOrEmpty(value))
                {
                    // Все выбранные варианты выключены. Пустое значение передавать нельзя: для обязательного поля это ошибка.
                    continue;
                }

                setFieldsRequest.Add(newFieldId.ProjectFieldId, value);
            }
            List<CharacterGroupIdentification> parentCharacterGroupIds = [..
                TryMapOriginalGroupIds(originalChar.ParentCharacterGroupIds)
                .Except(SpecialGroupMapping.Values) // Без спецгрупп, они автоматически проставятся по значениям полей
                ];
            var request = new AddCharacterRequest(
                projectId,
                parentCharacterGroupIds,
                originalChar.ToCharacterTypeInfo(),
                new FieldLayerContainer(target, setFieldsRequest),
                FieldSaveMode.AllowUnavailable);
            var newId = await characterService.AddCharacter(request);

            CharacterMapping.Add(oldCharacterId, newId);
        }
        // Обработка исключения, которое EF6 бросает сам при SaveChanges; без неё сбой валидации
        // на одном персонаже уронил бы копирование проекта целиком. Удаляется вместе с EF6 на
        // шаге переключения ORM (ADR016): в EF Core валидации при сохранении нет вообще.
        catch (DbEntityValidationException ex)
        {
            logger.LogWarning(ex, "Не удалось скопировать персонажа {characterId} в проект {projectId}. Копирование проекта будет продолжено.", oldCharacterId, projectId);
            everythingFine = false;
        }
        catch (JoinRpgBaseException ex)
        {
            logger.LogWarning(ex, "Не удалось скопировать персонажа {characterId} в проект {projectId}. Копирование проекта будет продолжено.", oldCharacterId, projectId);
            everythingFine = false;
        }

    }

    private string? MapFieldValue(FieldWithValue originalFieldValue)
    {
        if (!originalFieldValue.Field.HasValueList)
        {
            return originalFieldValue.Value;
        }

        // Нам нужно смеппить старые значения на новые
        List<ProjectFieldVariantIdentification> values = [];
        foreach (var originalValue in originalFieldValue.GetDropdownValues())
        {
            var newFieldValue = VariantMapping.GetValueOrDefault(originalValue.Id);
            if (newFieldValue is not null) // Если не нашли, значит этот вариант удалили, следовательно мы его не переносим
            {
                values.Add(newFieldValue);
            }
        }

        return string.Join(",", values.Select(x => x.ProjectFieldVariantId.ToString()));
    }

    private async Task CopyRolesLists()
    {
        foreach (var originalList in original.ProjectRolesLists)
        {
            try
            {
                CharacterGroupIdentification? newCharacterGroupId = originalList.CharacterGroupId is { } cgId
                    ? GroupMapping.GetValueOrDefault(cgId)
                    : null;

                var newFields = originalList.Fields
                    .Select(f => FieldMapping.GetValueOrDefault(f))
                    .WhereNotNull()
                    .ToList();

                var newModel = originalList with
                {
                    ProjectRolesListId = new ProjectRolesListIdentification(projectId, 0),
                    CharacterGroupId = newCharacterGroupId,
                    Fields = newFields,
                };

                var created = await projectRolesListService.CreateAsync(newModel);

                if (originalList.ProjectRolesListId is { } originalId && created.ProjectRolesListId is { } createdId)
                {
                    RolesListMapping[originalId] = createdId;
                }

                // CreateAsync сам делает первую сохранённую сетку сеткой по умолчанию, но выбор
                // мастера в исходном проекте мог быть не первой по порядку сеткой — переносим явно.
                if (originalList.ProjectRolesListId == original.DefaultRolesListId)
                {
                    await projectRolesListService.SetDefaultAsync(created.ProjectRolesListId!);
                }
            }
            // Обработка исключения, которое EF6 бросает сам при SaveChanges; без неё сбой валидации
            // на одной сетке уронил бы копирование проекта целиком. Удаляется вместе с EF6 на
            // шаге переключения ORM (ADR016): в EF Core валидации при сохранении нет вообще.
            catch (DbEntityValidationException ex)
            {
                logger.LogWarning(ex, "Не удалось скопировать сетку ролей {Name} в проект {projectId}. Копирование проекта будет продолжено.", originalList.Name, projectId);
                everythingFine = false;
            }
            catch (JoinRpgBaseException ex)
            {
                logger.LogWarning(ex, "Не удалось скопировать сетку ролей {Name} в проект {projectId}. Копирование проекта будет продолжено.", originalList.Name, projectId);
                everythingFine = false;
            }
        }
    }

    private async Task CopyBadgeTemplates()
    {
        foreach (var template in (await badgeTemplateRepository.GetForProjectAsync(original.ProjectId)).Where(t => t.IsActive))
        {
            try
            {
                // Строка с полем, которое не скопировалось, выпадает: ссылаться ей больше не на что.
                var lines = template.Layout.Lines
                    .Select(line => line.ProjectFieldId is not int fieldId
                        ? line
                        : FieldMapping.GetValueOrDefault(new ProjectFieldIdentification(original.ProjectId, fieldId)) is { } newField
                            ? line with { ProjectFieldId = newField.ProjectFieldId }
                            : null)
                    .WhereNotNull()
                    .ToList();

                _ = await badgeTemplateService.CreateAsync(projectId, template.Name, template.Layout with { Lines = lines });
            }
            catch (JoinRpgBaseException ex)
            {
                logger.LogWarning(ex, "Не удалось скопировать шаблон бейджа {Name} в проект {projectId}. Копирование проекта будет продолжено.", template.Name, projectId);
                everythingFine = false;
            }
        }
    }

    private async Task CopyPlot()
    {
        foreach (var originalFolder in originalEntity.PlotFolders.Where(c => c.IsActive))
        {
            var originalPlotId = new PlotFolderIdentification(original.ProjectId, originalFolder.PlotFolderId);
            try
            {
                var plotFolderId = await plotService.CreatePlotFolder(
                    projectId, originalFolder.MasterTitle, originalFolder.TodoField, originalFolder.MasterSummary.Contents);

                foreach (var originalElement in originalFolder.Elements.Where(e => e.IsActive))
                {
                    // Вводная-сетка без перенесённой сетки (не скопировалась в CopyRolesLists)
                    // создасться не может — пропускаем её с записью в лог, а не роняем весь сюжет.
                    var mappedRolesList = TryMapRolesList(ProjectRolesListIdentification.FromOptional(original.ProjectId, originalElement.ProjectRolesListId));
                    if (originalElement.ElementType == PlotElementType.RoleGrid && mappedRolesList is null)
                    {
                        logger.LogWarning(
                            "Вводная-сетка {plotElementId} из сюжета {originalPlotId} не скопирована: сетка ролей не перенесена.",
                            originalElement.PlotElementId, originalPlotId);
                        everythingFine = false;
                        continue;
                    }

                    PlotElementTexts lastVersion = originalElement.LastVersion();
                    _ = await plotService.CreatePlotElement(
                        plotFolderId,
                        lastVersion.Content.Contents ?? "",
                        lastVersion.TodoField,
                        TryMapOriginalGroupIds(originalElement.TargetGroups.Select(g => g.CharacterGroupId)),
                        TryMapOriginalCharacterIds(originalElement.TargetCharacters.Select(c => c.CharacterId)),
                        originalElement.ElementType,
                        originalElement.IsMasterOnly,
                        mappedRolesList);
                }
            }
            // Обработка исключения, которое EF6 бросает сам при SaveChanges; без неё сбой валидации
            // на одном сюжете уронил бы копирование проекта целиком. Удаляется вместе с EF6 на
            // шаге переключения ORM (ADR016): в EF Core валидации при сохранении нет вообще.
            catch (DbEntityValidationException ex)
            {
                logger.LogWarning(ex, "Не удалось скопировать сюжет {originalPlotId} в проект {projectId}. Копирование проекта будет продолжено.", originalPlotId, projectId);
                everythingFine = false;
            }
            catch (JoinRpgBaseException ex)
            {
                logger.LogWarning(ex, "Не удалось скопировать сюжет {originalPlotId} в проект {projectId}. Копирование проекта будет продолжено.", originalPlotId, projectId);
                everythingFine = false;
            }
        }
    }


}
