using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain.CharacterFields;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Domain.Test;

/// <summary>Недоступное персонажу поле заполнить нельзя, а доступность считается по новым значениям полей.</summary>
public class FieldSaveAvailabilityTest
{
    // Латиницей: кириллица в JSON экранируется, и искать её в JsonData бесполезно.
    private const string Fireball = "fireball";
    private const string Lightning = "lightning";

    private readonly MockedProject mock = new();

    private void Save(params (ProjectFieldInfo Field, string? Value)[] values)
        => _ = CreateHelper().SaveCharacterFields(mock.Master.UserId, mock.Character, Layer(values), mock.ProjectInfo);

    private void SaveClaim(Claim claim, params (ProjectFieldInfo Field, string? Value)[] values)
        => _ = CreateHelper().SaveCharacterFields(mock.Player.UserId, claim, Layer(values), mock.ProjectInfo);

    private static FieldSaveHelper CreateHelper() => new(new MockedFieldDefaultValueGenerator(), NullLogger<FieldSaveHelper>.Instance);

    private FieldLayerContainer Layer((ProjectFieldInfo Field, string? Value)[] values)
        => new(mock.ProjectInfo, values.ToDictionary(v => v.Field.Id.ProjectFieldId, v => v.Value));

    private ProjectFieldInfo AddField(
        CharacterGroup? group = null,
        MandatoryStatus mandatory = MandatoryStatus.Optional,
        FieldBoundTo boundTo = FieldBoundTo.Character,
        bool validForNpc = true,
        bool isActive = true)
        => mock.AddField(f =>
        {
            f.FieldName = "Заклинания";
            f.FieldBoundTo = boundTo;
            f.MandatoryStatus = mandatory;
            f.CanPlayerView = true;
            f.CanPlayerEdit = true;
            f.ShowOnUnApprovedClaims = true;
            f.ValidForNpc = validForNpc;
            f.IsActive = isActive;
            f.AvailableForCharacterGroupIds = group is null ? [] : [group.CharacterGroupId];
        });

    private CharacterGroup ForeignGroup()
    {
        var group = mock.CreateCharacterGroup();
        group.ParentCharacterGroupIds = [mock.Project.CharacterGroups.Single(g => g.IsRoot).CharacterGroupId];
        mock.ReInitProjectInfo();
        return group;
    }

    /// <summary>Поле «Партия», вариант которого открывает второе поле.</summary>
    private (ProjectFieldInfo Party, string Variant, ProjectFieldInfo Dependent) AddDependentField(
        MandatoryStatus mandatory = MandatoryStatus.Optional)
    {
        var specialGroup = mock.CreateSpecialGroup();
        var (party, variant) = mock.AddDropdownFieldWithSpecialGroup("Партия", specialGroup);
        return (party, variant.Id.ProjectFieldVariantId.ToString(), AddField(specialGroup, mandatory));
    }

    [Fact]
    public void FieldOfForeignGroup_IsRefused()
    {
        var field = AddField(ForeignGroup());
        var before = mock.Character.JsonData;

        Should.Throw<FieldNotAvailableException>(() => Save((field, Fireball))).FieldId.ShouldBe(field.Id);

        mock.Character.JsonData.ShouldBe(before);
    }

    [Fact]
    public void PlayersOnlyField_IsRefusedForNpc()
    {
        var field = AddField(validForNpc: false);
        mock.Character.CharacterType = CharacterType.NonPlayer;

        _ = Should.Throw<FieldNotAvailableException>(() => Save((field, Fireball)));
    }

    [Fact]
    public void DeletedField_IsRefused()
        => Should.Throw<FieldNotAvailableException>(() => Save((AddField(isActive: false), Fireball)));

    /// <summary>Форма присылает и пустые поля: пустое недоступное поле — не ошибка.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void BlankUnavailableField_IsIgnored(string? value)
        => Should.NotThrow(() => Save((AddField(ForeignGroup(), MandatoryStatus.Required), value)));

    [Theory]
    [InlineData(Lightning)]
    [InlineData("")]
    public void FilledUnavailableField_CanBeChangedAndCleared(string value)
    {
        var field = AddField(ForeignGroup());
        MockedProject.AssignFieldValues(mock.Character, new FieldWithValue(field, Fireball));

        Save((field, value));

        mock.Character.JsonData.ShouldNotContain(Fireball);
        mock.Character.JsonData.Contains(Lightning).ShouldBe(value == Lightning);
    }

    [Fact]
    public void VariantAndFieldItOpens_CanBeSavedTogether()
    {
        var (party, variant, dependent) = AddDependentField();

        // Порядок не важен: зависимое поле идёт раньше открывающего.
        Save((dependent, Fireball), (party, variant));

        mock.Character.JsonData.ShouldContain(Fireball);
    }

