using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Claims;
using JoinRpg.DomainTypes.Forums;
using JoinRpg.Portal.Controllers;
using JoinRpg.Web.Comments;
using static JoinRpg.Portal.Test.UriRouting.LocatorTestIds;

namespace JoinRpg.Portal.Test.UriRouting;

public partial class UriLocatorRouteTests
{
    private static readonly ForumThreadIdentification ForumThreadId = new(ProjectId, 314);

    private static readonly LocatorCase[] CommentCases =
    [
        Case<IUriLocator<ClaimCommentIdentification>>(l => l.GetUri(new ClaimCommentIdentification(new ClaimIdentification(ProjectId, 4242), 271828)),
            ExpectedEndpoint.ActionOf<ClaimController>(nameof(ClaimController.Edit)),
            new { projectId = 1620, claimId = 4242 },
            fragment: "#comment271828"),
        Case<IUriLocator<ForumCommentIdentification>>(l => l.GetUri(new ForumCommentIdentification(ForumThreadId, 271828)),
            ExpectedEndpoint.ActionOf<ForumController>(nameof(ForumController.ViewThread)),
            new { projectId = 1620, forumThreadId = 314 },
            fragment: "#comment271828"),
        Case<IUriLocator<ForumThreadIdentification>>(l => l.GetUri(ForumThreadId),
            ExpectedEndpoint.ActionOf<ForumController>(nameof(ForumController.ViewThread)),
            new { projectId = 1620, forumThreadId = 314 }),
        // Формы обсуждения: на тех же путях GET-action'а нет, проверяем POST.
        Case<ICommentUriLocator>(l => l.GetCreateCommentUri(ProjectId),
            ExpectedEndpoint.ActionOf<ForumController>(nameof(ForumController.CreateComment)),
            new { projectId = 1620 },
            method: HttpMethod.Post),
        Case<ICommentUriLocator>(l => l.GetConcealCommentUri(ProjectId),
            ExpectedEndpoint.ActionOf<ForumController>(nameof(ForumController.ConcealComment)),
            new { projectId = 1620 },
            method: HttpMethod.Post),
        Case<IUriLocator<ProjectCommentIdentification>>(l => l.GetUri(new ProjectCommentIdentification(ProjectId, 271828)),
            ExpectedEndpoint.ActionOf<DiscussionRedirectController>(nameof(DiscussionRedirectController.ToComment)),
            new { projectId = 1620, commentId = 271828 }),
        Case<IUriLocator<ProjectDiscussionIdentification>>(l => l.GetUri(new ProjectDiscussionIdentification(ProjectId, 5150)),
            ExpectedEndpoint.ActionOf<DiscussionRedirectController>(nameof(DiscussionRedirectController.ToDiscussion)),
            new { projectId = 1620, commentDiscussionId = 5150 }),
    ];
}
