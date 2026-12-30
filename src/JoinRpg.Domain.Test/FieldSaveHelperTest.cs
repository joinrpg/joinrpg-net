using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain.CharacterFields;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using Xunit.Abstractions;

namespace JoinRpg.Domain.Test;

public class FieldSaveHelperTest
{
    private MockedProject _original = null!; // Should be initialized per fact
    private readonly ITestOutputHelper testOutputHelper;

    public FieldSaveHelperTest(ITestOutputHelper testOutputHelper)
    {
        this.testOutputHelper = testOutputHelper;
    }

    private class MockedFieldSaveHelper(ITestOutputHelper testOutputHelper) : FieldSaveHelper(new MockedFieldDefaultValueGenerator(), new XUnitLogger<FieldSaveHelper>(testOutputHelper))
    {
        // Тестам удобно задавать поля словарём — в проде его превращает в слой граница
        // (форма портала, XGameApi). Перегрузки держат тесты неизменными, чтобы они остались
        // честным оракулом поведения при переходе на FieldLayerContainer.
        public FieldChanges SaveCharacterFields(
            int currentUserId, Claim claim, Dictionary<int, string?> fields, ProjectInfo projectInfo)
            => SaveCharacterFields(currentUserId, claim, new FieldLayerContainer(projectInfo, fields), projectInfo);

        public FieldChanges SaveCharacterFields(
            int currentUserId, Character character, Dictionary<int, string?> fields, ProjectInfo projectInfo)
            => SaveCharacterFields(currentUserId, character, new FieldLayerContainer(projectInfo, fields), projectInfo);
    }

    private MockedFieldSaveHelper InitFieldSaveHelper() => new MockedFieldSaveHelper(testOutputHelper);

    [Fact]
    public void SaveOnAddTest()
    {
        _original = new MockedProject();

        var mock = new MockedProject();
        var claim = mock.CreateClaim(mock.Character, mock.Player);
        // ReSharper disable once MustUseReturnValue
        _ = InitFieldSaveHelper().SaveCharacterFields(
            mock.Player.UserId,
            claim,
            new Dictionary<int, string?>()
            {
                {mock.CharacterFieldInfo.Id.ProjectFieldId, "test"},
            },
            mock.ProjectInfo);
        mock.Character.JsonData
            .ShouldBe(_original.Character.JsonData,
                "Adding claim should not modify any character fields");

        mock.Character.ParentCharacterGroupIds.ShouldBe(
            mock.Character.ParentCharacterGroupIds,
            "Adding claim should not modify any character groups");

        claim.JsonData.ShouldBe($"{{\"{mock.CharacterFieldInfo.Id.ProjectFieldId}\":\"test\"}}");
    }

    /// <summary>
    /// Значение, введённое игроком, должно победить значение из шаблона — даже если поле публичное,
    /// то есть видно слою персонажа и в неутверждённой заявке.
    /// </summary>
    [Fact]
    public void PublicFieldValueFromPlayerShouldOverrideTemplateValue()
    {
        var mock = new MockedProject();
        var field = mock.AddField(f =>
        {
            f.FieldName = "Публичное, игрок может менять";
            f.FieldType = ProjectFieldType.String;
            f.FieldBoundTo = FieldBoundTo.Character;
            f.IsPublic = true;
            f.CanPlayerView = true;
            f.EditAccess = ProjectFieldEditAccess.Player;
            f.ValidForNpc = true;
            f.ValuesOrdering = "";
        });

        mock.AssignFieldValues(mock.Character, new FieldWithValue(field, "ValueFromTemplate"));

        var claim = mock.CreateClaim(mock.Character, mock.Player);

        _ = InitFieldSaveHelper().SaveCharacterFields(
            mock.Player.UserId,
            claim,
            new Dictionary<int, string?>
            {
                { field.Id.ProjectFieldId, "ValueFromPlayer" },
            },
            mock.ProjectInfo);

        claim.GetSingleField(mock.ProjectInfo, field.Id)!.Value.ShouldBe("ValueFromPlayer");
    }

