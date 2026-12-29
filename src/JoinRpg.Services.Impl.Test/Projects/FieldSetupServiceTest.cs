using JoinRpg.DataModel;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Services.Impl.Projects.Metadata;
using JoinRpg.Services.Interfaces;

namespace JoinRpg.Services.Impl.Test.Projects;

public class FieldSetupServiceTest : ProjectMetadataServiceTestBase
{
    private FieldSetupServiceImpl CreateService(int? currentUserId = null, bool isAdmin = false)
    {
        var currentUser = CreateCurrentUser(currentUserId, isAdmin);
        return new FieldSetupServiceImpl(CreatePropsService(currentUser));
    }

    private CreateFieldRequest CreateFieldRequest(
        ProjectFieldType fieldType = ProjectFieldType.String,
        string name = "Новое поле",
        ProjectFieldVisibility visibility = ProjectFieldVisibility.PlayerAndMaster,
        FieldBoundTo fieldBoundTo = FieldBoundTo.Character,
        int price = 0,
        MandatoryStatus mandatoryStatus = MandatoryStatus.Optional,
        ProjectFieldEditAccess editAccess = ProjectFieldEditAccess.Player,
        bool includeInPrint = true)
        => new(
            ProjectId,
            fieldType,
            name,
            fieldHint: "",
            editAccess: editAccess,
            visibility: visibility,
            fieldBoundTo,
            mandatoryStatus,
            showForGroups: [],
            validForNpc: true,
            includeInPrint: includeInPrint,
            price: price,
            masterFieldHint: "",
            programmaticValue: null);

    [Fact]
    public async Task AddField_ByMaster_AddsFieldAndKeepsProjectInfoConsistent()
    {
        var service = CreateService(mock.Master.UserId);

        var result = await service.AddField(CreateFieldRequest(name: "Поле мастера"));

        result.ProjectId.ShouldBe(ProjectId);
        mock.Project.ProjectFields.ShouldContain(f => f.FieldName == "Поле мастера");
        unitOfWork.SaveChangesCallCount.ShouldBe(1);
        // Пересобранный ProjectInfo положен в кэш и содержит новое поле.
        Result.UnsortedFields.ShouldContain(f => f.Name == "Поле мастера");
    }

    [Fact]
    public async Task AddField_SetsCreatedAndUpdatedMarks()
    {
        var before = DateTime.UtcNow;
        var service = CreateService(mock.Master.UserId);

        var fieldId = await service.AddField(CreateFieldRequest(name: "Поле с отметками"));

        var field = mock.Project.ProjectFields.Single(f => f.FieldName == "Поле с отметками");
        field.CreatedAt.ShouldBeGreaterThanOrEqualTo(before);
        field.UpdatedAt.ShouldBe(field.CreatedAt);
        field.CreatedById.ShouldBe(mock.Master.UserId);
        field.UpdatedById.ShouldBe(mock.Master.UserId);
    }

    [Fact]
    public async Task AddField_MarksAreVisibleInProjectInfo()
    {
        var service = CreateService(mock.Master.UserId);

        var fieldId = await service.AddField(CreateFieldRequest());

        var marks = Result.GetFieldById(fieldId).Marks;
        marks.CreatedBy.ShouldNotBeNull().UserId.Value.ShouldBe(mock.Master.UserId);
        marks.UpdatedBy.ShouldNotBeNull().UserId.Value.ShouldBe(mock.Master.UserId);
        marks.UpdatedAt.ShouldBe(marks.CreatedAt);
    }

    /// <summary>
    /// Автора ищем среди мастеров проекта: правившего админа сайта без мастерской записи там нет.
    /// </summary>
    [Fact]
    public void FieldMarks_AuthorNotAMaster_IsNull()
    {
        var fieldInfo = mock.AddField(f =>
        {
            f.CreatedById = mock.Master.UserId;
            f.UpdatedById = mock.Player.UserId;
        });

        fieldInfo.Marks.CreatedBy.ShouldNotBeNull().UserId.Value.ShouldBe(mock.Master.UserId);
        fieldInfo.Marks.UpdatedBy.ShouldBeNull();
    }