    [Fact]
    public void ClosingVariantAndFillingField_IsRefused()
    {
        var (party, variant, dependent) = AddDependentField();
        Save((party, variant));

        _ = Should.Throw<FieldNotAvailableException>(() => Save((party, ""), (dependent, Fireball)));
    }

    /// <summary>Поле стало недоступным — требовать его заполнения незачем.</summary>
    [Fact]
    public void ClosingVariantAndClearingRequiredField_IsAllowed()
    {
        var (party, variant, dependent) = AddDependentField(MandatoryStatus.Required);
        Save((party, variant), (dependent, Fireball));

        Save((party, ""), (dependent, ""));

        mock.Character.JsonData.ShouldNotContain(Fireball);
    }

    [Fact]
    public void OpeningVariantWithEmptyRequiredField_IsRefused()
    {
        var (party, variant, dependent) = AddDependentField(MandatoryStatus.Required);

        _ = Should.Throw<CharacterFieldRequiredException>(() => Save((party, variant), (dependent, "")));
    }

    /// <summary>Раньше пробел стирал обязательное поле без ошибки.</summary>
    [Fact]
    public void WhitespaceInRequiredField_IsRefused()
        => Should.Throw<CharacterFieldRequiredException>(() => Save((AddField(mandatory: MandatoryStatus.Required), " ")));

    [Fact]
    public void ListWithoutVariants_IsEmpty()
    {
        var (party, variant, _) = AddDependentField();
        Save((party, variant));

        Save((party, ","));

        mock.Character.JsonData.ShouldNotContain($"\"{party.Id.ProjectFieldId}\"");
    }

    /// <summary>Записать значение поля заявки некуда, и раньше оно молча терялось.</summary>
    [Fact]
    public void ClaimFieldWithoutApprovedClaim_IsRefused()
    {
        var field = AddField(boundTo: FieldBoundTo.Claim);

        Should.Throw<ClaimFieldWithoutApprovedClaimException>(() => Save((field, Fireball))).FieldId.ShouldBe(field.Id);
    }

    [Fact]
    public void BlankClaimFieldWithoutApprovedClaim_IsIgnored()
        => Should.NotThrow(() => Save((AddField(boundTo: FieldBoundTo.Claim, mandatory: MandatoryStatus.Required), "")));

    /// <summary>Принять заявку тут не поможет, поэтому причина отказа другая.</summary>
    [Fact]
    public void UnavailableClaimFieldWithoutApprovedClaim_IsRefusedAsUnavailable()
        => Should.Throw<FieldNotAvailableException>(
            () => Save((AddField(ForeignGroup(), boundTo: FieldBoundTo.Claim), Fireball)));

    /// <summary>Перенос и восстановление из-за такого поля срывать нельзя.</summary>
    [Theory]
    [InlineData(FieldSaveMode.AllowUnavailable)]
    [InlineData(FieldSaveMode.Restore)]
    public void ClaimFieldWithoutApprovedClaim_IsIgnoredOnDataTransfer(FieldSaveMode mode)
        => Should.NotThrow(() => CreateHelper().SaveCharacterFields(
            mock.Master.UserId, mock.Character, Layer([(AddField(boundTo: FieldBoundTo.Claim), Fireball)]), mock.ProjectInfo, mode: mode));

    [Fact]
    public void ClaimFieldWithApprovedClaim_IsSavedToClaim()
    {
        var field = AddField(boundTo: FieldBoundTo.Claim);
        var claim = mock.CreateApprovedClaim(mock.Character, mock.Player);

        SaveClaim(claim, (field, Fireball));

        claim.JsonData.ShouldNotBeNull().ShouldContain(Fireball);
    }

    [Fact]
    public void Restore_WritesUnavailableField()
    {
        var field = AddField(ForeignGroup());

        _ = CreateHelper().SaveCharacterFields(
            mock.Master.UserId, mock.Character, Layer([(field, Fireball)]), mock.ProjectInfo, mode: FieldSaveMode.Restore);

        mock.Character.JsonData.ShouldContain(Fireball);
    }

    /// <summary>Перенос данных пишет недоступное поле, но обязательность по-прежнему проверяет.</summary>
    [Fact]
    public void AllowUnavailable_WritesUnavailableField_ButChecksRequired()
    {
        var field = AddField(ForeignGroup());
        var required = AddField(mandatory: MandatoryStatus.Required);

        SaveAllowingUnavailable((field, Fireball));

        mock.Character.JsonData.ShouldContain(Fireball);
        _ = Should.Throw<CharacterFieldRequiredException>(() => SaveAllowingUnavailable((required, "")));

        void SaveAllowingUnavailable(params (ProjectFieldInfo Field, string? Value)[] values)
            => _ = CreateHelper().SaveCharacterFields(
                mock.Master.UserId, mock.Character, Layer(values), mock.ProjectInfo, mode: FieldSaveMode.AllowUnavailable);
    }