    /// <summary>
    /// Результат сохранения должен нести значение ДО изменения: на нём строятся письма и
    /// комментарии «поле изменено с X на Y».
    /// </summary>
    [Fact]
    public void SaveResultShouldKeepPreviousValue()
    {
        var mock = new MockedProject();
        mock.AssignFieldValues(mock.Character, new FieldWithValue(mock.CharacterFieldInfo, "OldValue"));

        var changed = InitFieldSaveHelper().SaveCharacterFields(
            mock.Master.UserId,
            mock.Character,
            new Dictionary<int, string?>
            {
                { mock.CharacterFieldInfo.Id.ProjectFieldId, "NewValue" },
            },
            mock.ProjectInfo);

        changed.OriginalMerged.GetValue(mock.CharacterFieldInfo).ShouldBe("OldValue");
        changed.Changes.GetValue(mock.CharacterFieldInfo).ShouldBe("NewValue");

        // Прежний слой полный, изменения — нет.
        changed.OriginalMerged.LayerData.Keys.ShouldBe(mock.ProjectInfo.SortedFields.Select(f => f.Id), ignoreOrder: true);
        changed.Changes.LayerData.Count.ShouldBeLessThan(changed.OriginalMerged.LayerData.Count);
    }

    /// <summary>
    /// Поле очистили, и в том же сохранении сработало значение по умолчанию (пин-код): в результате должно остаться
    /// исходное значение, а не промежуточное пустое.
    /// </summary>
    [Fact]
    public void ClearedFieldWithDefault_ShouldKeepOriginalPreviousValue()
    {
        var changed = ClearFieldWithDefault("1234", defaultValue: "5678");

        var field = changed.Changes.LayerData.Values.ShouldHaveSingleItem();
        field.Value.ShouldBe("5678");
        changed.OriginalMerged.GetValue(field.Field).ShouldBe("1234");
    }

    /// <summary>Значение по умолчанию вернуло то, что было (поле-имя), — поле не изменилось.</summary>
    [Fact]
    public void ClearedFieldWithSameDefault_ShouldNotBeReportedAsChanged()
        => ClearFieldWithDefault("Вася", defaultValue: "Вася").Changes.LayerData.ShouldBeEmpty();

    private FieldChanges ClearFieldWithDefault(string oldValue, string defaultValue)
    {
        var mock = new MockedProject();
        var field = mock.CreateField("С умолчанием");
        mock.AssignFieldValues(mock.Character, new FieldWithValue(field, oldValue));

        var helper = new FieldSaveHelper(
            new SingleFieldDefaultValueGenerator(field.Id, defaultValue),
            new XUnitLogger<FieldSaveHelper>(testOutputHelper));

        return helper.SaveCharacterFields(
            mock.Master.UserId,
            mock.Character,
            new FieldLayerContainer(mock.ProjectInfo, new Dictionary<int, string?> { { field.Id.ProjectFieldId, null } }),
            mock.ProjectInfo);
    }

    private class SingleFieldDefaultValueGenerator(ProjectFieldIdentification fieldId, string defaultValue) : IFieldDefaultValueGenerator
    {
        public string? CreateDefaultValue(ProjectFieldInfo field, FieldDefaultValueContext context)
            => field.Id == fieldId ? defaultValue : null;
    }

    [Fact]
    public void TryToChangeMasterOnlyFieldOnAdd()
    {
        _original = new MockedProject();
        var mock = new MockedProject();

        _ = Should.Throw<NoAccessToProjectException>(() =>
              InitFieldSaveHelper().SaveCharacterFields(
                  mock.Player.UserId,
                  mock.CreateClaim(mock.Character, mock.Player),
                  new Dictionary<int, string?>()
                  {
                    {mock.MasterOnlyFieldInfo.Id.ProjectFieldId, "test"},
                  },
                  mock.ProjectInfo));
    }

    [Fact]
    public void ApprovedClaimHiddenChangeTest()
    {
        _original = new MockedProject();
        var mock = new MockedProject();
        var claim = mock.CreateApprovedClaim(mock.Character, mock.Player);

        var publicField = new FieldWithValue(mock.PublicFieldInfo, "Public");

        mock.AssignFieldValues(claim, publicField);

        _ = InitFieldSaveHelper().SaveCharacterFields(
            mock.Player.UserId,
            claim,
            new Dictionary<int, string?>()
            {
                {mock.HideForUnApprovedClaimInfo.Id.ProjectFieldId, "test"},
                {mock.CharacterFieldInfo.Id.ProjectFieldId, null},
            }, mock.ProjectInfo);

        mock.Character.JsonData.ShouldBe(
            $$"""{"{{mock.HideForUnApprovedClaimInfo.Id.ProjectFieldId}}":"test","{{mock.PublicFieldInfo.Id.ProjectFieldId}}":"Public"}""");
        ShouldBeTestExtensions.ShouldBe(claim.JsonData, "{}");
    }

