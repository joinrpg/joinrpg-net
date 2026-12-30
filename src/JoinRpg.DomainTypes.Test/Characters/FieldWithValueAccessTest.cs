using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.ProjectMetadata;
using static JoinRpg.DomainTypes.Test.ProjectInfoFixture;

namespace JoinRpg.DomainTypes.Test.Characters;

/// <summary>Показ и правка поля: <see cref="FieldWithValue.CanView"/> и <see cref="FieldWithValue.CanEdit"/>.</summary>
public class FieldWithValueAccessTest
{
    private static readonly AccessArguments Master = AccessArgumentsMaster with { EditAllowed = true };
    private static readonly AccessArguments Player = AccessArgumentsPlayer with { EditAllowed = true };

    /// <summary>Поле ограничено группой, а персонажа нет — значит, недоступно.</summary>
    private static readonly ProjectFieldInfo UnavailableField = MakeField(1) with { GroupsAvailableForIds = [GroupId(2)] };

    [Fact]
    public void EmptyAvailableField_IsEditableButNotShown()
    {
        var field = new FieldWithValue(MakeField(1), value: null);

        field.CanView(Player, target: null).ShouldBeFalse();
        field.CanEdit(Player, target: null).ShouldBeTrue();
    }

    [Fact]
    public void Header_IsShownWithoutValue()
        => new FieldWithValue(MakeField(1, ProjectFieldType.Header), value: null)
            .CanView(Player, target: null).ShouldBeTrue();

    /// <summary>Заполненное значение не прячется, даже если поле персонажу больше не доступно.</summary>
    [Theory]
    [InlineData("значение", true)]
    [InlineData(" ", false)]
    [InlineData(null, false)]
    public void UnavailableField_IsShownAndEditableOnlyWhenFilled(string? value, bool expected)
    {
        var field = new FieldWithValue(UnavailableField, value);

        field.CanView(Master, target: null).ShouldBe(expected);
        field.CanEdit(Master, target: null).ShouldBe(expected);
    }

    [Fact]
    public void UnavailableHeader_IsNotShown()
        => new FieldWithValue(UnavailableField with { Type = ProjectFieldType.Header }, value: null)
            .CanView(Master, target: null).ShouldBeFalse();

    [Fact]
    public void MasterOnlyField_IsHiddenFromPlayer()
    {
        var field = new FieldWithValue(
            MakeField(1, visibility: ProjectFieldVisibility.MasterOnly, editAccess: ProjectFieldEditAccess.MasterOnly), "тайна");

        field.CanView(Player, target: null).ShouldBeFalse();
        field.CanEdit(Player, target: null).ShouldBeFalse();
        field.CanView(Master, target: null).ShouldBeTrue();
        field.CanEdit(Master, target: null).ShouldBeTrue();
    }

    /// <summary>В архивном проекте поля видны, но править их нельзя никому.</summary>
    [Fact]
    public void EditDisabled_FieldIsStillShown()
    {
        var field = new FieldWithValue(MakeField(1), "значение");
        var readOnlyMaster = Master with { EditAllowed = false };

        field.CanView(readOnlyMaster, target: null).ShouldBeTrue();
        field.CanEdit(readOnlyMaster, target: null).ShouldBeFalse();
    }
}