    /// <summary>
    /// У вариантов своих отметок нет: их правка обновляет отметку поля, иначе внешние клиенты
    /// (расписание в x-game-api) не узнают, что слот сдвинули или зал переименовали.
    /// </summary>
    [Fact]
    public async Task CreateTimeSlotVariants_MarksFieldChanged()
    {
        var created = new DateTime(2020, 1, 1);
        var fieldInfo = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.ScheduleTimeSlotField;
            f.CreatedAt = f.UpdatedAt = created;
            f.CreatedById = f.UpdatedById = mock.Player.UserId;
        });
        var service = CreateService(mock.Master.UserId);

        await service.CreateTimeSlotVariants(CreateTimeSlotsRequest(fieldInfo.Id, new TimeOnly(12, 0)));

        var field = mock.Project.ProjectFields.Single(f => f.ProjectFieldId == fieldInfo.Id.ProjectFieldId);
        field.UpdatedAt.ShouldBeGreaterThan(created);
        field.UpdatedById.ShouldBe(mock.Master.UserId);
        field.CreatedAt.ShouldBe(created);
        field.CreatedById.ShouldBe(mock.Player.UserId);
    }

    /// <summary>
    /// Значения PIN-кода и ведущего генерирует само сохранение, мимо
    /// <see cref="FieldSetupServiceImpl.MarkFieldsUsedIfNotUsedYet"/>: такое поле обязано быть
    /// использованным с момента создания, иначе его удалят окончательно вместе со значениями.
    /// </summary>
    [Theory]
    [InlineData(ProjectFieldType.PinCode, true)]
    [InlineData(ProjectFieldType.ScheduleAuthorField, true)]
    [InlineData(ProjectFieldType.String, false)]
    [InlineData(ProjectFieldType.Dropdown, false)]
    public async Task AddField_WithGeneratedValues_IsUsedFromCreation(ProjectFieldType fieldType, bool expectedUsed)
    {
        var service = CreateService(mock.Master.UserId);

        var fieldId = await service.AddField(CreateFieldRequest(fieldType));

        Result.GetFieldById(fieldId).WasEverUsed.ShouldBe(expectedUsed);
    }

    /// <summary>
    /// Значение поля имени тоже генерирует сохранение (из имени персонажа), поэтому поле
    /// использовано с момента, как его выбрали полем имени.
    /// </summary>
    [Fact]
    public async Task SetFieldSettings_NameField_MarksFieldUsed()
    {
        var field = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.String;
            f.IsPublic = true;
            f.CanPlayerView = true;
        });
        var service = CreateService(mock.Master.UserId);

        await service.SetFieldSettingsAsync(new FieldSettingsRequest { ProjectId = ProjectId, NameField = field.Id });

        Result.GetFieldById(field.Id).WasEverUsed.ShouldBeTrue();
    }

    /// <summary>
    /// Поле-имя обязано быть публичным (#965): имя показывается всем посетителям сайта.
    /// </summary>
    [Fact]
    public async Task SetFieldSettings_NotPublicNameField_Throws()
    {
        var field = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.String;
            f.IsPublic = false;
        });
        var service = CreateService(mock.Master.UserId);

        await Should.ThrowAsync<JoinRpgNameFieldShouldBePublicException>(
            () => service.SetFieldSettingsAsync(new FieldSettingsRequest { ProjectId = ProjectId, NameField = field.Id }));

        unitOfWork.SaveChangesCallCount.ShouldBe(0);
        mock.Project.Details.CharacterNameField.ShouldBeNull();
    }

    /// <summary>Поле-имя «только для чтения»: персонажа нельзя было бы назвать и переименовать (ADR037 §3).</summary>
    [Fact]
    public async Task SetFieldSettings_ReadOnlyNameField_Throws()
    {
        var field = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.String;
            f.IsPublic = true;
            f.CanPlayerView = true;
            f.EditAccess = ProjectFieldEditAccess.ReadOnly;
        });

        var exception = await Should.ThrowAsync<JoinRpgFieldSettingsViolationException>(
            () => CreateService(mock.Master.UserId)
                .SetFieldSettingsAsync(new FieldSettingsRequest { ProjectId = ProjectId, NameField = field.Id }));

        exception.Violations.ShouldBe([FieldSettingsViolation.NameFieldCannotBeReadOnly]);
        unitOfWork.SaveChangesCallCount.ShouldBe(0);
        mock.Project.Details.CharacterNameField.ShouldBeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateFieldParams_ReadOnly_ForbiddenOnlyForNameField(bool isNameField)
    {
        var field = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.String;
            f.IsPublic = true;
            f.CanPlayerView = true;
        });
        var entity = mock.Project.ProjectFields.Single(f => f.ProjectFieldId == field.Id.ProjectFieldId);
        mock.Project.Details.CharacterNameField = isNameField ? entity : null;
        mock.ReInitProjectInfo();

        Task Update() => CreateService(mock.Master.UserId)
            .UpdateFieldParams(CreateUpdateFieldRequest(field.Id, editAccess: ProjectFieldEditAccess.ReadOnly));

        if (isNameField)
        {
            (await Should.ThrowAsync<JoinRpgFieldSettingsViolationException>(Update))
                .Violations.ShouldBe([FieldSettingsViolation.NameFieldCannotBeReadOnly]);
            unitOfWork.SaveChangesCallCount.ShouldBe(0);
        }
        else
        {
            await Update();
            entity.EditAccess.ShouldBe(ProjectFieldEditAccess.ReadOnly);
        }
    }

    [Fact]
    public async Task AddField_ReadOnlyMandatory_Throws()
    {
        var exception = await Should.ThrowAsync<JoinRpgFieldSettingsViolationException>(
            () => CreateService(mock.Master.UserId).AddField(CreateFieldRequest(
                mandatoryStatus: MandatoryStatus.Recommended, editAccess: ProjectFieldEditAccess.ReadOnly)));

        exception.Violations.ShouldBe([FieldSettingsViolation.ReadOnlyFieldCannotBeMandatory]);
        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>
    /// Сохранение настроек в старом проекте с непубличным полем-именем не падает, пока мастер
    /// привязку не меняет: форма постит текущее значение обратно при любом сохранении настроек.
    /// </summary>
    [Fact]
    public async Task SetFieldSettings_KeepsLegacyNotPublicNameField_Allowed()
    {
        var field = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.String;
            f.IsPublic = false;
        });
        mock.Project.Details.CharacterNameField = mock.Project.ProjectFields
            .Single(f => f.ProjectFieldId == field.Id.ProjectFieldId);
        mock.ReInitProjectInfo();
        var service = CreateService(mock.Master.UserId);

        await service.SetFieldSettingsAsync(new FieldSettingsRequest { ProjectId = ProjectId, NameField = field.Id });

        mock.Project.Details.CharacterNameField.ShouldBeSameAs(
            mock.Project.ProjectFields.Single(f => f.ProjectFieldId == field.Id.ProjectFieldId));
    }

    /// <summary>
    /// Снять публичность с привязанного к имени поля нельзя (#965).
    /// </summary>
    [Fact]
    public async Task UpdateFieldParams_UnpublishNameField_Throws()
    {
        var field = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.String;
            f.IsPublic = true;
            f.CanPlayerView = true;
        });
        var service = CreateService(mock.Master.UserId);
        await service.SetFieldSettingsAsync(new FieldSettingsRequest { ProjectId = ProjectId, NameField = field.Id });

        await Should.ThrowAsync<JoinRpgNameFieldShouldBePublicException>(
            () => service.UpdateFieldParams(CreateUpdateFieldRequest(field.Id, visibility: ProjectFieldVisibility.PlayerAndMaster)));

        unitOfWork.SaveChangesCallCount.ShouldBe(1); // только привязка имени, обновление не сохранилось
        mock.Project.ProjectFields.Single(f => f.ProjectFieldId == field.Id.ProjectFieldId).IsPublic.ShouldBeTrue();
    }

    /// <summary>
    /// Непубличные поля-имена остались в старых проектах: править их, не трогая публичность,
    /// можно — запрет только на снятие публичности.
    /// </summary>
    [Fact]
    public async Task UpdateFieldParams_LegacyNotPublicNameField_KeepsNotPublic()
    {
        var field = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.String;
            f.IsPublic = false;
        });
        mock.Project.Details.CharacterNameField = mock.Project.ProjectFields
            .Single(f => f.ProjectFieldId == field.Id.ProjectFieldId);
        mock.ReInitProjectInfo();
        var service = CreateService(mock.Master.UserId);

        await service.UpdateFieldParams(CreateUpdateFieldRequest(field.Id, name: "Переименованное поле", visibility: ProjectFieldVisibility.PlayerAndMaster));

        var updated = mock.Project.ProjectFields.Single(f => f.ProjectFieldId == field.Id.ProjectFieldId);
        updated.FieldName.ShouldBe("Переименованное поле");
        updated.IsPublic.ShouldBeFalse();
    }

    /// <summary>
    /// Проверка настроек поля — на сервисе, а не только в MVC-форме: иначе webapi её обойдёт.
    /// </summary>
    [Fact]
    public async Task AddField_HiddenFieldEditableByPlayer_Throws()
    {
        var service = CreateService(mock.Master.UserId);

        var exception = await Should.ThrowAsync<JoinRpgFieldSettingsViolationException>(
            () => service.AddField(CreateFieldRequest(visibility: ProjectFieldVisibility.MasterOnly)));

        exception.Violations.ShouldContain(FieldSettingsViolation.PlayerEditableFieldHiddenFromPlayer);
        unitOfWork.SaveChangesCallCount.ShouldBe(0);
        mock.Project.ProjectFields.ShouldNotContain(f => f.FieldName == "Новое поле");
    }

    [Fact]
    public async Task AddField_ClaimFieldValidForNpc_Throws()
    {
        var service = CreateService(mock.Master.UserId);

        var exception = await Should.ThrowAsync<JoinRpgFieldSettingsViolationException>(
            () => service.AddField(CreateFieldRequest(fieldBoundTo: FieldBoundTo.Claim)));

        exception.Violations.ShouldBe([FieldSettingsViolation.ClaimFieldValidForNpc]);
        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task AddField_PriceOnStringField_Throws()
    {
        var service = CreateService(mock.Master.UserId);

        var exception = await Should.ThrowAsync<JoinRpgFieldSettingsViolationException>(
            () => service.AddField(CreateFieldRequest(price: 100)));

        exception.Violations.ShouldBe([FieldSettingsViolation.PriceNotSupportedByFieldType]);
    }

    [Fact]
    public async Task AddField_MandatoryHeader_Throws()
    {
        var service = CreateService(mock.Master.UserId);

        var exception = await Should.ThrowAsync<JoinRpgFieldSettingsViolationException>(
            () => service.AddField(CreateFieldRequest(ProjectFieldType.Header, mandatoryStatus: MandatoryStatus.Required)));

        exception.Violations.ShouldBe([FieldSettingsViolation.HeaderCannotBeMandatory]);
        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task UpdateFieldParams_HideEditableField_Throws()
    {
        var field = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.String;
            f.CanPlayerView = true;
        });
        var service = CreateService(mock.Master.UserId);

        var exception = await Should.ThrowAsync<JoinRpgFieldSettingsViolationException>(
            () => service.UpdateFieldParams(CreateUpdateFieldRequest(field.Id, visibility: ProjectFieldVisibility.MasterOnly)));

        exception.Violations.ShouldContain(FieldSettingsViolation.PlayerEditableFieldHiddenFromPlayer);
        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>
    /// Цена может быть только у значений списка: правило о взносе проверяет итоговое состояние поля,
    /// вместе с уже заведёнными значениями, а не одну цену из запроса.
    /// </summary>
    [Fact]
    public async Task UpdateFieldParams_HideFieldWithPricedVariant_Throws()
    {
        var field = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.Dropdown;
            f.CanPlayerView = true;
            f.DropdownValues =
            [
                new ProjectFieldDropdownValue
                {
                    ProjectFieldDropdownValueId = 100,
                    Label = "Платный вариант",
                    IsActive = true,
                    Price = 500,
                    Description = new MarkdownDbValue(),
                    MasterDescription = new MarkdownDbValue(),
                },
            ];
        });
        var service = CreateService(mock.Master.UserId);

        var exception = await Should.ThrowAsync<JoinRpgFieldSettingsViolationException>(
            () => service.UpdateFieldParams(CreateUpdateFieldRequest(
                field.Id, visibility: ProjectFieldVisibility.MasterOnly, editAccess: ProjectFieldEditAccess.MasterOnly, includeInPrint: false)));

        exception.Violations.ShouldBe([FieldSettingsViolation.PricedFieldHiddenFromPlayer]);
        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>
    /// Настройки проверяются до изменения сущности: при отказе ни поле, ни его значения не меняются.
    /// Иначе в памяти осталась бы наполовину применённая правка (в том числе выбор значений игроком,
    /// который сервис переключает вслед за правом игрока менять поле).
    /// </summary>
    [Fact]
    public async Task UpdateFieldParams_Violation_DoesNotChangeEntity()
    {
        var fieldInfo = mock.AddField(f =>
        {
            f.FieldName = "Старое имя";
            f.FieldType = ProjectFieldType.Dropdown;
            f.CanPlayerView = true;
            f.EditAccess = ProjectFieldEditAccess.MasterOnly;
            f.IncludeInPrint = false;
            f.DropdownValues =
            [
                new ProjectFieldDropdownValue
                {
                    ProjectFieldDropdownValueId = 100,
                    Label = "Вариант",
                    IsActive = true,
                    PlayerSelectable = false,
                    Description = new MarkdownDbValue(),
                    MasterDescription = new MarkdownDbValue(),
                },
            ];
        });
        var service = CreateService(mock.Master.UserId);

        _ = await Should.ThrowAsync<JoinRpgFieldSettingsViolationException>(
            () => service.UpdateFieldParams(CreateUpdateFieldRequest(
                fieldInfo.Id, name: "Новое имя", visibility: ProjectFieldVisibility.MasterOnly, editAccess: ProjectFieldEditAccess.Player, includeInPrint: false)));

        var field = mock.Project.ProjectFields.Single(f => f.ProjectFieldId == fieldInfo.Id.ProjectFieldId);
        field.FieldName.ShouldBe("Старое имя");
        field.CanPlayerView.ShouldBeTrue();
        field.EditAccess.ShouldBe(ProjectFieldEditAccess.MasterOnly);
        field.DropdownValues.Single().PlayerSelectable.ShouldBeFalse();
    }

    /// <summary>
    /// Настройка пишется в сущность как есть, а выбор значений игроком сбрасывается, только когда игрок получает
    /// или теряет право менять поле: переключение между Player и PlayerAfterApproval его не трогает.
    /// </summary>
    [Theory]
    [InlineData(ProjectFieldEditAccess.Player, ProjectFieldEditAccess.PlayerAfterApproval, new[] { true, false })]
    [InlineData(ProjectFieldEditAccess.PlayerAfterApproval, ProjectFieldEditAccess.Player, new[] { true, false })]
    [InlineData(ProjectFieldEditAccess.Player, ProjectFieldEditAccess.MasterOnly, new[] { false, false })]
    [InlineData(ProjectFieldEditAccess.PlayerAfterApproval, ProjectFieldEditAccess.MasterOnly, new[] { false, false })]
    [InlineData(ProjectFieldEditAccess.MasterOnly, ProjectFieldEditAccess.PlayerAfterApproval, new[] { true, true })]
    [InlineData(ProjectFieldEditAccess.MasterOnly, ProjectFieldEditAccess.Player, new[] { true, true })]
    public async Task UpdateFieldParams_EditAccess_SetsEditAccessAndPlayerSelectable(
        ProjectFieldEditAccess oldEditAccess,
        ProjectFieldEditAccess newEditAccess,
        bool[] expectedPlayerSelectable)
    {
        var canPlayerEdit = oldEditAccess.CanPlayerEdit();
        var fieldInfo = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.Dropdown;
            f.CanPlayerView = true;
            f.EditAccess = oldEditAccess;
            f.DropdownValues = [Variant(100, playerSelectable: canPlayerEdit), Variant(101, playerSelectable: false)];
        });
        var service = CreateService(mock.Master.UserId);

        await service.UpdateFieldParams(CreateUpdateFieldRequest(fieldInfo.Id, editAccess: newEditAccess));

        var field = mock.Project.ProjectFields.Single(f => f.ProjectFieldId == fieldInfo.Id.ProjectFieldId);
        field.EditAccess.ShouldBe(newEditAccess);
        field.DropdownValues.OrderBy(v => v.ProjectFieldDropdownValueId).Select(v => v.PlayerSelectable)
            .ShouldBe(expectedPlayerSelectable);

        static ProjectFieldDropdownValue Variant(int id, bool playerSelectable) => new()
        {
            ProjectFieldDropdownValueId = id,
            Label = $"Вариант {id}",
            IsActive = true,
            PlayerSelectable = playerSelectable,
            Description = new MarkdownDbValue(),
            MasterDescription = new MarkdownDbValue(),
        };
    }

    /// <summary>
    /// При создании проверяется черновик поля из запроса, в том числе цена на самом поле.
    /// </summary>
    [Fact]
    public async Task AddField_HiddenPricedField_ThrowsBeforeAddingField()
    {
        var fieldCount = mock.Project.ProjectFields.Count;
        var service = CreateService(mock.Master.UserId);

        var exception = await Should.ThrowAsync<JoinRpgFieldSettingsViolationException>(
            () => service.AddField(CreateFieldRequest(
                ProjectFieldType.Number, visibility: ProjectFieldVisibility.MasterOnly, price: 100, editAccess: ProjectFieldEditAccess.MasterOnly, includeInPrint: false)));

        exception.Violations.ShouldBe([FieldSettingsViolation.PricedFieldHiddenFromPlayer]);
        mock.Project.ProjectFields.Count.ShouldBe(fieldCount);
        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>
    /// Значений у черновика нет, поэтому скрытый от игрока список заводится: о взносе судить не по чему.
    /// </summary>
    [Fact]
    public async Task AddField_HiddenDropdown_Allowed()
    {
        var service = CreateService(mock.Master.UserId);

        _ = await service.AddField(CreateFieldRequest(
            ProjectFieldType.Dropdown, name: "Скрытый список", visibility: ProjectFieldVisibility.MasterOnly, editAccess: ProjectFieldEditAccess.MasterOnly, includeInPrint: false));

        Result.UnsortedFields.Single(f => f.Name == "Скрытый список")
            .ProjectFieldVisibility.ShouldBe(ProjectFieldVisibility.MasterOnly);
    }

    private static UpdateFieldRequest CreateUpdateFieldRequest(
        ProjectFieldIdentification fieldId,
        string name = "Новое поле",
        ProjectFieldVisibility visibility = ProjectFieldVisibility.Public,
        ProjectFieldEditAccess editAccess = ProjectFieldEditAccess.Player,
        bool includeInPrint = true)
        => new(
            fieldId,
            name,
            fieldHint: "",
            editAccess: editAccess,
            visibility: visibility,
            MandatoryStatus.Optional,
            showForGroups: [],
            validForNpc: true,
            includeInPrint: includeInPrint,
            price: 0,
            masterFieldHint: "",
            programmaticValue: "");

    [Fact]
    public async Task AddField_ByPlayerWithoutAccess_Throws_AndDoesNotSave()
    {
        var service = CreateService(mock.Player.UserId);

        await Should.ThrowAsync<NoAccessToProjectException>(
            () => service.AddField(CreateFieldRequest()));

        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task AddField_OnInactiveProject_Throws()
    {
        mock.Project.Active = false;
        mock.Project.IsAcceptingClaims = false;
        var service = CreateService(mock.Master.UserId);

        await Should.ThrowAsync<ProjectDeactivatedException>(
            () => service.AddField(CreateFieldRequest()));

        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    // ADR023: поля заводят заново до загрузки выгрузки, поэтому их настройка в блокировке разрешена.
    [Fact]
    public async Task AddField_OnBlockedProject_Succeeds()
    {
        mock.Project.IsBlocked = true;
        var service = CreateService(mock.Master.UserId);

        _ = await service.AddField(CreateFieldRequest(name: "Поле при восстановлении"));

        mock.Project.ProjectFields.ShouldContain(f => f.FieldName == "Поле при восстановлении");
        unitOfWork.SaveChangesCallCount.ShouldBe(1);
    }

    /// <summary>
    /// Специальных полей расписания — время, место, ведущий (#4512) — в проекте не больше одного
    /// каждого типа.
    /// </summary>
    [Theory]
    [InlineData(ProjectFieldType.ScheduleTimeSlotField)]
    [InlineData(ProjectFieldType.ScheduleRoomField)]
    [InlineData(ProjectFieldType.ScheduleAuthorField)]
    public async Task AddField_DuplicateScheduleField_Throws(ProjectFieldType fieldType)
    {
        _ = mock.AddField(f => f.FieldType = fieldType);
        var service = CreateService(mock.Master.UserId);

        await Should.ThrowAsync<JoinFieldScheduleShouldBeUniqueException>(
            () => service.AddField(CreateFieldRequest(fieldType)));

        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>
    /// Поле-ведущий не мешает завести время и место: уникальность считается по типу поля,
    /// а не по «специальности» вообще.
    /// </summary>
    [Fact]
    public async Task AddField_ScheduleFieldOfOtherType_Succeeds()
    {
        _ = mock.AddField(f => f.FieldType = ProjectFieldType.ScheduleAuthorField);
        var service = CreateService(mock.Master.UserId);

        var result = await service.AddField(CreateFieldRequest(ProjectFieldType.ScheduleTimeSlotField));

        Result.TimeSlotField.ShouldNotBeNull().Id.ShouldBe(result);
    }

    /// <summary>
    /// Поле-ссылка на пользователя настраивается как любое другое: право игрока его заполнять
    /// решает мастер проекта галочкой, отдельного запрета нет (ADR017 §3).
    /// </summary>
    [Theory]
    [InlineData(ProjectFieldType.UserLink)]
    [InlineData(ProjectFieldType.MultiUserLink)]
    [InlineData(ProjectFieldType.ScheduleAuthorField)]
    public async Task AddField_UserLink_RespectsCanPlayerEdit(ProjectFieldType fieldType)
    {
        var service = CreateService(mock.Master.UserId);

        var result = await service.AddField(
            CreateFieldRequest(fieldType, name: "Куратор роли"));

        Result.UnsortedFields.Single(f => f.Id == result).CanPlayerEdit.ShouldBeTrue();
    }

    [Fact]
    public async Task MoveFieldVariantAfter_MovesVariantAndReturnsNewOrder()
    {
        var dropdownField = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.Dropdown;
            f.DropdownValues =
            [
                new ProjectFieldDropdownValue
                {
                    ProjectFieldDropdownValueId = 100,
                    Label = "Вариант 1",
                    IsActive = true,
                    Description = new MarkdownDbValue(),
                    MasterDescription = new MarkdownDbValue(),
                },
                new ProjectFieldDropdownValue
                {
                    ProjectFieldDropdownValueId = 101,
                    Label = "Вариант 2",
                    IsActive = true,
                    Description = new MarkdownDbValue(),
                    MasterDescription = new MarkdownDbValue(),
                },
                new ProjectFieldDropdownValue
                {
                    ProjectFieldDropdownValueId = 102,
                    Label = "Вариант 3",
                    IsActive = true,
                    Description = new MarkdownDbValue(),
                    MasterDescription = new MarkdownDbValue(),
                },
            ];
        });
        var service = CreateService(mock.Master.UserId);

        var newOrder = await service.MoveFieldVariantAfter(
            new ProjectFieldVariantIdentification(dropdownField.Id, 102),
            new ProjectFieldVariantIdentification(dropdownField.Id, 100));

        newOrder.Select(id => id.ProjectFieldVariantId).ShouldBe([100, 102, 101]);
        unitOfWork.SaveChangesCallCount.ShouldBe(1);
    }

    private CharacterGroup AddSpecialGroup(ProjectField field, string name)
    {
        var group = mock.CreateCharacterGroup();
        group.IsSpecial = true;
        group.CharacterGroupName = name;
        group.ParentCharacterGroupIds = [mock.Project.RootGroup.CharacterGroupId];
        field.CharacterGroup = group;
        return group;
    }

    private CharacterGroup AddSpecialGroup(ProjectFieldDropdownValue variant, CharacterGroup parentGroup, string name)
    {
        var group = mock.CreateCharacterGroup();
        group.IsSpecial = true;
        group.CharacterGroupName = name;
        group.ParentCharacterGroupIds = [parentGroup.CharacterGroupId];
        variant.CharacterGroup = group;
        return group;
    }

    [Fact]
    public async Task MoveField_WithSpecialGroup_SyncsRootGroupOrdering()
    {
        var field1 = mock.AddField(f => f.FieldType = ProjectFieldType.Dropdown);
        var group1 = AddSpecialGroup(mock.Project.ProjectFields.Single(f => f.ProjectFieldId == field1.Id.ProjectFieldId), "Поле 1");
        var field2 = mock.AddField(f => f.FieldType = ProjectFieldType.Dropdown);
        var group2 = AddSpecialGroup(mock.Project.ProjectFields.Single(f => f.ProjectFieldId == field2.Id.ProjectFieldId), "Поле 2");

        mock.Project.Details.FieldsOrdering = $"{field1.Id.ProjectFieldId},{field2.Id.ProjectFieldId}";
        mock.Project.RootGroup.ChildGroupsOrdering = $"{group1.CharacterGroupId},{group2.CharacterGroupId}";

        var service = CreateService(mock.Master.UserId);

        await service.MoveField(ProjectId.Value, field1.Id.ProjectFieldId, direction: 1);

        mock.Project.RootGroup.GetCharacterGroupsContainer().OrderedItems
            .Select(g => g.CharacterGroupId)
            .ShouldBe([group2.CharacterGroupId, group1.CharacterGroupId]);
    }

    [Fact]
    public async Task MoveFieldAfter_WithSpecialGroup_SyncsRootGroupOrdering()
    {
        var field1 = mock.AddField(f => f.FieldType = ProjectFieldType.Dropdown);
        var group1 = AddSpecialGroup(mock.Project.ProjectFields.Single(f => f.ProjectFieldId == field1.Id.ProjectFieldId), "Поле 1");
        var field2 = mock.AddField(f => f.FieldType = ProjectFieldType.Dropdown);
        var group2 = AddSpecialGroup(mock.Project.ProjectFields.Single(f => f.ProjectFieldId == field2.Id.ProjectFieldId), "Поле 2");
        var field3 = mock.AddField(f => f.FieldType = ProjectFieldType.Dropdown);
        var group3 = AddSpecialGroup(mock.Project.ProjectFields.Single(f => f.ProjectFieldId == field3.Id.ProjectFieldId), "Поле 3");

        mock.Project.Details.FieldsOrdering = $"{field1.Id.ProjectFieldId},{field2.Id.ProjectFieldId},{field3.Id.ProjectFieldId}";
        mock.Project.RootGroup.ChildGroupsOrdering = $"{group1.CharacterGroupId},{group2.CharacterGroupId},{group3.CharacterGroupId}";

        var service = CreateService(mock.Master.UserId);

        await service.MoveFieldAfter(ProjectId.Value, field3.Id.ProjectFieldId, afterFieldId: field1.Id.ProjectFieldId);

        mock.Project.RootGroup.GetCharacterGroupsContainer().OrderedItems
            .Select(g => g.CharacterGroupId)
            .ShouldBe([group1.CharacterGroupId, group3.CharacterGroupId, group2.CharacterGroupId]);
    }

    [Fact]
    public async Task MoveFieldVariantAfter_WithSpecialGroup_SyncsFieldGroupOrdering()
    {
        var fieldInfo = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.Dropdown;
            f.DropdownValues =
            [
                new ProjectFieldDropdownValue
                {
                    ProjectFieldDropdownValueId = 100,
                    Label = "Вариант 1",
                    IsActive = true,
                    Description = new MarkdownDbValue(),
                    MasterDescription = new MarkdownDbValue(),
                },
                new ProjectFieldDropdownValue
                {
                    ProjectFieldDropdownValueId = 101,
                    Label = "Вариант 2",
                    IsActive = true,
                    Description = new MarkdownDbValue(),
                    MasterDescription = new MarkdownDbValue(),
                },
            ];
        });
        var field = mock.Project.ProjectFields.Single(f => f.ProjectFieldId == fieldInfo.Id.ProjectFieldId);
        var fieldGroup = AddSpecialGroup(field, "Поле");
        var variant1 = field.DropdownValues.Single(v => v.ProjectFieldDropdownValueId == 100);
        var variant2 = field.DropdownValues.Single(v => v.ProjectFieldDropdownValueId == 101);
        var variantGroup1 = AddSpecialGroup(variant1, fieldGroup, "Вариант 1");
        var variantGroup2 = AddSpecialGroup(variant2, fieldGroup, "Вариант 2");

        fieldGroup.ChildGroupsOrdering = $"{variantGroup1.CharacterGroupId},{variantGroup2.CharacterGroupId}";

        var service = CreateService(mock.Master.UserId);

        _ = await service.MoveFieldVariantAfter(
            new ProjectFieldVariantIdentification(fieldInfo.Id, 100),
            new ProjectFieldVariantIdentification(fieldInfo.Id, 101));

        fieldGroup.GetCharacterGroupsContainer().OrderedItems
            .Select(g => g.CharacterGroupId)
            .ShouldBe([variantGroup2.CharacterGroupId, variantGroup1.CharacterGroupId]);
    }

    [Fact]
    public async Task SortFieldVariants_WithSpecialGroups_SortsGroupsByName()
    {
        var fieldInfo = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.Dropdown;
            f.DropdownValues =
            [
                new ProjectFieldDropdownValue
                {
                    ProjectFieldDropdownValueId = 100,
                    Label = "Zebra",
                    IsActive = true,
                    Description = new MarkdownDbValue(),
                    MasterDescription = new MarkdownDbValue(),
                },
                new ProjectFieldDropdownValue
                {
                    ProjectFieldDropdownValueId = 101,
                    Label = "Alpha",
                    IsActive = true,
                    Description = new MarkdownDbValue(),
                    MasterDescription = new MarkdownDbValue(),
                },
            ];
        });
        var field = mock.Project.ProjectFields.Single(f => f.ProjectFieldId == fieldInfo.Id.ProjectFieldId);
        var fieldGroup = AddSpecialGroup(field, "Поле");
        var variantZebra = field.DropdownValues.Single(v => v.ProjectFieldDropdownValueId == 100);
        var variantAlpha = field.DropdownValues.Single(v => v.ProjectFieldDropdownValueId == 101);
        var groupZebra = AddSpecialGroup(variantZebra, fieldGroup, "Zebra");
        var groupAlpha = AddSpecialGroup(variantAlpha, fieldGroup, "Alpha");

        field.ValuesOrdering = $"{variantZebra.ProjectFieldDropdownValueId},{variantAlpha.ProjectFieldDropdownValueId}";
        fieldGroup.ChildGroupsOrdering = $"{groupZebra.CharacterGroupId},{groupAlpha.CharacterGroupId}";

        var service = CreateService(mock.Master.UserId);

        await service.SortFieldVariants(ProjectId.Value, fieldInfo.Id.ProjectFieldId);

        fieldGroup.GetCharacterGroupsContainer().OrderedItems
            .Select(g => g.CharacterGroupId)
            .ShouldBe([groupAlpha.CharacterGroupId, groupZebra.CharacterGroupId]);
    }

    private static ProjectFieldDropdownValue CreateVariant(int id, string label, bool wasEverUsed, bool isActive = true)
        => new()
        {
            ProjectFieldDropdownValueId = id,
            Label = label,
            IsActive = isActive,
            WasEverUsed = wasEverUsed,
            Description = new MarkdownDbValue(),
            MasterDescription = new MarkdownDbValue(),
        };

    [Fact]
    public async Task DeleteUnusedFieldValueVariants_DeletesOnlyNeverUsed()
    {
        var fieldInfo = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.Dropdown;
            f.DropdownValues =
            [
                CreateVariant(100, "Неиспользованное 1", wasEverUsed: false),
                CreateVariant(101, "Использованное", wasEverUsed: true),
                CreateVariant(102, "Неиспользованное 2", wasEverUsed: false),
                CreateVariant(103, "Выключенное", wasEverUsed: true, isActive: false),
                // Выключенное неиспользованное — не «живое» значение, массовое удаление его не трогает.
                CreateVariant(104, "Выключенное неиспользованное", wasEverUsed: false, isActive: false),
            ];
        });
        var field = mock.Project.ProjectFields.Single(f => f.ProjectFieldId == fieldInfo.Id.ProjectFieldId);
        var fieldGroup = AddSpecialGroup(field, "Поле");
        var unusedGroup = AddSpecialGroup(field.DropdownValues.Single(v => v.ProjectFieldDropdownValueId == 100), fieldGroup, "Неиспользованное 1");
        var usedGroup = AddSpecialGroup(field.DropdownValues.Single(v => v.ProjectFieldDropdownValueId == 101), fieldGroup, "Использованное");
        var service = CreateService(mock.Master.UserId);

        var deleted = await service.DeleteUnusedFieldValueVariants(fieldInfo.Id);

        deleted.ShouldBe(2);
        field.DropdownValues.Select(v => v.ProjectFieldDropdownValueId).ShouldBe([101, 103, 104], ignoreOrder: true);
        field.DropdownValues.Single(v => v.ProjectFieldDropdownValueId == 101).IsActive.ShouldBeTrue();
        mock.Project.CharacterGroups.ShouldNotContain(unusedGroup);
        mock.Project.CharacterGroups.ShouldContain(usedGroup);
        usedGroup.IsActive.ShouldBeTrue();
        unitOfWork.SaveChangesCallCount.ShouldBe(1);
        Result.UnsortedFields.Single(f => f.Id == fieldInfo.Id).Variants
            .Select(v => v.Id.ProjectFieldVariantId)
            .ShouldBe([101, 103, 104], ignoreOrder: true);
    }

    [Fact]
    public async Task DeleteUnusedFieldValueVariants_AllUsed_DeletesNothing()
    {
        var fieldInfo = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.Dropdown;
            f.DropdownValues = [CreateVariant(100, "Использованное", wasEverUsed: true)];
        });
        var field = mock.Project.ProjectFields.Single(f => f.ProjectFieldId == fieldInfo.Id.ProjectFieldId);
        var service = CreateService(mock.Master.UserId);

        var deleted = await service.DeleteUnusedFieldValueVariants(fieldInfo.Id);

        deleted.ShouldBe(0);
        field.DropdownValues.Single().IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task DeleteUnusedFieldValueVariants_ByPlayer_Throws_AndDoesNotSave()
    {
        var fieldInfo = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.Dropdown;
            f.DropdownValues = [CreateVariant(100, "Неиспользованное", wasEverUsed: false)];
        });
        var service = CreateService(mock.Player.UserId);

        await Should.ThrowAsync<NoAccessToProjectException>(
            () => service.DeleteUnusedFieldValueVariants(fieldInfo.Id));

        unitOfWork.SaveChangesCallCount.ShouldBe(0);
        mock.Project.ProjectFields.Single(f => f.ProjectFieldId == fieldInfo.Id.ProjectFieldId)
            .DropdownValues.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task MoveField_WithoutSpecialGroup_DoesNotThrow()
    {
        var field1 = mock.AddField(f => f.FieldType = ProjectFieldType.String);
        var field2 = mock.AddField(f => f.FieldType = ProjectFieldType.String);
        mock.Project.Details.FieldsOrdering = $"{field1.Id.ProjectFieldId},{field2.Id.ProjectFieldId}";

        var service = CreateService(mock.Master.UserId);

        await Should.NotThrowAsync(() => service.MoveField(ProjectId.Value, field1.Id.ProjectFieldId, direction: 1));
    }

    private static CreateFieldValueVariantRequest CreateVariantRequest(ProjectFieldIdentification fieldId)
        => new(fieldId, "Вариант", description: null, masterDescription: null, programmaticValue: null, price: 0, playerSelectable: true, timeSlotOptions: null);

    // Форма варианта открывается по прямой ссылке для любого поля (#6849)
    [Theory]
    [InlineData(ProjectFieldType.String)]
    [InlineData(ProjectFieldType.Checkbox)]
    [InlineData(ProjectFieldType.ScheduleAuthorField)]
    public async Task CreateFieldValueVariant_FieldWithoutValueList_Throws(ProjectFieldType fieldType)
    {
        var field = mock.AddField(f => f.FieldType = fieldType);
        var service = CreateService(mock.Master.UserId);

        await Should.ThrowAsync<FieldHasNoValueListException>(
            () => service.CreateFieldValueVariant(CreateVariantRequest(field.Id)));

        mock.Project.ProjectFields.Single(f => f.ProjectFieldId == field.Id.ProjectFieldId).DropdownValues.ShouldBeEmpty();
        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateFieldValueVariants_FieldWithoutValueList_Throws()
    {
        var field = mock.AddField(f => f.FieldType = ProjectFieldType.String);
        var service = CreateService(mock.Master.UserId);

        await Should.ThrowAsync<FieldHasNoValueListException>(
            () => service.CreateFieldValueVariants(field.Id, "Первый\nВторой"));

        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateFieldValueVariant_Dropdown_AddsVariant()
    {
        var field = mock.AddField(f => f.FieldType = ProjectFieldType.Dropdown);
        var service = CreateService(mock.Master.UserId);

        _ = await service.CreateFieldValueVariant(CreateVariantRequest(field.Id));

        Result.GetFieldById(field.Id).Variants.ShouldHaveSingleItem().Label.ShouldBe("Вариант");
    }

    private static CreateTimeSlotVariantsRequest CreateTimeSlotsRequest(ProjectFieldIdentification fieldId, TimeOnly end)
        => new(fieldId, "Зал", new DateOnly(2026, 7, 10), new TimeOnly(10, 0), end, TimeSlotInMinutes: 50, BreakInMinutes: 10);

    [Fact]
    public async Task CreateTimeSlotVariants_CreatesSlotsWithOptions()
    {
        var field = mock.AddField(f => f.FieldType = ProjectFieldType.ScheduleTimeSlotField);
        var service = CreateService(mock.Master.UserId);

        await service.CreateTimeSlotVariants(CreateTimeSlotsRequest(field.Id, new TimeOnly(12, 0)));

        var variants = Result.TimeSlotField.ShouldNotBeNull().Variants.Cast<TimeSlotFieldVariant>().ToList();
        variants.Select(v => v.Label).ShouldBe(["Зал 10:00–10:50", "Зал 11:00–11:50"]);
        // Проект по умолчанию в Europe/Moscow
        variants[1].StartTime.ShouldBe(new DateTimeOffset(2026, 7, 10, 11, 0, 0, TimeSpan.FromHours(3)));
        variants.ShouldAllBe(v => v.TimeSlotOptions.TimeSlotInMinutes == 50);
        unitOfWork.SaveChangesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task CreateTimeSlotVariants_NotTimeSlotField_Throws()
    {
        var field = mock.AddField(f => f.FieldType = ProjectFieldType.Dropdown);
        var service = CreateService(mock.Master.UserId);

        await Should.ThrowAsync<ArgumentException>(
            () => service.CreateTimeSlotVariants(CreateTimeSlotsRequest(field.Id, new TimeOnly(12, 0))));

        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>
    /// Начало у края диапазона DateTime ломает загрузку метаданных проекта — такое не сохраняем
    /// </summary>
    [Fact]
    public async Task CreateTimeSlotVariants_YearOutOfRange_Throws()
    {
        var field = mock.AddField(f => f.FieldType = ProjectFieldType.ScheduleTimeSlotField);
        var service = CreateService(mock.Master.UserId);

        await Should.ThrowAsync<ArgumentException>(
            () => service.CreateTimeSlotVariants(new(field.Id, "Зал", new DateOnly(1, 1, 1), new TimeOnly(0, 0), new TimeOnly(2, 0), TimeSlotInMinutes: 50, BreakInMinutes: 10)));

        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateTimeSlotVariants_NoSlotFits_Throws()
    {
        var field = mock.AddField(f => f.FieldType = ProjectFieldType.ScheduleTimeSlotField);
        var service = CreateService(mock.Master.UserId);

        await Should.ThrowAsync<ArgumentException>(
            () => service.CreateTimeSlotVariants(CreateTimeSlotsRequest(field.Id, new TimeOnly(10, 30))));

        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    private static ProjectFieldDropdownValue CreateTimeSlotVariant(int id, string label, int? startHour)
    {
        var variant = CreateVariant(id, label, wasEverUsed: false);
        variant.ProgrammaticValue = startHour is { } hour
            ? new TimeSlotOptions(new DateTime(2026, 7, 10, hour, 0, 0), 50).ToJson()
            : null;
        return variant;
    }

    private ProjectField AddTimeSlotField(params ProjectFieldDropdownValue[] variants)
    {
        var fieldInfo = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.ScheduleTimeSlotField;
            f.DropdownValues = variants;
        });
        var field = mock.Project.ProjectFields.Single(f => f.ProjectFieldId == fieldInfo.Id.ProjectFieldId);
        field.ValuesOrdering = string.Join(",", variants.Select(v => v.ProjectFieldDropdownValueId));
        return field;
    }

    [Fact]
    public async Task SortTimeSlotVariantsByStartTime_SortsByStartThenLabel_InvalidLast()
    {
        var field = AddTimeSlotField(
            CreateTimeSlotVariant(100, "Без времени", startHour: null),
            CreateTimeSlotVariant(101, "Б 12:00", startHour: 12),
            CreateTimeSlotVariant(102, "Вечер", startHour: 18),
            CreateTimeSlotVariant(103, "А 12:00", startHour: 12),
            CreateTimeSlotVariant(104, "Ж утро", startHour: 9));
        field.DropdownValues.Single(v => v.ProjectFieldDropdownValueId == 102).ProgrammaticValue = "не json";
        var service = CreateService(mock.Master.UserId);

        await service.SortTimeSlotVariantsByStartTime(field.GetId());

        field.GetFieldValuesContainer().OrderedItems
            .Select(v => v.ProjectFieldDropdownValueId)
            .ShouldBe([104, 103, 101, 100, 102]);
        unitOfWork.SaveChangesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task SortTimeSlotVariantsByStartTime_SpecialGroupsFollowVariants()
    {
        var late = CreateTimeSlotVariant(100, "А поздно", startHour: 15);
        var early = CreateTimeSlotVariant(101, "Я рано", startHour: 10);
        var field = AddTimeSlotField(late, early);
        var fieldGroup = AddSpecialGroup(field, "Поле");
        var lateGroup = AddSpecialGroup(late, fieldGroup, late.Label);
        var earlyGroup = AddSpecialGroup(early, fieldGroup, early.Label);
        fieldGroup.ChildGroupsOrdering = $"{lateGroup.CharacterGroupId},{earlyGroup.CharacterGroupId}";
        var service = CreateService(mock.Master.UserId);

        await service.SortTimeSlotVariantsByStartTime(field.GetId());

        fieldGroup.GetCharacterGroupsContainer().OrderedItems
            .Select(g => g.CharacterGroupId)
            .ShouldBe([earlyGroup.CharacterGroupId, lateGroup.CharacterGroupId]);
    }

    [Fact]
    public async Task SortTimeSlotVariantsByStartTime_NotTimeSlotField_Throws()
    {
        var field = mock.AddField(f => f.FieldType = ProjectFieldType.Dropdown);
        var service = CreateService(mock.Master.UserId);

        await Should.ThrowAsync<ArgumentException>(
            () => service.SortTimeSlotVariantsByStartTime(field.Id));

        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    private ProjectFieldInfo AddDropdownField(bool fieldUsed, bool variantUsed)
        => mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.Dropdown;
            f.WasEverUsed = fieldUsed;
            f.DropdownValues =
            [
                CreateVariant(100, "Выбранное", wasEverUsed: variantUsed),
                CreateVariant(101, "Невыбранное", wasEverUsed: false),
            ];
        });

    /// <summary>
    /// Отметку ставит побочный эффект сохранения полей, а поля сохраняет и игрок — прав мастера
    /// на поля у него нет.
    /// </summary>
    [Fact]
    public async Task MarkFieldsUsedIfNotUsedYet_ByPlayer_MarksFieldAndSelectedVariant()
    {
        var fieldInfo = AddDropdownField(fieldUsed: false, variantUsed: false);
        var service = CreateService(mock.Player.UserId);

        await service.MarkFieldsUsedIfNotUsedYet(new FieldLayerContainer(mock.ProjectInfo, new Dictionary<int, string?>
        {
            [fieldInfo.Id.ProjectFieldId] = "100",
        }));

        var field = mock.Project.ProjectFields.Single(f => f.ProjectFieldId == fieldInfo.Id.ProjectFieldId);
        field.WasEverUsed.ShouldBeTrue();
        field.DropdownValues.Single(v => v.ProjectFieldDropdownValueId == 100).WasEverUsed.ShouldBeTrue();
        field.DropdownValues.Single(v => v.ProjectFieldDropdownValueId == 101).WasEverUsed.ShouldBeFalse();
        // Кэш обновлён — следующая страница в том же запросе увидит поле использованным.
        Result.GetFieldById(fieldInfo.Id).WasEverUsed.ShouldBeTrue();
        // Служебная отметка — не правка поля: автором правки игрок не становится.
        field.UpdatedById.ShouldNotBe(mock.Player.UserId);
    }

    /// <summary>Поле использовано раньше, а выбранное значение — впервые: отмечать всё равно надо.</summary>
    [Fact]
    public async Task MarkFieldsUsedIfNotUsedYet_FieldUsedButVariantNot_MarksVariant()
    {
        var fieldInfo = AddDropdownField(fieldUsed: true, variantUsed: false);
        var service = CreateService(mock.Player.UserId);

        await service.MarkFieldsUsedIfNotUsedYet(new FieldLayerContainer(mock.ProjectInfo, new Dictionary<int, string?>
        {
            [fieldInfo.Id.ProjectFieldId] = "100",
        }));

        mock.Project.ProjectFields.Single(f => f.ProjectFieldId == fieldInfo.Id.ProjectFieldId)
            .DropdownValues.Single(v => v.ProjectFieldDropdownValueId == 100).WasEverUsed.ShouldBeTrue();
    }

    [Fact]
    public async Task MarkFieldsUsedIfNotUsedYet_AllAlreadyUsed_DoesNotSave()
    {
        var fieldInfo = AddDropdownField(fieldUsed: true, variantUsed: true);
        var service = CreateService(mock.Player.UserId);

        await service.MarkFieldsUsedIfNotUsedYet(new FieldLayerContainer(mock.ProjectInfo, new Dictionary<int, string?>
        {
            [fieldInfo.Id.ProjectFieldId] = "100",
        }));

        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>
    /// Форма редактирования присылает все поля, в том числе пустые: пустое поле использованным не
    /// становится, иначе первое же сохранение отметило бы все поля проекта.
    /// </summary>
    [Fact]
    public async Task MarkFieldsUsedIfNotUsedYet_EmptyValue_DoesNotMark()
    {
        var fieldInfo = AddDropdownField(fieldUsed: false, variantUsed: false);
        var service = CreateService(mock.Player.UserId);

        await service.MarkFieldsUsedIfNotUsedYet(new FieldLayerContainer(mock.ProjectInfo, new Dictionary<int, string?>
        {
            [fieldInfo.Id.ProjectFieldId] = null,
        }));

        unitOfWork.SaveChangesCallCount.ShouldBe(0);
        mock.Project.ProjectFields.Single(f => f.ProjectFieldId == fieldInfo.Id.ProjectFieldId).WasEverUsed.ShouldBeFalse();
    }

    /// <summary>
    /// #6407: поле из сетки ролей, сохранённой до пометки WasEverUsed, не стирается насовсем, а выключается —
    /// сетка показывает его, пока мастер не уберёт его из настроек.
    /// </summary>
    [Fact]
    public async Task DeleteField_UsedInRolesList_DeactivatesInsteadOfRemoving()
    {
        var fieldInfo = mock.AddField(f => f.FieldName = "Из сетки");
        mock.Project.ProjectRolesLists.Add(new DataModel.ProjectRolesList
        {
            Project = mock.Project,
            ProjectId = mock.Project.ProjectId,
            ProjectRolesListId = 1,
            Name = "Сетка",
            FieldIds = [fieldInfo.Id.ProjectFieldId],
        });
        mock.ReInitProjectInfo();

        await CreateService(mock.Master.UserId).DeleteField(ProjectId, fieldInfo.Id.ProjectFieldId);

        var field = mock.Project.ProjectFields.Single(f => f.ProjectFieldId == fieldInfo.Id.ProjectFieldId);
        field.IsActive.ShouldBeFalse();
        field.WasEverUsed.ShouldBeTrue();
    }
}