    [Fact]
    public void MasterHiddenChangeTest()
    {
        _original = new MockedProject();
        var mock = new MockedProject();
        var publicField = new FieldWithValue(mock.PublicFieldInfo, "Public");
        mock.AssignFieldValues(mock.Character, publicField);
        _ = InitFieldSaveHelper().SaveCharacterFields(
            mock.Master.UserId,
            mock.Character,
            new Dictionary<int, string?>()
            {
                {mock.HideForUnApprovedClaimInfo.Id.ProjectFieldId, "test"},
                {mock.CharacterFieldInfo.Id.ProjectFieldId, null},
            },
            mock.ProjectInfo);

        mock.Character.JsonData.ShouldBe(
            $$"""{"{{mock.HideForUnApprovedClaimInfo.Id.ProjectFieldId}}":"test","{{mock.PublicFieldInfo.Id.ProjectFieldId}}":"Public"}""");
    }

    [Fact]
    public void ApprovedClaimChangeTest()
    {
        _original = new MockedProject();
        var mock = new MockedProject();
        var claim = mock.CreateApprovedClaim(mock.Character, mock.Player);

        _ = InitFieldSaveHelper().SaveCharacterFields(
            mock.Player.UserId,
            claim,
            new Dictionary<int, string?>()
            {
                {mock.CharacterFieldInfo.Id.ProjectFieldId, "test"},
            }, mock.ProjectInfo);

        mock.Character.JsonData.ShouldBe($$"""{"{{mock.CharacterFieldInfo.Id.ProjectFieldId}}":"test"}""");

        ShouldBeTestExtensions.ShouldBe(claim.JsonData, "{}");
    }

    [Fact]
    public void ApprovedClaimSaveShouldPreserveMasterOnlyValueInvisibleToPlayer()
    {
        _original = new MockedProject();
        var mock = new MockedProject();
        var claim = mock.CreateApprovedClaim(mock.Character, mock.Player);

        // На персонаже уже стоит значение master-only поля, недоступного игроку на просмотр
        mock.AssignFieldValues(mock.Character, new FieldWithValue(mock.MasterOnlyFieldInfo, "master-secret"));

        // Игрок редактирует своё поле в подтверждённой заявке
        _ = InitFieldSaveHelper().SaveCharacterFields(
            mock.Player.UserId,
            claim,
            new Dictionary<int, string?>()
            {
                {mock.CharacterFieldInfo.Id.ProjectFieldId, "player-value"},
            }, mock.ProjectInfo);

        // master-only значение не должно потеряться при сохранении (чтение без view-фильтрации)
        mock.Character.JsonData.ShouldContain("master-secret");
        mock.Character.JsonData.ShouldContain("player-value");
    }

    [Fact]
    public void UnapprovedClaimSaveShouldNotLeakMasterOnlyCharacterValueIntoClaim()
    {
        _original = new MockedProject();
        var mock = new MockedProject();

        // На персонаже стоит значение master-only поля
        mock.AssignFieldValues(mock.Character, new FieldWithValue(mock.MasterOnlyFieldInfo, "master-secret"));

        var claim = mock.CreateClaim(mock.Character, mock.Player);

        _ = InitFieldSaveHelper().SaveCharacterFields(
            mock.Player.UserId,
            claim,
            new Dictionary<int, string?>()
            {
                {mock.CharacterFieldInfo.Id.ProjectFieldId, "player-value"},
            }, mock.ProjectInfo);

        // master-only значение персонажа не должно утечь в JSON заявки (PublicOnly унаследованного слоя сохранён)
        claim.JsonData.ShouldNotContain("master-secret");
        claim.JsonData.ShouldContain("player-value");
    }

