using JoinRpg.Web.ProjectCommon;

namespace JoinRpg.Web.ProjectMasterTools.ResponsibleMaster;

/// <param name="Group">Группа правила; <c>null</c> — у правила «если варианты исчерпаны».</param>
public record ResponsibleMasterRuleViewModel
    (int Id, CharacterGroupLinkSlimViewModel? Group, UserLinkViewModel MasterLink)
{
    public static ResponsibleMasterRuleViewModel CreateSpecial(UserLinkViewModel masterLink)
        => new(-1, null, masterLink);

    public bool IsSpecial => Id == -1;
}
