using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.ProjectMetadata;
using static JoinRpg.DomainTypes.Test.Characters.CharacterInfoFixture;
using static JoinRpg.DomainTypes.Test.ProjectInfoFixture;

namespace JoinRpg.DomainTypes.Test.ProjectMetadata;

public class ProjectFieldAvailabilityTest
{
    private static readonly CharacterGroupIdentification ParentGroup = GroupId(2);
    private static readonly CharacterGroupIdentification ChildGroup = GroupId(3);
    private static readonly CharacterGroupIdentification OtherGroup = GroupId(4);

    private static readonly ProjectInfo Project = Build(groupTree: MakeGroupTree(new Dictionary<int, int[]>
    {
        [ParentGroup.CharacterGroupId] = [RootGroupId.CharacterGroupId],
        [ChildGroup.CharacterGroupId] = [ParentGroup.CharacterGroupId],
        [OtherGroup.CharacterGroupId] = [RootGroupId.CharacterGroupId],
    }));

    [Theory]
    [InlineData(FieldBoundTo.Character)]
    [InlineData(FieldBoundTo.Claim)]
    public void UnrestrictedField_IsAvailableToEveryone(FieldBoundTo boundTo)
    {
        var field = MakeField(1, boundTo: boundTo);

        field.IsAvailableForTarget(Character(CharacterType.Player)).ShouldBeTrue();
        field.IsAvailableForTarget(Character(CharacterType.NonPlayer)).ShouldBeTrue();
        field.IsAvailableForTarget(Character(CharacterType.Slot)).ShouldBeTrue();
        field.IsAvailableForTarget(target: null).ShouldBeTrue();
    }

    [Theory]
    [InlineData(FieldBoundTo.Character)]
    [InlineData(FieldBoundTo.Claim)]
    public void InactiveField_IsNotAvailable(FieldBoundTo boundTo)
    {
        var field = MakeField(1, boundTo: boundTo, isActive: false);

        field.IsAvailableForTarget(Character(CharacterType.Player)).ShouldBeFalse();
        field.IsAvailableForTarget(target: null).ShouldBeFalse();
    }

    [Fact]
    public void NotForNpcField_IsHiddenOnlyFromNpc()
    {
        var field = MakeField(1) with { ValidForNpc = false };

        field.IsAvailableForTarget(Character(CharacterType.NonPlayer)).ShouldBeFalse();
        field.IsAvailableForTarget(Character(CharacterType.Player)).ShouldBeTrue();
        field.IsAvailableForTarget(Character(CharacterType.Slot)).ShouldBeTrue();
        field.IsAvailableForTarget(target: null).ShouldBeTrue();
    }

    [Fact]
    public void NotForNpcClaimField_IsAvailableToNpc()
    {
        var field = MakeField(1, boundTo: FieldBoundTo.Claim) with { ValidForNpc = false };

        field.IsAvailableForTarget(Character(CharacterType.NonPlayer)).ShouldBeTrue();
    }

    [Theory]
    [InlineData(FieldBoundTo.Character)]
    [InlineData(FieldBoundTo.Claim)]
    public void GroupRestrictedField_IsAvailableOnlyInsideGroup(FieldBoundTo boundTo)
    {
        var field = MakeField(1, boundTo: boundTo) with { GroupsAvailableForIds = [ParentGroup] };

        field.IsAvailableForTarget(Character(CharacterType.Player, ParentGroup)).ShouldBeTrue();
        field.IsAvailableForTarget(Character(CharacterType.Player, ChildGroup)).ShouldBeTrue("группа поля — родитель группы персонажа");
        field.IsAvailableForTarget(Character(CharacterType.Player, OtherGroup)).ShouldBeFalse();
        field.IsAvailableForTarget(Character(CharacterType.Player)).ShouldBeFalse();
        field.IsAvailableForTarget(target: null).ShouldBeFalse();
    }

    [Fact]
    public void FieldRestrictedByChildGroup_IsNotAvailableInParentGroup()
    {
        var field = MakeField(1) with { GroupsAvailableForIds = [ChildGroup] };

        field.IsAvailableForTarget(Character(CharacterType.Player, ParentGroup)).ShouldBeFalse();
    }

    [Fact]
    public void FieldRestrictedBySeveralGroups_NeedsAnyOfThem()
    {
        var field = MakeField(1) with { GroupsAvailableForIds = [ParentGroup, OtherGroup] };

        field.IsAvailableForTarget(Character(CharacterType.Player, OtherGroup)).ShouldBeTrue();
    }

    [Fact]
    public void NotForNpcField_IsHiddenFromNpcInsideGroup()
    {
        var field = MakeField(1) with { ValidForNpc = false, GroupsAvailableForIds = [ParentGroup] };

        field.IsAvailableForTarget(Character(CharacterType.NonPlayer, ParentGroup)).ShouldBeFalse();
    }

    [Theory]
    [InlineData(MandatoryStatus.Required, true)]
    [InlineData(MandatoryStatus.Recommended, false)]
    [InlineData(MandatoryStatus.Optional, false)]
    public void AvailableField_IsMandatoryOnlyWhenRequired(MandatoryStatus status, bool expected)
    {
        var field = MakeField(1) with { MandatoryStatus = status };

        field.IsMandatoryForTarget(Character(CharacterType.Player)).ShouldBe(expected);
        field.IsMandatoryForTarget(target: null).ShouldBe(expected);
    }

    [Fact]
    public void RequiredField_IsNotMandatoryWhenUnavailable()
    {
        var field = MakeField(1) with { MandatoryStatus = MandatoryStatus.Required, GroupsAvailableForIds = [ParentGroup] };

        field.IsMandatoryForTarget(Character(CharacterType.Player, ParentGroup)).ShouldBeTrue();
        field.IsMandatoryForTarget(Character(CharacterType.Player, OtherGroup)).ShouldBeFalse();
        field.IsMandatoryForTarget(target: null).ShouldBeFalse();
    }

    [Theory]
    [InlineData(true, MandatoryStatus.Required)]
    [InlineData(false, MandatoryStatus.Optional)]
    public void DeletedField_IsNeverMandatory(bool isActive, MandatoryStatus expected)
        => (MakeField(1, isActive: isActive) with { MandatoryStatus = MandatoryStatus.Required })
            .EffectiveMandatoryStatus.ShouldBe(expected);

    private static CharacterInfo Character(CharacterType type, params CharacterGroupIdentification[] groups)
        => MakeCharacter(
            Project,
            characterTypeInfo: new CharacterTypeInfo(type, IsHot: false, SlotLimit: null, SlotName: null, CharacterVisibility.Public),
            directGroupIds: groups);
}