    /// <summary>
    /// Поля заявки читаются только из её слоя, поэтому такое же значение, оказавшееся в данных персонажа, — не повод
    /// считать поле унаследованным и не писать его в заявку.
    /// </summary>
    [Fact]
    public void UnapprovedClaimSaveShouldKeepClaimFieldEqualToValueInCharacter()
    {
        var mock = new MockedProject();
        var claimField = mock.AddField(f =>
        {
            f.FieldName = "Поле заявки";
            f.FieldBoundTo = FieldBoundTo.Claim;
            f.IsPublic = true;
            f.CanPlayerView = true;
        });
        var claim = mock.CreateClaim(mock.Character, mock.Player);
        mock.AssignFieldValues(mock.Character, new FieldWithValue(claimField, "same"));
        mock.AssignFieldValues(claim, new FieldWithValue(claimField, "same"));

        _ = InitFieldSaveHelper().SaveCharacterFields(mock.Player.UserId, claim, new Dictionary<int, string?>(), mock.ProjectInfo);

        claim.JsonData.ShouldBe($$"""{"{{claimField.Id.ProjectFieldId}}":"same"}""");
    }

    [Fact]
    public void MovedClaimApprovalShouldNotLeakOldCharacterFieldValueIntoNewCharacter()
    {
        // Регрессия: подали заявку на персонажа A (у него уже стоит значение поля) -> переместили
        // заявку на персонажа B -> приняли заявку. До фикса значение поля персонажа A (в т.ч.
        // "специальных" полей имени/описания, см. FieldLayerContainer.GetCharacterDescription)
        // утекало в Claim.JsonData при подаче заявки и затем перезаписывало персонажа B при принятии.
        _original = new MockedProject();
        var mock = new MockedProject();

        // Поле должно быть публичным (как обычно настроены "специальные" поля имени/описания персонажа),
        // иначе PublicOnly()-фильтр CharacterLayer в SaveToClaimOnlyStrategy отсечёт его ещё до бага.
        mock.AssignFieldValues(mock.Character, new FieldWithValue(mock.PublicFieldInfo, "OldCharacterValue"));

        var claim = mock.CreateClaim(mock.Character, mock.Player);

        // Игрок подаёт заявку, не трогая это поле явно
        _ = InitFieldSaveHelper().SaveCharacterFields(
            mock.Player.UserId,
            claim,
            new Dictionary<int, string?>(),
            mock.ProjectInfo);

        var characterB = mock.CreateCharacter("CharacterB");

        // Мастер перемещает заявку на другого персонажа (JoinRpg.Services.Impl.Claims.ClaimServiceImpl.MoveByMaster
        // меняет только claim.Character/CharacterId, Claim.JsonData не трогает)
        claim.Character = characterB;
        claim.CharacterId = characterB.CharacterId;

        claim.ClaimStatus = ClaimStatus.Approved;
        characterB.ApprovedClaim = claim;
        characterB.ApprovedClaimId = claim.ClaimId;

        _ = InitFieldSaveHelper().SaveCharacterFields(
            mock.Player.UserId,
            claim,
            new Dictionary<int, string?>(),
            mock.ProjectInfo);

        characterB.JsonData.ShouldNotContain("OldCharacterValue");
    }

    [Fact]
    public void ConditionalFieldChangeTest()
    {
        _original = new MockedProject();
        var mock = new MockedProject();
        var claim = mock.CreateClaim(mock.Character, mock.Player);
        MockedProject.AddCharToGroup(mock.Character, mock.Group);
        var conditionalField = mock.CreateConditionalField();

        _ = InitFieldSaveHelper().SaveCharacterFields(
            mock.Player.UserId,
            claim,
            new Dictionary<int, string?>()
            {
                {conditionalField.Id.ProjectFieldId, "test"},
            },
            mock.ProjectInfo);
        ShouldBeTestExtensions.ShouldBe(claim.JsonData,
            $"{{\"{conditionalField.Id.ProjectFieldId}\":\"test\"}}");
        ShouldBeTestExtensions.ShouldBe(mock.Character.JsonData,
            _original.Character.JsonData,
            "Adding claim should not modify any character fields");
    }


