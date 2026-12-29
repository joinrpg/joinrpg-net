using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain.CharacterFields;
using JoinRpg.DomainTypes.Characters;
using Xunit.Abstractions;

namespace JoinRpg.Domain.Test;

/// <summary>
/// Вариант, закрытый для игроков (<see cref="ProjectFieldDropdownValue.PlayerSelectable"/>), форма игроку не
/// предлагает. Сохранение обязано проверять это само: запрос можно прислать и в обход формы.
/// </summary>
public class FieldSavePlayerSelectableTest(ITestOutputHelper testOutputHelper)
{
    private const int OpenVariantId = 100;
    private const int MasterVariantId = 101;

    private readonly MockedProject mock = new();

    [Theory]
    [InlineData(FieldBoundTo.Claim, false)]
    [InlineData(FieldBoundTo.Claim, true)]
    [InlineData(FieldBoundTo.Character, false)]
    [InlineData(FieldBoundTo.Character, true)]
    public void PlayerCannotAddMasterVariant(FieldBoundTo boundTo, bool approved)
    {
        var field = AddMultiSelect(boundTo);
        var claim = CreateClaim(approved);

        var exception = Should.Throw<FieldValueInvalidException>(
            () => Save(mock.Player, claim, field, $"{OpenVariantId},{MasterVariantId}"));

        exception.FieldId.ShouldBe(field.Id);
        exception.VariantId.ShouldBe(MasterVariantId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlayerCanSelectOpenVariant(bool approved)
    {
        var field = AddMultiSelect(FieldBoundTo.Claim);
        var claim = CreateClaim(approved);

        Save(mock.Player, claim, field, $"{OpenVariantId}");

        SavedValue(claim, field).ShouldBe($"{OpenVariantId}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MasterCanSelectMasterVariant(bool approved)
    {
        var field = AddMultiSelect(FieldBoundTo.Claim);
        var claim = CreateClaim(approved);

        Save(mock.Master, claim, field, $"{MasterVariantId}");

        SavedValue(claim, field).ShouldBe($"{MasterVariantId}");
    }

    /// <summary>Вариант, который уже поставил мастер, не мешает игроку менять остальные и снимается как обычный.</summary>
    [Theory]
    [InlineData("100,101", "100,101")]
    [InlineData("100", "100")]
    [InlineData("", null)]
    public void PlayerCanKeepOrRemoveMasterVariant(string newValue, string? expected)
    {
        var field = AddMultiSelect(FieldBoundTo.Claim);
        var claim = CreateClaim(approved: false);
        MockedProject.AssignFieldValues(claim, new FieldWithValue(field, $"{MasterVariantId}"));

        Save(mock.Player, claim, field, newValue);

        SavedValue(claim, field).ShouldBe(expected);
    }

    /// <summary>
    /// Закрытый вариант стоит у самого персонажа. Сохранить его игрок может, только если видит в форме: непубличное
    /// значение персонажа до принятия заявки от него скрыто.
    /// </summary>
    [Theory]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    public void PlayerCanKeepMasterVariantOfCharacter_OnlyWhenSeesIt(bool approved, bool isPublic, bool allowed)
    {
        var field = AddMultiSelect(FieldBoundTo.Character, isPublic);
        var claim = CreateClaim(approved);
        MockedProject.AssignFieldValues(mock.Character, new FieldWithValue(field, $"{MasterVariantId}"));

        void SaveBoth() => Save(mock.Player, claim, field, $"{OpenVariantId},{MasterVariantId}");

        if (allowed)
        {
            Should.NotThrow(SaveBoth);
        }
        else
        {
            Should.Throw<FieldValueInvalidException>(SaveBoth).VariantId.ShouldBe(MasterVariantId);
        }
    }

    private ProjectFieldInfo AddMultiSelect(FieldBoundTo boundTo, bool isPublic = false) => mock.AddField(f =>
    {
        f.FieldType = ProjectFieldType.MultiSelect;
        f.FieldName = "Мультивыбор";
        f.FieldBoundTo = boundTo;
        f.IsPublic = isPublic;
        f.CanPlayerView = true;
        f.CanPlayerEdit = true;
        f.ShowOnUnApprovedClaims = true;
        f.DropdownValues =
        [
            CreateVariant(OpenVariantId, playerSelectable: true),
            CreateVariant(MasterVariantId, playerSelectable: false),
        ];
    });

    private static ProjectFieldDropdownValue CreateVariant(int id, bool playerSelectable) => new()
    {
        ProjectFieldDropdownValueId = id,
        Label = $"Вариант {id}",
        IsActive = true,
        PlayerSelectable = playerSelectable,
        Description = new MarkdownDbValue(),
        MasterDescription = new MarkdownDbValue(),
    };

    private Claim CreateClaim(bool approved) => approved
        ? mock.CreateApprovedClaim(mock.Character, mock.Player)
        : mock.CreateClaim(mock.Character, mock.Player);

    private void Save(User user, Claim claim, ProjectFieldInfo field, string? value)
        => _ = new FieldSaveHelper(new MockedFieldDefaultValueGenerator(), new XUnitLogger<FieldSaveHelper>(testOutputHelper))
            .SaveCharacterFields(
                user.UserId,
                claim,
                new FieldLayerContainer(mock.ProjectInfo, new Dictionary<int, string?> { [field.Id.ProjectFieldId] = value }),
                mock.ProjectInfo);

    private string? SavedValue(Claim claim, ProjectFieldInfo field)
        => FieldLayerContainer.DeserializeFieldLayer(mock.ProjectInfo, claim.JsonData).GetValue(field);
}
