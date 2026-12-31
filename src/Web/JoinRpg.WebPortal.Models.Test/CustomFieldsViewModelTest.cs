using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.DataModel.Extensions;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain.Access;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.WebPortal.Models.Test;

public class CustomFieldsViewModelTest
{
    private static MockedProject Mock { get; } = new MockedProject();

    /// <summary>
    /// Директивы (%персонаж, %контакты, %список) разворачиваются только во вводных, в значениях
    /// полей — нет: см. docs/plot/special.rst в joinrpg-docs. Текст должен остаться как есть.
    /// </summary>
    [Fact]
    public void DirectiveInFieldValueIsNotRendered()
    {
        var mock = new MockedProject();
        var markdownField = mock.CreateField("Знакомства", editAccess: ProjectFieldEditAccess.Player, fieldType: ProjectFieldType.Text);
        var target = mock.CreateCharacter("Элендил");
        mock.AssignFieldValues(mock.Character, new FieldWithValue(markdownField, $"%персонаж{target.CharacterId}"));

        var character = mock.GetCharacterInfo(mock.Character);
        var vm = CustomFieldsViewModel.ForCharacter(
            character,
            AccessArgumentsFactory.Create(character, new UserIdentification(mock.Player.UserId)),
            FieldUserLinksLoader.None);

        vm.Field(markdownField)!.DisplayString.ToHtmlString().ShouldBe($"<p>%персонаж{target.CharacterId}</p>");
    }

