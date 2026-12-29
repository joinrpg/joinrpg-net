using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.Domain.CharacterFields;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Services.Impl.Characters;
using JoinRpg.Services.Impl.Projects;
using JoinRpg.Services.Interfaces.Characters;

namespace JoinRpg.Services.Impl.Test.Characters;

/// <summary>
/// Первые юнит-тесты <see cref="CharacterServiceImpl"/> — до миграции на
/// <see cref="ICharacterPropsService"/> (ADR014) их не было вовсе, страховкой служили только
/// интеграционные сценарии на настоящей БД.
/// </summary>
public class CharacterServiceImplTest : Claims.ClaimServiceTestBase
{
    private CharacterServiceImpl CreateService(int? userId = null)
        => new(CreatePropsService(userId), CreateUserFieldValidator(), CreateFieldSetupService(userId));

    private void ArchiveProject()
    {
        mock.Project.Active = false;
        mock.Project.IsAcceptingClaims = false;
        mock.ReInitProjectInfo();
    }

    private AddCharacterRequest AddRequest()
        => new(
            mock.ProjectInfo.ProjectId,
            ParentCharacterGroupIds: [mock.Group.GetId()],
            CharacterTypeInfo.Default(),
            FieldLayerContainer.Empty(mock.ProjectInfo));

    private EditCharacterRequest EditRequest(
        Character character,
        CharacterTypeInfo? typeInfo = null,
        Dictionary<int, string?>? fieldValues = null)
        => new(
            character.GetId(),
            ParentCharacterGroupIds: [mock.Group.GetId()],
            typeInfo ?? CharacterTypeInfo.Default(),
            fieldValues is null
                ? FieldLayerContainer.Empty(mock.ProjectInfo)
                : new FieldLayerContainer(mock.ProjectInfo, fieldValues));

    /// <summary>
    /// Конфигурация «поле B доступно тем, кто выбрал вариант X поля A»: персонаж выбрал вариант и
    /// потому лежит в его спецгруппе, а поле B ограничено этой спецгруппой и обязательно.
    /// </summary>
    private (Character Character, CharacterGroup SpecialGroup, ProjectFieldInfo RestrictedField) SetupCharacterInVariantSpecialGroup()
    {
        var specialGroup = mock.CreateSpecialGroup();
        var character = mock.CreateCharacter("Вася");
        MockedProject.AddCharToGroup(character, specialGroup);

        var (partyField, partyVariant) = mock.AddDropdownFieldWithSpecialGroup("Партия", specialGroup);
        var restrictedField = mock.AddField(f =>
        {
            f.FieldName = "Только для партии";
            f.MandatoryStatus = MandatoryStatus.Required;
            f.CanPlayerView = true;
            f.ValidForNpc = true;
            f.AvailableForCharacterGroupIds = [specialGroup.CharacterGroupId];
        });

        MockedProject.AssignFieldValues(
            character,
            new FieldWithValue(partyField, partyVariant.Id.ProjectFieldVariantId.ToString()));

        return (character, specialGroup, restrictedField);
    }

    [Fact]
    public async Task AddCharacter_SavesOnce_AndReturnsId()
    {
        var before = mock.Project.Characters.Count;

        var id = await CreateService().AddCharacter(AddRequest());

        mock.Project.Characters.Count.ShouldBe(before + 1);
        SaveChangesCallCount.ShouldBe(1);
        id.ProjectId.ShouldBe(mock.ProjectInfo.ProjectId);
    }

    private ProjectFieldInfo AddReadOnlyField(ProjectFieldType type = ProjectFieldType.String) => mock.AddField(f =>
    {
        f.FieldType = type;
        f.FieldName = "Не меняется";
        f.CanPlayerView = true;
        f.EditAccess = ProjectFieldEditAccess.ReadOnly;
    });

    private FieldLayerContainer Layer(ProjectFieldInfo field, string? value)
        => new(mock.ProjectInfo, new Dictionary<int, string?> { [field.Id.ProjectFieldId] = value });