    [Fact]
    public void ConditionalFieldChangeTestForGroup()
    {
        _original = new MockedProject();
        var mock = new MockedProject();
        var claim = mock.CreateClaim(mock.Character, mock.Player);
        MockedProject.AddCharToGroup(mock.Character, mock.Group);
        var conditionalField = mock.CreateConditionalField();

        _ = InitFieldSaveHelper().SaveCharacterFields(
            mock.Player.UserId,
            claim,
            new Dictionary<int, string?>()
            {
                {conditionalField.Id.ProjectFieldId, "test"},
            },
            mock.ProjectInfo);
        ShouldBeTestExtensions.ShouldBe(claim.JsonData,
            $"{{\"{conditionalField.Id.ProjectFieldId}\":\"test\"}}");
        ShouldBeTestExtensions.ShouldBe(mock.Character.JsonData,
            _original.Character.JsonData,
            "Adding claim should not modify any character fields");
    }


    [Fact]
    public void HiddenFieldChangeFailedTest()
    {
        _original = new MockedProject();
        var mock = new MockedProject();
        var claim = mock.CreateClaim(mock.Character, mock.Player);

        _ = Should.Throw<NoAccessToProjectException>(() =>
              InitFieldSaveHelper().SaveCharacterFields(
                  mock.Player.UserId,
                  claim,
                  new Dictionary<int, string?>()
                  {
                    {mock.HideForUnApprovedClaimInfo.Id.ProjectFieldId, "test"},
                  }, mock.ProjectInfo));
    }

    [Fact]
    public void DisableUnapprovedClaimToChangeCharacterTest()
    {
        _original = new MockedProject();
        var mock = new MockedProject();
        var claim = mock.CreateClaim(mock.Character, mock.Player);
        _ = InitFieldSaveHelper().SaveCharacterFields(
            mock.Player.UserId,
            claim,
            new Dictionary<int, string?>()
            {
                {mock.CharacterFieldInfo.Id.ProjectFieldId, "test"},
            }, mock.ProjectInfo);
        ShouldBeTestExtensions.ShouldBe(mock.Character.JsonData,
            _original.Character.JsonData,
            "Adding claim should not modify any character fields");
        mock.Character.ParentCharacterGroupIds.ToList().ShouldBe(_original.Character.ParentCharacterGroupIds.ToList(), "Adding claim should not modify any character groups");
        ShouldBeTestExtensions.ShouldBe(claim.JsonData,
            $"{{\"{mock.CharacterFieldInfo.Id.ProjectFieldId}\":\"test\"}}");
    }

    [Fact]
    public void TryToChangeAnotherUserCharacter()
    {
        _original = new MockedProject();
        var mock = new MockedProject();

        _ = Should.Throw<NoAccessToProjectException>(() =>
              InitFieldSaveHelper().SaveCharacterFields(
                  mock.Player.UserId,
                  mock.Character,
                  new Dictionary<int, string?>()
                  {
                    {mock.CharacterFieldInfo.Id.ProjectFieldId, "test"},
                  }, mock.ProjectInfo));
    }

    [Fact]
    public void TryToSkipMandatoryField()
    {
        _original = new MockedProject();
        var mock = new MockedProject();

        var mandatoryField = mock.CreateField("Mandatory", editAccess: ProjectFieldEditAccess.PlayerAfterApproval, mandatoryStatus: MandatoryStatus.Required);

        var claim = mock.CreateApprovedClaim(mock.Character, mock.Player);

        var exception = Should.Throw<CharacterFieldRequiredException>(() =>
            InitFieldSaveHelper().SaveCharacterFields(
                mock.Player.UserId,
                claim,
                new Dictionary<int, string?>()
                {
                    {mandatoryField.Id.ProjectFieldId, ""},
                }, mock.ProjectInfo));

        exception.FieldName.ShouldBe(mandatoryField.Name);
        exception.CharacterId.ShouldBe(mock.Character.GetId());
    }

    [Fact]
    public void SetMandatoryField()
    {
        _original = new MockedProject();
        var mock = new MockedProject();

        mock.CharacterFieldInfo = mock.CharacterFieldInfo with { MandatoryStatus = MandatoryStatus.Required };

        var claim = mock.CreateApprovedClaim(mock.Character, mock.Player);

        var exception = Should.NotThrow(() =>
            InitFieldSaveHelper().SaveCharacterFields(
                mock.Player.UserId,
                claim,
                new Dictionary<int, string?>()
                {
                    {mock.CharacterFieldInfo.Id.ProjectFieldId, "test"},
                },
                mock.ProjectInfo));

        mock.Character.JsonData.ShouldBe($"{{\"{mock.CharacterFieldInfo.Id.ProjectFieldId}\":\"test\"}}");
    }

