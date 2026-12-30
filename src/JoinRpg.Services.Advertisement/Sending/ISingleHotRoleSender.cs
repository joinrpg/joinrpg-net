using JoinRpg.DomainTypes.Characters;

namespace JoinRpg.Services.Advertisement.Sending;

internal interface ISingleHotRoleSender
{
    Task<SendingResult> Send(ProjectInfo project, DomainTypes.ProjectMetadata.ProjectDetails details, CharacterInfo character, Uri addClaimUri);
}