    /// <summary>Первичное заполнение — тоже изменение (ADR037 §2). Пустое значение формы и API — не ошибка.</summary>
    [Theory]
    [InlineData("значение", false)]
    [InlineData("", true)]
    [InlineData(null, true)]
    public async Task AddCharacter_ReadOnlyField_OnlyEmptyAllowed(string? value, bool allowed)
    {
        var field = AddReadOnlyField();
        var before = mock.Project.Characters.Count;
        Task Add() => CreateService().AddCharacter(AddRequest() with { FieldValues = Layer(field, value) });

        if (allowed)
        {
            await Add();
            mock.Project.Characters.Count.ShouldBe(before + 1);
        }
        else
        {
            (await Should.ThrowAsync<FieldReadOnlyException>(Add)).FieldId.ShouldBe(field.Id);
            // Ни персонажа, ни отметки «поле использовано» отдельным сохранением
            SaveChangesCallCount.ShouldBe(0);
            mock.ProjectInfo.GetFieldById(field.Id).WasEverUsed.ShouldBeFalse();
        }
    }

    /// <summary>Копирование проекта переносит значения вместе с персонажами.</summary>
    [Fact]
    public async Task AddCharacter_AllowUnavailable_WritesReadOnlyField()
    {
        var field = AddReadOnlyField();

        await CreateService().AddCharacter(
            AddRequest() with { FieldValues = Layer(field, "значение"), FieldSaveMode = FieldSaveMode.AllowUnavailable });

        FieldLayerContainer.DeserializeFieldLayer(mock.ProjectInfo, mock.Project.Characters.Last().JsonData)
            .GetValue(field).ShouldBe("значение");
        mock.ProjectInfo.GetFieldById(field.Id).WasEverUsed.ShouldBeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChangingReadOnlyField_SavesNothing(bool fromForm)
    {
        var field = AddReadOnlyField();
        var character = mock.CreateCharacter("Вася");
        mock.ReInitProjectInfo();

        await Should.ThrowAsync<FieldReadOnlyException>(() => fromForm
            ? CreateService().EditCharacter(EditRequest(character, fieldValues: new() { [field.Id.ProjectFieldId] = "значение" }))
            : CreateService().SetFields(character.GetId(), Layer(field, "значение")));

        SaveChangesCallCount.ShouldBe(0);
        mock.ProjectInfo.GetFieldById(field.Id).WasEverUsed.ShouldBeFalse();
    }

    /// <summary>Пользователя могли удалить с сайта: неизменившееся значение проверять не нужно.</summary>
    [Fact]
    public async Task SetFields_SameUserInReadOnlyField_DoesNotRequireUserToExist()
    {
        const string UnknownUser = "100500";
        var field = AddReadOnlyField(ProjectFieldType.UserLink);
        var character = mock.CreateCharacter("Вася");
        MockedProject.AssignFieldValues(character, new FieldWithValue(field, UnknownUser));
        mock.ReInitProjectInfo();

        await CreateService().SetFields(character.GetId(), Layer(field, UnknownUser));

        SaveChangesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task AddCharacter_WithoutRights_Throws_AndDoesNotSave()
    {
        await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId).AddCharacter(AddRequest()));

        SaveChangesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task AddCharacter_OnArchivedProject_Throws()
    {
        ArchiveProject();

        await Should.ThrowAsync<ProjectDeactivatedException>(
            () => CreateService().AddCharacter(AddRequest()));

        SaveChangesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task EditCharacter_SavesOnce_AndMarksChanged()
    {
        var character = mock.CreateCharacter("Вася");
        mock.ReInitProjectInfo();

        await CreateService().EditCharacter(EditRequest(character));

        SaveChangesCallCount.ShouldBe(1);
        character.UpdatedById.ShouldBe(mock.Master.UserId);
    }

    /// <summary>
    /// Регрессия #4937: правка персонажа переписывала группы выбранными мастером — то есть только
    /// обычными, — и на время сохранения персонаж лишался спецгрупп. По ним считается доступность
    /// полей, поэтому обязательное поле, ограниченное спецгруппой варианта, в этом сохранении можно
    /// было молча очистить.
    /// </summary>
    [Fact]
    public async Task EditCharacter_ClearingMandatoryFieldRestrictedToSpecialGroup_Throws()
    {
        var (character, _, restrictedField) = SetupCharacterInVariantSpecialGroup();

        await Should.ThrowAsync<CharacterFieldRequiredException>(
            () => CreateService().EditCharacter(EditRequest(
                character,
                fieldValues: new() { { restrictedField.Id.ProjectFieldId, null } })));

        SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>
    /// Итоговый список групп собирает и пишет само сохранение полей: обычные — выбранные мастером,
    /// спецгруппы — по значениям полей. Сущность до сохранения не трогается, поэтому тест заодно
    /// держит то, что группы вообще доезжают до персонажа.
    /// </summary>
    [Fact]
    public async Task EditCharacter_WritesSelectedGroupsAndKeepsVariantSpecialGroup()
    {
        var (character, specialGroup, _) = SetupCharacterInVariantSpecialGroup();

        await CreateService().EditCharacter(EditRequest(character));

        character.ParentCharacterGroupIds.ShouldBe(
            [mock.Group.CharacterGroupId, specialGroup.CharacterGroupId],
            ignoreOrder: true);
    }

    [Fact]
    public async Task EditCharacter_WithoutRights_Throws_AndDoesNotSave()
    {
        var character = mock.CreateCharacter("Вася");
        mock.ReInitProjectInfo();

        await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId).EditCharacter(EditRequest(character)));

        SaveChangesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task EditCharacter_OnArchivedProject_Throws()
    {
        var character = mock.CreateCharacter("Вася");
        ArchiveProject();

        await Should.ThrowAsync<ProjectDeactivatedException>(
            () => CreateService().EditCharacter(EditRequest(character)));

        SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>
    /// Инвариант «нельзя менять тип персонажа с активными заявками» теперь проверяется по доменному
    /// снимку <see cref="CharacterInfo"/>, а не обходом EF-графа.
    /// </summary>
    [Fact]
    public async Task EditCharacter_ChangingTypeWithActiveClaims_Throws()
    {
        var character = mock.CreateCharacter("Вася");
        mock.CreateClaim(character, mock.Player);
        mock.ReInitProjectInfo();

        var npc = new CharacterTypeInfo(
            CharacterType.NonPlayer, IsHot: false, SlotLimit: null, SlotName: null, CharacterVisibility.Public);

        await Should.ThrowAsync<CharacterTypeChangeWithActiveClaimsException>(
            () => CreateService().EditCharacter(EditRequest(character, npc)));

        SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>
    /// Отметку аудита ставит сам props-сервис, а не вызывающий: операция над персонажем по
    /// определению его меняет. Тест держит это свойство — иначе его легко потерять, молча и
    /// незаметно, при добавлении очередной операции.
    /// </summary>
    [Fact]
    public async Task ChangeCharacter_StampsAudit_EvenWhenLambdaDoesNothing()
    {
        var character = mock.CreateCharacter("Вася");
        mock.ReInitProjectInfo();
        character.UpdatedById = 0;

        await CreatePropsService().ChangeCharacter(
            character.GetId(),
            Permission.CanEditRoles,
            ProjectActiveRequirement.MustBeActive,
            0,
            ctx => { });

        character.UpdatedById.ShouldBe(mock.Master.UserId);
    }

    /// <summary>
    /// Группы новому персонажу проставляет сохранение полей, а не инициализатор сущности.
    /// </summary>
    [Fact]
    public async Task AddCharacter_WritesSelectedGroups()
    {
        var id = await CreateService().AddCharacter(AddRequest());

        var created = mock.Project.Characters.Single(c => c.CharacterId == id.CharacterId);
        created.ParentCharacterGroupIds.ShouldBe([mock.Group.CharacterGroupId]);
    }

    [Fact]
    public async Task AddCharacter_StampsCreationAudit()
    {
        var id = await CreateService().AddCharacter(AddRequest());

        var created = mock.Project.Characters.Single(c => c.CharacterId == id.CharacterId);
        created.CreatedById.ShouldBe(mock.Master.UserId);
        created.UpdatedById.ShouldBe(mock.Master.UserId);
    }

    [Fact]
    public async Task DeleteCharacter_StampsAudit()
    {
        var character = mock.CreateCharacter("Вася");
        mock.ReInitProjectInfo();
        character.UpdatedById = 0;

        await CreateService().DeleteCharacter(new DeleteCharacterRequest(character.GetId()));

        character.UpdatedById.ShouldBe(mock.Master.UserId);
    }

    [Fact]
    public async Task DeleteCharacter_MarksInactive()
    {
        var character = mock.CreateCharacter("Вася");
        mock.ReInitProjectInfo();

        await CreateService().DeleteCharacter(new DeleteCharacterRequest(character.GetId()));

        character.IsActive.ShouldBeFalse();
        SaveChangesCallCount.ShouldBe(1);
    }

    /// <summary>
    /// Удаление мягкое (<c>IsActive = false</c>), поэтому связи с сюжетами сохраняются. Раньше
    /// здесь стояла очистка под <c>CanBePermanentlyDeleted</c>, но эта ветка была мертва.
    /// </summary>
    [Fact]
    public async Task DeleteCharacter_KeepsPlotLinks()
    {
        var character = mock.CreateCharacter("Вася");
        var plot = new PlotElement
        {
            PlotElementId = 1,
            ProjectId = mock.Project.ProjectId,
            Project = mock.Project,
            TargetCharacters = [character],
        };
        character.DirectlyRelatedPlotElements = [plot];
        mock.ReInitProjectInfo();

        await CreateService().DeleteCharacter(new DeleteCharacterRequest(character.GetId()));

        character.IsActive.ShouldBeFalse();
        character.DirectlyRelatedPlotElements.ShouldContain(plot);
    }

    [Fact]
    public async Task DeleteCharacter_WithActiveClaims_Throws()
    {
        var character = mock.CreateCharacter("Вася");
        mock.CreateClaim(character, mock.Player);
        mock.ReInitProjectInfo();

        await Should.ThrowAsync<CharacterHasActiveClaimsException>(
            () => CreateService().DeleteCharacter(new DeleteCharacterRequest(character.GetId())));

        character.IsActive.ShouldBeTrue();
        SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>
    /// Персонажа-шаблон удалять нельзя, и признак берётся из снимка метаданных
    /// (<see cref="ProjectClaimSettings.DefaultTemplate"/>), а не через EF-навигацию (#4987).
    /// </summary>
    [Fact]
    public async Task DeleteCharacter_DefaultTemplate_Throws()
    {
        var character = mock.CreateCharacter("Шаблон");
        mock.Project.Details.DefaultTemplateCharacterId = character.CharacterId;
        mock.ReInitProjectInfo();

        await Should.ThrowAsync<DefaultTemplateCharacterCannotBeDeletedException>(
            () => CreateService().DeleteCharacter(new DeleteCharacterRequest(character.GetId())));

        character.IsActive.ShouldBeTrue();
        SaveChangesCallCount.ShouldBe(0);
    }

    private static CharacterTypeInfo Npc(CharacterVisibility visibility = CharacterVisibility.Private)
        => new(CharacterType.NonPlayer, IsHot: false, SlotLimit: null, SlotName: null, visibility);

    [Fact]
    public async Task SetTypeSettings_ChangesOnlySettings()
    {
        var (character, specialGroup, _) = SetupCharacterInVariantSpecialGroup();
        var groups = character.ParentCharacterGroupIds.ToList();
        var fields = character.JsonData;

        await CreateService().SetTypeSettings(character.GetId(), Npc());

        character.CharacterType.ShouldBe(CharacterType.NonPlayer);
        character.IsPublic.ShouldBeFalse();
        character.IsAcceptingClaims.ShouldBeFalse();
        groups.ShouldContain(specialGroup.CharacterGroupId);
        character.ParentCharacterGroupIds.ShouldBe(groups, ignoreOrder: true);
        character.JsonData.ShouldBe(fields);
        character.UpdatedById.ShouldBe(mock.Master.UserId);
        SaveChangesCallCount.ShouldBe(1);
    }

    /// <summary>Как и форма правки на сайте.</summary>
    [Fact]
    public async Task SetTypeSettings_RestoresDeletedCharacter()
    {
        var character = mock.CreateCharacter("Вася");
        character.IsActive = false;
        mock.ReInitProjectInfo();

        await CreateService().SetTypeSettings(character.GetId(), Npc());

        character.IsActive.ShouldBeTrue();
        character.CharacterType.ShouldBe(CharacterType.NonPlayer);
    }

    /// <summary>В одной лишь удалённой группе восстановленного персонажа не было бы видно в сетке ролей.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SetTypeSettings_RestoredCharacter_LeavesDeletedGroups(bool hasActiveGroup)
    {
        var deletedGroup = mock.CreateCharacterGroup();
        deletedGroup.IsActive = false;
        var activeGroup = mock.CreateCharacterGroup();
        var rootGroup = mock.Project.CharacterGroups.Single(g => g.IsRoot);
        deletedGroup.ParentCharacterGroupIds = [rootGroup.CharacterGroupId];
        activeGroup.ParentCharacterGroupIds = [rootGroup.CharacterGroupId];

        var character = mock.CreateCharacter("Вася");
        character.IsActive = false;
        character.ParentCharacterGroupIds = hasActiveGroup
            ? [deletedGroup.CharacterGroupId, activeGroup.CharacterGroupId]
            : [deletedGroup.CharacterGroupId];
        mock.ReInitProjectInfo();

        await CreateService().SetTypeSettings(character.GetId(), Npc());

        character.ParentCharacterGroupIds.ShouldBe([hasActiveGroup ? activeGroup.CharacterGroupId : rootGroup.CharacterGroupId]);
    }

    [Fact]
    public async Task SetTypeSettings_ChangingTypeWithActiveClaims_Throws()
    {
        var character = mock.CreateCharacter("Вася");
        mock.CreateClaim(character, mock.Player);
        mock.ReInitProjectInfo();

        await Should.ThrowAsync<CharacterTypeChangeWithActiveClaimsException>(
            () => CreateService().SetTypeSettings(character.GetId(), Npc()));

        SaveChangesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task SetTypeSettings_WithApprovedClaim_ChangesVisibility()
    {
        var character = mock.CreateCharacter("Вася");
        var claim = mock.CreateApprovedClaim(character, mock.Player);
        mock.ReInitProjectInfo();

        await CreateService().SetTypeSettings(
            character.GetId(),
            new CharacterTypeInfo(CharacterType.Player, IsHot: false, SlotLimit: null, SlotName: null, CharacterVisibility.PlayerHidden));

        character.HidePlayerForCharacter.ShouldBeTrue();
        character.IsPublic.ShouldBeTrue();
        character.ApprovedClaim.ShouldBeSameAs(claim);
    }

    [Fact]
    public async Task SetTypeSettings_ClosingDefaultTemplate_Throws()
    {
        var character = mock.CreateCharacter("Шаблон");
        mock.Project.Details.DefaultTemplateCharacterId = character.CharacterId;
        mock.ReInitProjectInfo();

        await Should.ThrowAsync<DefaultTemplateMustAcceptClaimsException>(
            () => CreateService().SetTypeSettings(character.GetId(), Npc()));

        SaveChangesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task SetTypeSettings_WithoutRights_Throws_AndDoesNotSave()
    {
        var character = mock.CreateCharacter("Вася");
        mock.ReInitProjectInfo();

        await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateService(mock.Player.UserId).SetTypeSettings(character.GetId(), Npc()));

        SaveChangesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task SetFields_SavesOnce_AndMarksChanged()
    {
        var character = mock.CreateCharacter("Вася");
        mock.ReInitProjectInfo();

        await CreateService().SetFields(character.GetId(), FieldLayerContainer.Empty(mock.ProjectInfo));

        SaveChangesCallCount.ShouldBe(1);
        character.UpdatedById.ShouldBe(mock.Master.UserId);
    }

    /// <summary>
    /// Кэш метаданных обновляется только тогда, когда операция их действительно тронула. Пустой
    /// слой полей ничего не отмечает, значит и пересобирать <c>ProjectInfo</c> незачем.
    /// </summary>
    [Fact]
    public async Task SetFields_WithoutNewFieldUsage_DoesNotPrimeCache()
    {
        var character = mock.CreateCharacter("Вася");
        mock.ReInitProjectInfo();

        await CreateService().SetFields(character.GetId(), FieldLayerContainer.Empty(mock.ProjectInfo));

        metadataRepository.LastPrimed.ShouldBeNull();
    }
}