    [Fact]
    public void SkipOptionalField()
    {
        _original = new MockedProject();
        var mock = new MockedProject();
        mock.CharacterFieldInfo = mock.CharacterFieldInfo with { MandatoryStatus = MandatoryStatus.Optional };

        var claim = mock.CreateApprovedClaim(mock.Character, mock.Player);

        var exception = Should.NotThrow(() =>
            InitFieldSaveHelper().SaveCharacterFields(
                mock.Player.UserId,
                claim,
                new Dictionary<int, string?>()
                {
                    {mock.CharacterFieldInfo.Id.ProjectFieldId, ""},
                },
                mock.ProjectInfo));

        mock.Character.JsonData.ShouldBe("{}");
    }

    [Fact]
    public void TryToSetHeaderField()
    {
        _original = new MockedProject();
        var mock = new MockedProject();
        var headerField = mock.CreateField("Заголовок", fieldType: ProjectFieldType.Header);

        _ = Should.Throw<FieldCannotHaveValueException>(() =>
            InitFieldSaveHelper().SaveCharacterFields(
                mock.Master.UserId,
                mock.Character,
                new Dictionary<int, string?>()
                {
                    { headerField.Id.ProjectFieldId, "значение" },
                },
                mock.ProjectInfo));
    }

    /// <summary>Право проверяется раньше: название закрытого для игрока поля в отказ не попадает.</summary>
    [Fact]
    public void PlayerSettingHeaderField_IsRefusedByAccess()
    {
        var mock = new MockedProject();
        var headerField = mock.CreateField(
            "Заголовок", editAccess: ProjectFieldEditAccess.MasterOnly, fieldType: ProjectFieldType.Header);
        var claim = mock.CreateClaim(mock.Character, mock.Player);

        _ = Should.Throw<NoAccessToProjectException>(() =>
            InitFieldSaveHelper().SaveCharacterFields(
                mock.Player.UserId,
                claim,
                new Dictionary<int, string?> { { headerField.Id.ProjectFieldId, "значение" } },
                mock.ProjectInfo));
    }

