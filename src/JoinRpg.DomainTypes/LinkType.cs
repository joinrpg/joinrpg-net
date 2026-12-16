namespace JoinRpg.DomainTypes;

/// <summary>Куда ведёт <see cref="Interfaces.ILinkable"/>; ссылку строит <c>IUriService</c>.</summary>
/// <remarks>Каждое значение обязано иметь случай в <c>UriServiceLinkableRouteTests</c> (<c>JoinRpg.Portal.Test</c>).</remarks>
public enum LinkType
{
    ResultUser,
    ResultCharacterGroup,
    ResultCharacter,
    Claim,
    Plot,
    Comment,
    Project,
    CommentDiscussion,
    PaymentSuccess,
    PaymentFail,
    PaymentUpdate,
}