    [Fact]
    public void ApprovedClaim_VariantAndFieldItOpens_CanBeSavedTogether()
    {
        var (party, variant, dependent) = AddDependentField();
        var claim = mock.CreateApprovedClaim(mock.Character, mock.Player);

        _ = CreateHelper().SaveCharacterFields(
            mock.Master.UserId, claim, Layer([(party, variant), (dependent, Fireball)]), mock.ProjectInfo);

        mock.Character.JsonData.ShouldContain(Fireball);
    }

    [Fact]
    public void ApprovedClaim_FieldOfForeignGroup_IsRefused()
    {
        var field = AddField(ForeignGroup());
        var claim = mock.CreateApprovedClaim(mock.Character, mock.Player);

        _ = Should.Throw<FieldNotAvailableException>(() => SaveClaim(claim, (field, Fireball)));
    }

    /// <summary>Поле, открытое вариантом, получает значение по умолчанию в том же сохранении.</summary>
    [Fact]
    public void OpeningVariant_GeneratesDefaultForDependentField()
    {
        var (party, variant, dependent) = AddDependentField();
        var helper = new FieldSaveHelper(new DefaultValueFor(dependent.Id), NullLogger<FieldSaveHelper>.Instance);

        _ = helper.SaveCharacterFields(
            mock.Master.UserId,
            mock.Character,
            Layer([(party, variant)]),
            mock.ProjectInfo);

        mock.Character.JsonData.ShouldContain(Lightning);
    }

    private sealed class DefaultValueFor(ProjectFieldIdentification fieldId) : IFieldDefaultValueGenerator
    {
        public string? CreateDefaultValue(Claim? claim, FieldWithValue field) => null;

        public string? CreateDefaultValue(Character? character, FieldWithValue field)
            => field.Field.Id == fieldId ? Lightning : null;
    }

    /// <summary>Персонаж уже в спецгруппе варианта, а в самой заявке этого варианта нет.</summary>
    [Fact]
    public void UnapprovedClaim_FieldOfCharacterSpecialGroup_IsSaved()
    {
        var specialGroup = mock.CreateSpecialGroup();
        mock.ReInitProjectInfo();
        MockedProject.AddCharToGroup(mock.Character, specialGroup);
        var field = AddField(specialGroup);
        var claim = mock.CreateClaim(mock.Character, mock.Player);

        SaveClaim(claim, (field, Fireball));

        claim.JsonData.ShouldNotBeNull().ShouldContain(Fireball);
    }

    [Fact]
    public void UnapprovedClaim_FieldOfCharacterGroup_IsSaved()
    {
        var group = ForeignGroup();
        MockedProject.AddCharToGroup(mock.Character, group);
        var field = AddField(group);
        var claim = mock.CreateClaim(mock.Character, mock.Player);

        SaveClaim(claim, (field, Fireball));

        claim.JsonData.ShouldNotBeNull().ShouldContain(Fireball);
    }

    [Fact]
    public void UnapprovedClaim_FieldOfForeignGroup_IsRefused()
    {
        var field = AddField(ForeignGroup());
        var claim = mock.CreateClaim(mock.Character, mock.Player);

        // Название скрытого поля игроку не раскрываем.
        var exception = Should.Throw<FieldNotAvailableException>(() => SaveClaim(claim, (field, Fireball)));
        exception.FieldName.ShouldBeNull();
        exception.Message.ShouldNotContain(field.Name);
    }

    /// <summary>
    /// Вариант, выбранный в неутверждённой заявке, спецгрупп не даёт — ни в том же сохранении, ни в следующем.
    /// </summary>
    [Fact]
    public void UnapprovedClaim_VariantDoesNotOpenField()
    {
        var (party, variant, dependent) = AddDependentField();
        var claim = mock.CreateClaim(mock.Character, mock.Player);

        // Вариант выбирает мастер: игроку поле «Партия» из мока до принятия заявки недоступно.
        _ = Should.Throw<FieldNotAvailableException>(() => SaveClaimAsMaster((party, variant), (dependent, Fireball)));

        SaveClaimAsMaster((party, variant));
        _ = Should.Throw<FieldNotAvailableException>(() => SaveClaim(claim, (dependent, Fireball)));

        void SaveClaimAsMaster(params (ProjectFieldInfo Field, string? Value)[] values)
            => _ = CreateHelper().SaveCharacterFields(mock.Master.UserId, claim, Layer(values), mock.ProjectInfo);
    }
}