    [Fact]
    public void TryToSetInvalidDropdownValue()
    {
        var mock = new MockedProject();
        const int validVariantId = 100;
        var dropdownField = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.Dropdown;
            f.FieldName = "Поле с вариантами";
            f.DropdownValues =
            [
                new ProjectFieldDropdownValue
                {
                    ProjectFieldDropdownValueId = validVariantId,
                    Label = "Вариант 1",
                    IsActive = true,
                    PlayerSelectable = false,
                    Description = new MarkdownDbValue(),
                    MasterDescription = new MarkdownDbValue(),
                },
            ];
        });

        var exception = Should.Throw<FieldValueInvalidException>(() =>
            InitFieldSaveHelper().SaveCharacterFields(
                mock.Master.UserId,
                mock.Character,
                new Dictionary<int, string?>
                {
                    { dropdownField.Id.ProjectFieldId, "99999" },
                },
                mock.ProjectInfo));

        exception.FieldId.ShouldBe(dropdownField.Id);
        exception.VariantId.ShouldBe(99999);
    }

    [Fact]
    public void SetValidDropdownValue()
    {
        var mock = new MockedProject();
        const int validVariantId = 100;
        var dropdownField = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.Dropdown;
            f.FieldName = "Поле с вариантами";
            f.DropdownValues =
            [
                new ProjectFieldDropdownValue
                {
                    ProjectFieldDropdownValueId = validVariantId,
                    Label = "Вариант 1",
                    IsActive = true,
                    PlayerSelectable = false,
                    Description = new MarkdownDbValue(),
                    MasterDescription = new MarkdownDbValue(),
                },
            ];
        });

        Should.NotThrow(() =>
            InitFieldSaveHelper().SaveCharacterFields(
                mock.Master.UserId,
                mock.Character,
                new Dictionary<int, string?>
                {
                    { dropdownField.Id.ProjectFieldId, validVariantId.ToString() },
                },
                mock.ProjectInfo));

        mock.Character.JsonData.ShouldContain(validVariantId.ToString());
    }

    [Fact]
    public void TryToSetInvalidMultiSelectValue()
    {
        var mock = new MockedProject();
        const int validVariantId = 200;
        var multiSelectField = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.MultiSelect;
            f.FieldName = "Мультивыбор";
            f.DropdownValues =
            [
                new ProjectFieldDropdownValue
                {
                    ProjectFieldDropdownValueId = validVariantId,
                    Label = "Вариант A",
                    IsActive = true,
                    PlayerSelectable = false,
                    Description = new MarkdownDbValue(),
                    MasterDescription = new MarkdownDbValue(),
                },
            ];
        });

        // "200,99999" — первое значение корректное, второе нет
        _ = Should.Throw<FieldValueInvalidException>(() =>
            InitFieldSaveHelper().SaveCharacterFields(
                mock.Master.UserId,
                mock.Character,
                new Dictionary<int, string?>
                {
                    { multiSelectField.Id.ProjectFieldId, $"{validVariantId},99999" },
                },
                mock.ProjectInfo));
    }

    [Fact]
    public void TryToAddInactiveDropdownVariant()
    {
        var mock = new MockedProject();
        const int inactiveVariantId = 101;
        var dropdownField = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.Dropdown;
            f.FieldName = "Поле с вариантами";
            f.DropdownValues =
            [
                new ProjectFieldDropdownValue
                {
                    ProjectFieldDropdownValueId = inactiveVariantId,
                    Label = "Неактивный вариант",
                    IsActive = false,
                    PlayerSelectable = false,
                    Description = new MarkdownDbValue(),
                    MasterDescription = new MarkdownDbValue(),
                },
            ];
        });

        var exception = Should.Throw<FieldValueInvalidException>(() =>
            InitFieldSaveHelper().SaveCharacterFields(
                mock.Master.UserId,
                mock.Character,
                new Dictionary<int, string?>
                {
                    { dropdownField.Id.ProjectFieldId, inactiveVariantId.ToString() },
                },
                mock.ProjectInfo));

        exception.FieldId.ShouldBe(dropdownField.Id);
        exception.VariantId.ShouldBe(inactiveVariantId);
    }

    [Fact]
    public void PreserveExistingInactiveDropdownVariant()
    {
        var mock = new MockedProject();
        const int inactiveVariantId = 101;
        var dropdownField = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.Dropdown;
            f.FieldName = "Поле с вариантами";
            f.DropdownValues =
            [
                new ProjectFieldDropdownValue
                {
                    ProjectFieldDropdownValueId = inactiveVariantId,
                    Label = "Неактивный вариант",
                    IsActive = false,
                    PlayerSelectable = false,
                    Description = new MarkdownDbValue(),
                    MasterDescription = new MarkdownDbValue(),
                },
            ];
        });

        // Предварительно устанавливаем неактивный вариант на персонаже
        mock.AssignFieldValues(mock.Character, new FieldWithValue(dropdownField, inactiveVariantId.ToString()));

        // Сохранение того же неактивного варианта должно работать (он уже был установлен)
        Should.NotThrow(() =>
            InitFieldSaveHelper().SaveCharacterFields(
                mock.Master.UserId,
                mock.Character,
                new Dictionary<int, string?>
                {
                    { dropdownField.Id.ProjectFieldId, inactiveVariantId.ToString() },
                },
                mock.ProjectInfo));

        mock.Character.JsonData.ShouldContain(inactiveVariantId.ToString());
    }

    [Theory]
    [InlineData("Длинное описание", "Длинное описание")]
    // Незаполненное поле описания даёт пустую строку, а не null: так же, как её отдают все
    // читатели Character.Description (они нормализуют `Contents ?? ""`) и доменный CharacterInfo.
    [InlineData(null, "")]
    public void DescriptionFieldShouldBeCopiedToCharacterDescription(string? fieldValue, string expected)
    {
        _original = new MockedProject();
        var mock = new MockedProject();

        var descriptionField = mock.AddField(field =>
        {
            field.FieldName = "Описание персонажа";
            field.FieldType = ProjectFieldType.Text;
            field.FieldBoundTo = FieldBoundTo.Character;
        });
        mock.Project.Details.CharacterDescription =
            mock.Project.ProjectFields.Single(f => f.ProjectFieldId == descriptionField.Id.ProjectFieldId);
        mock.ReInitProjectInfo();

        _ = InitFieldSaveHelper().SaveCharacterFields(
            mock.Master.UserId,
            mock.Character,
            new Dictionary<int, string?> { { descriptionField.Id.ProjectFieldId, fieldValue } },
            mock.ProjectInfo);

        mock.Character.Description.Contents.ShouldBe(expected);
    }

    [Fact]
    public void WithoutDescriptionFieldCharacterDescriptionShouldBeLeftAlone()
    {
        _original = new MockedProject();
        var mock = new MockedProject();

        // В MockedProject поле описания не настроено, поэтому сохранение полей его не трогает.
        mock.Character.Description = new MarkdownDbValue("Написано руками");

        _ = InitFieldSaveHelper().SaveCharacterFields(
            mock.Master.UserId,
            mock.Character,
            new Dictionary<int, string?> { { mock.CharacterFieldInfo.Id.ProjectFieldId, "test" } },
            mock.ProjectInfo);

        mock.Character.Description.Contents.ShouldBe("Написано руками");
    }

    [Fact]
    public void EmptyNameFieldShouldKeepPreviousCharacterName()
    {
        var mock = new MockedProject();
        var nameField = AddCharacterNameField(mock);
        mock.Character.CharacterName = "Прежнее имя";

        _ = InitFieldSaveHelper().SaveCharacterFields(
            mock.Master.UserId,
            mock.Character,
            new Dictionary<int, string?> { { nameField.Id.ProjectFieldId, "" } },
            mock.ProjectInfo);

        mock.Character.CharacterName.ShouldBe("Прежнее имя");
    }

    /// <summary>
    /// Заглушка не строится из CharacterId: до сохранения у нового персонажа он -1 или 0 (#5673).
    /// </summary>
    [Fact]
    public void EmptyNameFieldWithoutPreviousNameShouldGivePlaceholder()
    {
        var mock = new MockedProject();
        var nameField = AddCharacterNameField(mock);
        mock.Character.CharacterName = "";

        _ = InitFieldSaveHelper().SaveCharacterFields(
            mock.Master.UserId,
            mock.Character,
            new Dictionary<int, string?> { { nameField.Id.ProjectFieldId, "" } },
            mock.ProjectInfo);

        ShouldBePlaceholder(mock.Character.CharacterName);
    }

    [Fact]
    public void WithoutNameField_ApprovedClaimGivesPlayerName()
    {
        var mock = new MockedProject();
        var claim = mock.CreateApprovedClaim(mock.Character, mock.Player);
        mock.Character.CharacterName = "Прежнее имя";

        _ = InitFieldSaveHelper().SaveCharacterFields(
            mock.Master.UserId, claim, new Dictionary<int, string?>(), mock.ProjectInfo);

        mock.Character.CharacterName.ShouldBe(mock.Player.GetDisplayName());
    }

    [Fact]
    public void WithoutNameFieldAndClaim_KeepsPreviousName()
        => SaveWithoutNameFieldAndClaim("Прежнее имя").ShouldBe("Прежнее имя");

    /// <summary><c>null</c> — персонаж только создаётся.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void WithoutNameFieldClaimAndPreviousName_GivesPlaceholder(string? previousName)
        => ShouldBePlaceholder(SaveWithoutNameFieldAndClaim(previousName));

    private string SaveWithoutNameFieldAndClaim(string? previousName)
    {
        var mock = new MockedProject();
        mock.Character.CharacterName = previousName!;

        _ = InitFieldSaveHelper().SaveCharacterFields(
            mock.Master.UserId, mock.Character, new Dictionary<int, string?>(), mock.ProjectInfo);

        return mock.Character.CharacterName;
    }

    private static void ShouldBePlaceholder(string name)
    {
        name.ShouldStartWith("CHAR");
        name.Length.ShouldBe("CHAR".Length + 6);
        name["CHAR".Length..].ShouldAllBe(c => char.IsDigit(c));
    }

    private static ProjectFieldInfo AddCharacterNameField(MockedProject mock)
    {
        var nameField = mock.AddField(field =>
        {
            field.FieldName = "Имя персонажа";
            field.FieldType = ProjectFieldType.String;
            field.FieldBoundTo = FieldBoundTo.Character;
        });
        mock.Project.Details.CharacterNameField =
            mock.Project.ProjectFields.Single(f => f.ProjectFieldId == nameField.Id.ProjectFieldId);
        mock.ReInitProjectInfo();
        return nameField;
    }
}