    /// <summary>
    /// После ошибки форма подачи строится заново по присланным значениям. Вариант, закрытый для игроков, в них
    /// может оказаться только в обход формы — показать его значило бы раскрыть название.
    /// </summary>
    [Fact]
    public void PostedMasterOnlyVariantIsNotShownToPlayer()
    {
        var mock = new MockedProject();
        var field = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.MultiSelect;
            f.FieldName = "Мультивыбор";
            f.FieldBoundTo = FieldBoundTo.Claim;
            f.CanPlayerView = true;
            f.EditAccess = ProjectFieldEditAccess.Player;
            f.DropdownValues = [CreateVariant(100, playerSelectable: true), CreateVariant(101, playerSelectable: false)];
        });
        var characterInfo = mock.GetCharacterInfo(mock.Character);

        var vm = CustomFieldsViewModel.ForAddClaim(
            characterInfo,
            AccessArgumentsFactory.CreateForAdd(characterInfo, new UserIdentification(mock.Player.UserId)).WithoutMasterAccess(),
            FieldUserLinksLoader.None,
            overrideValues: new Dictionary<int, string?> { [field.Id.ProjectFieldId] = "100,101" });

        var shown = vm.Field(field)!.PossibleValueList.ShouldHaveSingleItem();
        shown.ProjectFieldDropdownValueId.ShouldBe(100);
        shown.Selected.ShouldBeTrue();

        static DataModel.ProjectFieldDropdownValue CreateVariant(int id, bool playerSelectable) => new()
        {
            ProjectFieldDropdownValueId = id,
            Label = $"Вариант {id}",
            IsActive = true,
            PlayerSelectable = playerSelectable,
            Description = new DataModel.MarkdownDbValue(),
            MasterDescription = new DataModel.MarkdownDbValue(),
        };
    }

    /// <summary>
    /// Снятый чекбокс форма присылает как «false» (скрытый инпут), отмеченный — как «on,false». После ошибки
    /// форма должна показать то, что выбрал игрок, и не брать взнос за снятый чекбокс.
    /// </summary>
    [Theory]
    [InlineData("false", false, 0)]
    [InlineData("on,false", true, 250)]
    public void PostedCheckboxIsShownAsPosted(string posted, bool expectedSet, int expectedFee)
    {
        var mock = new MockedProject();
        var field = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.Checkbox;
            f.FieldName = "Платный чекбокс";
            f.Price = 250;
            f.FieldBoundTo = FieldBoundTo.Claim;
            f.CanPlayerView = true;
            f.EditAccess = ProjectFieldEditAccess.Player;
        });
        var characterInfo = mock.GetCharacterInfo(mock.Character);

        var vm = CustomFieldsViewModel.ForAddClaim(
            characterInfo,
            AccessArgumentsFactory.CreateForAdd(characterInfo, new UserIdentification(mock.Player.UserId)).WithoutMasterAccess(),
            FieldUserLinksLoader.None,
            overrideValues: new Dictionary<int, string?> { [field.Id.ProjectFieldId] = posted });

        var shown = vm.Field(field).ShouldNotBeNull();
        shown.IsCheckboxSet.ShouldBe(expectedSet);
        shown.Fee.ShouldBe(expectedFee);
        vm.FieldsTotalFee.ShouldBe(expectedFee);
    }

    /// <summary>
    /// Доступность решает сохранённое значение, а не присланное: иначе запрос с id скрытого поля показал бы его.
    /// </summary>
    [Fact]
    public void PostedValueDoesNotRevealUnavailableField()
    {
        var mock = new MockedProject();
        var field = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.String;
            f.FieldName = "Удалённое поле";
            f.FieldBoundTo = FieldBoundTo.Claim;
            f.CanPlayerView = true;
            f.EditAccess = ProjectFieldEditAccess.Player;
            f.IsActive = false;
        });
        var characterInfo = mock.GetCharacterInfo(mock.Character);

        var vm = CustomFieldsViewModel.ForAddClaim(
            characterInfo,
            AccessArgumentsFactory.CreateForAdd(characterInfo, new UserIdentification(mock.Player.UserId)).WithoutMasterAccess(),
            FieldUserLinksLoader.None,
            overrideValues: new Dictionary<int, string?> { [field.Id.ProjectFieldId] = "значение" });

        var shown = vm.Field(field).ShouldNotBeNull();
        shown.CanView.ShouldBeFalse();
        shown.CanEdit.ShouldBeFalse();
    }

    /// <summary>Пустое поле, которое игрок может только смотреть, не показывается с присланным им самим текстом.</summary>
    [Fact]
    public void PostedValueIsNotShownInReadonlyField()
    {
        var mock = new MockedProject();
        var field = mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.String;
            f.FieldName = "Поле мастера";
            f.FieldBoundTo = FieldBoundTo.Claim;
            f.CanPlayerView = true;
            f.EditAccess = ProjectFieldEditAccess.MasterOnly;
        });
        var characterInfo = mock.GetCharacterInfo(mock.Character);

        var vm = CustomFieldsViewModel.ForAddClaim(
            characterInfo,
            AccessArgumentsFactory.CreateForAdd(characterInfo, new UserIdentification(mock.Player.UserId)).WithoutMasterAccess(),
            FieldUserLinksLoader.None,
            overrideValues: new Dictionary<int, string?> { [field.Id.ProjectFieldId] = "значение" });

        var shown = vm.Field(field).ShouldNotBeNull();
        shown.CanView.ShouldBeFalse();
        shown.CanEdit.ShouldBeFalse();
    }

    [Fact]
    public void HideMasterOnlyFieldOnAddClaimTest()
    {
        var vm = CreateForAddClaim(Mock);
        vm.Field(Mock.MasterOnlyFieldInfo)!.CanView.ShouldBeFalse();
    }

    [Fact]
    public void HideUnApprovedFieldOnAddClaimTest()
    {
        var vm = CreateForAddClaim(Mock);
        vm.Field(Mock.HideForUnApprovedClaimInfo)!.CanView.ShouldBeFalse();
    }

    [Fact]
    public void ShowPublicFieldToAnon()
    {
        Mock.AssignFieldValues(Mock.Character,
            new FieldWithValue(Mock.PublicFieldInfo, "1"));

        var character = Mock.GetCharacterInfo(Mock.Character);
        var vm = CustomFieldsViewModel.ForCharacter(
            character,
            AccessArgumentsFactory.Create(character, new UserIdentification(Mock.Player.UserId)),
            FieldUserLinksLoader.None);

        var publicField = vm.Field(Mock.PublicFieldInfo);
        _ = publicField.ShouldNotBeNull();
        publicField.CanView.ShouldBeTrue();
        _ = publicField.Value.ShouldNotBeNull();
    }

    [Fact]
    public void ShowPublicFieldToAnonEvenIfEditDisabled()
    {
        Mock.AssignFieldValues(Mock.Character, new FieldWithValue(Mock.PublicFieldInfo, "1"));

        var character = Mock.GetCharacterInfo(Mock.Character);
        var vm = CustomFieldsViewModel.ForCharacter(
            character,
            AccessArgumentsFactory.Create(character, new UserIdentification(Mock.Player.UserId)) with { EditAllowed = false },
            FieldUserLinksLoader.None);
        var publicField = vm.Field(Mock.PublicFieldInfo);
        _ = publicField.ShouldNotBeNull();
        publicField.CanView.ShouldBeTrue();
    }


    [Fact]
    public void AllowCharactersFieldOnAddClaimTest()
    {
        var vm = CreateForAddClaim(Mock);
        var characterField = vm.Field(Mock.CharacterFieldInfo);

        _ = characterField.ShouldNotBeNull();
        characterField.CanView.ShouldBeFalse();
        characterField.Value.ShouldBeNull();

        characterField.CanEdit.ShouldBeTrue();
    }

    [Fact]
    public void AllowShadowCharacterFieldsTest()
    {
        var mock = new MockedProject();
        var claim = mock.CreateClaim(mock.Character, mock.Player);
        mock.AssignFieldValues(claim, new FieldWithValue(mock.CharacterFieldInfo, "test"));

        var vm = CreateForClaim(mock, claim);

        var characterField = vm.Field(mock.CharacterFieldInfo);

        _ = characterField.ShouldNotBeNull();
        characterField.ShouldBeHidden();
        characterField.Value.ShouldBe("test");

        characterField.ShouldBeEditable();
    }

    [Fact]
    public void DoNotDiscloseOriginalFieldValuesTest()
    {
        var mock = new MockedProject();
        var claim = mock.CreateClaim(mock.Character, mock.Player);

        var vm = CreateForClaim(mock, claim);

        var characterField = vm.Field(mock.CharacterFieldInfo);

        _ = characterField.ShouldNotBeNull();
        characterField.ShouldBeHidden();
        characterField.ShouldNotHaveValue();

        characterField.ShouldBeEditable();
    }

    /// <summary>
    /// Игрок неутверждённой заявки видит только публичные значения персонажа. Непубличное не должно попасть
    /// даже в <see cref="FieldValueViewModel.Value"/>: поле доступно для правки, и форма показала бы его.
    /// </summary>
    [Fact]
    public void UnapprovedClaimShowsOnlyPublicCharacterValues()
    {
        var mock = new MockedProject();
        mock.AssignFieldValues(mock.Character,
            new FieldWithValue(mock.CharacterFieldInfo, "секрет персонажа"),
            new FieldWithValue(mock.PublicFieldInfo, "публичное"));
        var claim = mock.CreateClaim(mock.Character, mock.Player);

        var vm = CreateForClaim(mock, claim);

        var secretField = vm.Field(mock.CharacterFieldInfo).ShouldNotBeNull();
        secretField.ShouldBeHidden();
        secretField.ShouldNotHaveValue();

        var publicField = vm.Field(mock.PublicFieldInfo).ShouldNotBeNull();
        publicField.ShouldBeVisible();
        publicField.Value.ShouldBe("публичное");
    }

    [Fact]
    public void DoNotDiscloseOriginalFieldValuesOnAddTest()
    {
        var mock = new MockedProject();

        // Права считаем по тому же моку, что и вьюмодель: раньше тут стоял мок из поля класса.
        var vm = CreateForAddClaim(mock);

        var characterField = vm.Field(mock.CharacterFieldInfo);

        _ = characterField.ShouldNotBeNull();
        characterField.ShouldBeHidden();
        characterField.ShouldNotHaveValue();

        characterField.ShouldBeEditable();
    }


    [Fact]
    public void AllowCharactersFieldOnAddClaimForCharacterTest()
    {
        var character = Mock.GetCharacterInfo(Mock.Character);
        var vm = CustomFieldsViewModel.ForCharacter(
            character,
            AccessArgumentsFactory.CreateForAdd(character, new(Mock.Player.UserId)),
            FieldUserLinksLoader.None);
        var characterField = vm.Field(Mock.CharacterFieldInfo);
        _ = characterField.ShouldNotBeNull();

        characterField.ShouldBeHidden();
        characterField.ShouldNotHaveValue();

        characterField.ShouldBeEditable();
    }

    [Fact]
    public void ProperlyHideConditionalHeader()
    {
        var conditionalHeader = Mock.CreateConditionalHeader(Mock.Group);
        var claim = Mock.CreateApprovedClaim(Mock.CreateCharacter("another"), Mock.Player);

        var vm = CreateForClaim(Mock, claim);
        var characterField = vm.Field(conditionalHeader);

        _ = characterField.ShouldNotBeNull();
        characterField.ShouldBeHidden();
        characterField.ShouldNotHaveValue();

        characterField.ShouldBeReadonly();
    }

    [Fact]
    public void ProperlyShowConditionalHeaderTest()
    {
        var conditionalHeader = Mock.CreateConditionalHeader(Mock.Group);
        MockedProject.AddCharToGroup(Mock.Character, Mock.Group);

        var claim = Mock.CreateApprovedClaim(Mock.Character, Mock.Player);

        var vm = CreateForClaim(Mock, claim);
        var characterField = vm.Field(conditionalHeader);

        _ = characterField.ShouldNotBeNull();
        characterField.ShouldBeVisible();
        characterField.ShouldNotHaveValue();

        characterField.ShouldBeEditable();
    }

    [Fact]
    public void AllowCharactersFieldOnAddClaimForGroupTest()
    {
        var character = Mock.GetCharacterInfo(Mock.Character);
        var vm = CustomFieldsViewModel.ForCharacter(
            character,
            AccessArgumentsFactory.CreateForAdd(character, new(Mock.Player.UserId)),
            FieldUserLinksLoader.None);
        var characterField = vm.Field(Mock.CharacterFieldInfo);
        _ = characterField.ShouldNotBeNull();
        characterField.ShouldBeHidden();

        characterField.ShouldNotHaveValue();

        characterField.ShouldBeEditable();
    }

    [Fact]
    public void UserLinkFieldShowsUserNameAndLink()
    {
        var (vm, field) = CreateUserLinkFieldViewModel("7");

        var userLink = vm.Field(field).ShouldNotBeNull().UserLinks.ShouldHaveSingleItem();
        userLink.DisplayName.ShouldBe("Седьмой");
        userLink.UserId.ShouldBe(new UserIdentification(7));
    }

    [Fact]
    public void UserLinkFieldShowsDeletedUserWithoutLink()
    {
        var (vm, field) = CreateUserLinkFieldViewModel("8");

        var userLink = vm.Field(field).ShouldNotBeNull().UserLinks.ShouldHaveSingleItem();
        userLink.DisplayName.ShouldBe("пользователь удалён");
        userLink.UserId.ShouldBeNull();
    }

    /// <summary>
    /// Мусор в уже сохранённом значении не должен ронять показ страницы (ADR017).
    /// </summary>
    [Fact]
    public void UserLinkFieldWithGarbageValueDoesNotThrow()
    {
        var (vm, field) = CreateUserLinkFieldViewModel("abc");

        vm.Field(field).ShouldNotBeNull().UserLinks.ShouldBeEmpty();
    }

    /// <summary>
    /// Мультивыбор (#4511) резолвит все значения, порядок сохраняется, ненайденные показываются
    /// как удалённые.
    /// </summary>
    [Fact]
    public void MultiUserLinkFieldShowsAllUsersInOrder()
    {
        var (vm, field) = CreateUserLinkFieldViewModel("8,7", ProjectFieldType.MultiUserLink);

        var userLinks = vm.Field(field).ShouldNotBeNull().UserLinks;
        userLinks.Count.ShouldBe(2);
        userLinks[0].UserId.ShouldBeNull();
        userLinks[1].DisplayName.ShouldBe("Седьмой");
        userLinks[1].UserId.ShouldBe(new UserIdentification(7));
    }

    /// <summary>
    /// UserLinks уезжает параметром InitialUsers в WASM-остров JoinUserLinkEditor, а параметры
    /// острова сериализуются вместе с именем рантайм-типа. Поэтому тип списка должен быть публичным
    /// и жить не в этой сборке (её на клиенте нет), иначе остров падает на старте. Так ломался
    /// показ заявки с полем «ведущий мероприятия»: collection expression для IReadOnlyList
    /// порождает внутренний &lt;&gt;z__ReadOnlyList в JoinRpg.WebPortal.Models.
    /// </summary>
    [Fact]
    public void UserLinksTypeIsResolvableOnWasmClient()
    {
        var (vm, field) = CreateUserLinkFieldViewModel("7");

        var listType = vm.Field(field).ShouldNotBeNull().UserLinks.GetType();

        listType.IsPublic.ShouldBeTrue($"Тип {listType} не публичный, клиент его не найдёт");
        listType.Assembly.ShouldNotBe(
            typeof(FieldValueViewModel).Assembly,
            $"Тип {listType} лежит в серверной сборке, на клиенте его нет");
    }

    /// <summary>
    /// Поля так, как их видит игрок на странице подачи заявки: та же фабрика, что в
    /// <see cref="AddClaimViewModel" />.
    /// </summary>
    private static CustomFieldsViewModel CreateForAddClaim(MockedProject mock)
    {
        var characterInfo = mock.GetCharacterInfo(mock.Character);
        return CustomFieldsViewModel.ForAddClaim(
            characterInfo,
            AccessArgumentsFactory.CreateForAdd(characterInfo, new UserIdentification(mock.Player.UserId)).WithoutMasterAccess(),
            FieldUserLinksLoader.None);
    }

    /// <summary>
    /// Поля так, как их видит игрок на странице своей заявки. Агрегат — снимок, поэтому мок к этому моменту
    /// должен быть уже настроен.
    /// </summary>
    private static CustomFieldsViewModel CreateForClaim(MockedProject mock, DataModel.Claim claim)
    {
        var claimInCharacter = new ClaimInCharacter(mock.GetCharacterInfo(claim.Character), claim.GetId());
        return CustomFieldsViewModel.ForClaim(
            claimInCharacter,
            AccessArgumentsFactory.Create(claimInCharacter.Character, claimInCharacter.Claim, new UserIdentification(mock.Player.UserId)),
            FieldUserLinksLoader.None);
    }

    /// <param name="value">Сырое значение поля, как оно лежит в базе</param>
    /// <param name="fieldType">Тип поля — одиночная ссылка или мультивыбор</param>
    private static (CustomFieldsViewModel vm, ProjectFieldInfo field) CreateUserLinkFieldViewModel(
        string value,
        ProjectFieldType fieldType = ProjectFieldType.UserLink)
    {
        var mock = new MockedProject();
        var field = mock.CreateField("Ответственный мастер", fieldType: fieldType);
        mock.AssignFieldValues(mock.Character, new FieldWithValue(field, value));

        // В словаре только седьмой: всё остальное на экране считается удалённым пользователем.
        IReadOnlyDictionary<UserIdentification, UserInfoHeader> users = new Dictionary<UserIdentification, UserInfoHeader>
        {
            [new UserIdentification(7)] = new(new UserIdentification(7), new UserDisplayName("Седьмой", null), Avatar: null),
        };

        var character = mock.GetCharacterInfo(mock.Character);
        var vm = CustomFieldsViewModel.ForCharacter(
            character,
            AccessArgumentsFactory.Create(character, new UserIdentification(mock.Master.UserId)),
            users);
        return (vm, field);
    }

    //[Fact]
    //public void ShowPublicCharactersFieldValueOnAddClaim()
    //{
    //    var field = Mock.CreateField(new ProjectField() { IsPublic = true, CanPlayerEdit = false });
    //    var value = new FieldWithValue(field, "xxx");
    //    Mock.Character.JsonData = new[] { value }.SerializeFields();

    //    var vm = new CustomFieldsViewModel(Mock.Player.UserId, (IClaimSource)Mock.Character, Mock.ProjectInfo);
    //    var characterField = vm.Field(field);
    //    _ = characterField.ShouldNotBeNull();
    //    characterField.ShouldBeVisible();

    //    characterField.Value.ShouldBe("xxx");

    //    characterField.ShouldBeReadonly();
    //}

    //[Fact]
    //public void PublicCharactersFieldValueOnAddClaimAreReadonlyIfNotShowForUnApprovedClaims()
    //{
    //    var field = Mock.CreateField(new ProjectField() { IsPublic = true, CanPlayerEdit = true, ShowOnUnApprovedClaims = false });
    //    var value = new FieldWithValue(field, "xxx");
    //    Mock.Character.JsonData = new[] { value }.SerializeFields();

    //    var vm = new CustomFieldsViewModel(Mock.Player.UserId, (IClaimSource)Mock.Character, Mock.ProjectInfo);
    //    var characterField = vm.Field(field);
    //    _ = characterField.ShouldNotBeNull();
    //    characterField.ShouldBeVisible();

    //    characterField.Value.ShouldBe("xxx");

    //    characterField.ShouldBeReadonly();
    //}

    //[Fact]
    //public void PublicCharactersFieldValueOnAddClaimShouldBeEditableIfNotShowForUnApprovedClaims()
    //{
    //    var field = Mock.CreateField(new ProjectField()
    //    {
    //        IsPublic = true,
    //        CanPlayerEdit = true,
    //        ShowOnUnApprovedClaims = true,
    //    });
    //    var value = new FieldWithValue(field, "xxx");
    //    Mock.Character.JsonData = new[] { value }.SerializeFields();

    //    var vm = new CustomFieldsViewModel(Mock.Player.UserId, (IClaimSource)Mock.Character, Mock.ProjectInfo);
    //    var characterField = vm.Field(field);
    //    _ = characterField.ShouldNotBeNull();
    //    characterField.ShouldBeVisible();

    //    characterField.Value.ShouldBe("xxx");

    //    characterField.ShouldBeEditable();
    //}
}
