using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.DomainTypes.Test.ProjectMetadata;

public class ProjectFieldEditAccessTest
{
    [Theory]
    [InlineData(true, true, ProjectFieldEditAccess.Player)]
    [InlineData(true, false, ProjectFieldEditAccess.PlayerAfterApproval)]
    [InlineData(false, true, ProjectFieldEditAccess.MasterOnly)]
    [InlineData(false, false, ProjectFieldEditAccess.MasterOnly)]
    public void FromFlags_AllCombinations(bool canPlayerEdit, bool showOnUnApprovedClaims, ProjectFieldEditAccess expected)
        => ProjectFieldEditAccessExtensions.FromFlags(canPlayerEdit, showOnUnApprovedClaims).ShouldBe(expected);

    [Theory]
    [InlineData(ProjectFieldEditAccess.MasterOnly, false, false)]
    [InlineData(ProjectFieldEditAccess.PlayerAfterApproval, true, false)]
    [InlineData(ProjectFieldEditAccess.Player, true, true)]
    [InlineData(ProjectFieldEditAccess.ReadOnly, false, false)]
    public void Flags_FollowEditAccess(ProjectFieldEditAccess editAccess, bool canPlayerEdit, bool showOnUnApprovedClaims)
    {
        // Через with: флаги поля должны пересчитаться, а не остаться от исходного
        var field = ProjectInfoFixture.MakeField(1, editAccess: ProjectFieldEditAccess.Player) with { EditAccess = editAccess };

        field.CanPlayerEdit.ShouldBe(canPlayerEdit);
        field.ShowOnUnApprovedClaims.ShouldBe(showOnUnApprovedClaims);
    }

    [Theory]
    [InlineData(ProjectFieldEditAccess.MasterOnly, FieldBoundTo.Character, true, false, false, false)]
    [InlineData(ProjectFieldEditAccess.MasterOnly, FieldBoundTo.Claim, true, false, false, false)]
    [InlineData(ProjectFieldEditAccess.PlayerAfterApproval, FieldBoundTo.Character, true, true, false, false)]
    [InlineData(ProjectFieldEditAccess.PlayerAfterApproval, FieldBoundTo.Claim, true, true, false, false)]
    [InlineData(ProjectFieldEditAccess.Player, FieldBoundTo.Character, true, true, true, false)]
    [InlineData(ProjectFieldEditAccess.Player, FieldBoundTo.Claim, true, true, true, false)]
    [InlineData(ProjectFieldEditAccess.ReadOnly, FieldBoundTo.Character, false, false, false, false)]
    [InlineData(ProjectFieldEditAccess.ReadOnly, FieldBoundTo.Claim, false, false, false, false)]
    public void HasEditAccess_ByRole(
        ProjectFieldEditAccess editAccess,
        FieldBoundTo boundTo,
        bool master,
        bool approvedClaimPlayer,
        bool unapprovedClaimPlayer,
        bool stranger)
    {
        var field = ProjectInfoFixture.MakeField(1, boundTo: boundTo, editAccess: editAccess);

        field.HasEditAccess(ProjectInfoFixture.AccessArgumentsMaster).ShouldBe(master, "мастер");
        field.HasEditAccess(Player(accessToCharacter: true, accessToClaim: true)).ShouldBe(approvedClaimPlayer, "игрок принятой заявки");
        field.HasEditAccess(Player(accessToCharacter: false, accessToClaim: true)).ShouldBe(unapprovedClaimPlayer, "игрок непринятой заявки");
        field.HasEditAccess(AccessArguments.None).ShouldBe(stranger, "посторонний");
    }

    /// <summary>
    /// Доступ к персонажу без доступа к заявке открывает только поля персонажа.
    /// </summary>
    [Theory]
    [InlineData(ProjectFieldEditAccess.MasterOnly, FieldBoundTo.Character, false)]
    [InlineData(ProjectFieldEditAccess.MasterOnly, FieldBoundTo.Claim, false)]
    [InlineData(ProjectFieldEditAccess.PlayerAfterApproval, FieldBoundTo.Character, true)]
    [InlineData(ProjectFieldEditAccess.PlayerAfterApproval, FieldBoundTo.Claim, false)]
    [InlineData(ProjectFieldEditAccess.Player, FieldBoundTo.Character, true)]
    [InlineData(ProjectFieldEditAccess.Player, FieldBoundTo.Claim, false)]
    [InlineData(ProjectFieldEditAccess.ReadOnly, FieldBoundTo.Character, false)]
    [InlineData(ProjectFieldEditAccess.ReadOnly, FieldBoundTo.Claim, false)]
    public void HasEditAccess_CharacterWithoutClaim(ProjectFieldEditAccess editAccess, FieldBoundTo boundTo, bool expected)
        => ProjectInfoFixture.MakeField(1, boundTo: boundTo, editAccess: editAccess)
            .HasEditAccess(Player(accessToCharacter: true, accessToClaim: false))
            .ShouldBe(expected);

    private static AccessArguments Player(bool accessToCharacter, bool accessToClaim)
        => AccessArguments.None with { PlayerAccessToCharacter = accessToCharacter, PlayerAccesToClaim = accessToClaim };
}
