using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain.CharacterFields;
using JoinRpg.DomainTypes.Characters;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Domain.Test;

/// <summary>
/// Значения, которые сохранение само подставляет в пустые поля: ведущий мероприятия, имя, пин-код.
/// </summary>
/// <remarks>
/// Проверяется через <see cref="FieldSaveHelper"/>: что генератор узнает о персонаже и заявке, решает
/// стратегия сохранения, и по отдельности их ошибку не видно.
/// </remarks>
public class FieldDefaultValueGeneratorTest
{
    private readonly MockedProject mock = new();
    private readonly FieldSaveHelper helper = new(new FieldDefaultValueGenerator(), NullLogger<FieldSaveHelper>.Instance);

    [Theory]
    [InlineData(FieldBoundTo.Character)]
    [InlineData(FieldBoundTo.Claim)]
    public void ApprovedClaim_AuthorIsPlayer(FieldBoundTo boundTo)
    {
        var field = AddField(ProjectFieldType.ScheduleAuthorField, boundTo);
        var claim = mock.CreateApprovedClaim(mock.Character, mock.Player);

        SaveClaim(claim);

        SavedValue(boundTo == FieldBoundTo.Claim ? claim : mock.Character, field)
            .ShouldBe(mock.Player.UserId.ToString());
    }

    [Theory]
    [InlineData(FieldBoundTo.Character)]
    [InlineData(FieldBoundTo.Claim)]
    public void NotApprovedClaim_NoAuthor(FieldBoundTo boundTo)
    {
        var field = AddField(ProjectFieldType.ScheduleAuthorField, boundTo);
        var claim = mock.CreateClaim(mock.Character, mock.Player);

        SaveClaim(claim);

        SavedValue(claim, field).ShouldBeNull();
    }

    [Fact]
    public void CharacterWithoutApprovedClaim_NoAuthor()
    {
        var field = AddField(ProjectFieldType.ScheduleAuthorField, FieldBoundTo.Character);
        _ = mock.CreateClaim(mock.Character, mock.Player);

        SaveCharacter();

        SavedValue(mock.Character, field).ShouldBeNull();
    }

    [Fact]
    public void EmptyNameField_GetsCharacterName()
    {
        var field = AddNameField();
        mock.Character.CharacterName = "Гэндальф";

        SaveCharacter();

        SavedValue(mock.Character, field).ShouldBe("Гэндальф");
    }

    /// <summary>Имя персонажа не попадает в ещё не принятую заявку.</summary>
    [Fact]
    public void NotApprovedClaim_NameFieldStaysEmpty()
    {
        var field = AddNameField();
        var claim = mock.CreateClaim(mock.Character, mock.Player);

        SaveClaim(claim);

        SavedValue(claim, field).ShouldBeNull();
    }

    [Fact]
    public void Character_PinCodeIsGenerated()
    {
        var field = AddField(ProjectFieldType.PinCode, FieldBoundTo.Character);

        SaveCharacter();

        ShouldBePinCode(SavedValue(mock.Character, field));
    }

    [Fact]
    public void NotApprovedClaim_CharacterPinCodeIsGenerated()
    {
        var field = AddField(ProjectFieldType.PinCode, FieldBoundTo.Character);
        var claim = mock.CreateClaim(mock.Character, mock.Player);

        SaveClaim(claim);

        ShouldBePinCode(SavedValue(claim, field));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClaimPinCode_IsNotGenerated(bool approved)
    {
        var field = AddField(ProjectFieldType.PinCode, FieldBoundTo.Claim);
        var claim = approved
            ? mock.CreateApprovedClaim(mock.Character, mock.Player)
            : mock.CreateClaim(mock.Character, mock.Player);

        SaveClaim(claim);

        SavedValue(claim, field).ShouldBeNull();
    }

    private static void ShouldBePinCode(string? value)
    {
        value.ShouldNotBeNull().Length.ShouldBe(4);
        value.All(char.IsAsciiDigit).ShouldBeTrue();
    }

    private ProjectFieldInfo AddField(ProjectFieldType type, FieldBoundTo boundTo)
        => mock.AddField(f =>
        {
            f.FieldName = "Поле";
            f.FieldType = type;
            f.FieldBoundTo = boundTo;
        });

    private ProjectFieldInfo AddNameField()
    {
        var field = AddField(ProjectFieldType.String, FieldBoundTo.Character);
        mock.Project.Details.CharacterNameField = mock.Project.ProjectFields.Single(f => f.ProjectFieldId == field.Id.ProjectFieldId);
        mock.ReInitProjectInfo();
        return mock.ProjectInfo.GetFieldById(field.Id);
    }

    private void SaveCharacter()
        => _ = helper.SaveCharacterFields(mock.Master.UserId, mock.Character, FieldLayerContainer.Empty(mock.ProjectInfo), mock.ProjectInfo);

    private void SaveClaim(Claim claim)
        => _ = helper.SaveCharacterFields(mock.Master.UserId, claim, FieldLayerContainer.Empty(mock.ProjectInfo), mock.ProjectInfo);

    private string? SavedValue(IFieldContainter container, ProjectFieldInfo field)
        => FieldLayerContainer.DeserializeFieldLayer(mock.ProjectInfo, container.JsonData).GetValue(field);
}
