using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes.Claims;
using JoinRpg.DomainTypes.Forums;
using JoinRpg.Web.Comments;

namespace JoinRpg.Web.UriLocators;

public sealed partial class UriLocator :
    IUriLocator<ClaimCommentIdentification>,
    IUriLocator<ForumCommentIdentification>,
    IUriLocator<ForumThreadIdentification>,
    IUriLocator<ProjectCommentIdentification>,
    IUriLocator<ProjectDiscussionIdentification>,
    ICommentUriLocator
{
    private Uri ForumThread(ForumThreadIdentification target)
        => Link($"/{target.ProjectId.Value}/forums/{target.ThreadId}/viewthread");

    // Якорь комментария на странице обсуждения — id элемента, который рендерит компонент комментария.
    private static Uri WithCommentAnchor(Uri discussion, int commentId) => new(discussion.AbsoluteUri + $"#comment{commentId}");

    Uri IUriLocator<ClaimCommentIdentification>.GetUri(ClaimCommentIdentification target)
        => WithCommentAnchor(((IUriLocator<ClaimIdentification>)this).GetUri(target.ClaimId), target.CommentId);

    Uri IUriLocator<ForumCommentIdentification>.GetUri(ForumCommentIdentification target)
        => WithCommentAnchor(ForumThread(target.ThreadId), target.CommentId);

    Uri IUriLocator<ForumThreadIdentification>.GetUri(ForumThreadIdentification target) => ForumThread(target);

    Uri ICommentUriLocator.GetCreateCommentUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/forums/createcomment");

    Uri ICommentUriLocator.GetConcealCommentUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/forums/concealcomment");

    // Владелец неизвестен, поэтому адрес — редирект: он сам находит заявку или тему форума.
    Uri IUriLocator<ProjectCommentIdentification>.GetUri(ProjectCommentIdentification target)
        => Link($"/{target.ProjectId.Value}/goto/comment/{target.CommentId}");

    Uri IUriLocator<ProjectDiscussionIdentification>.GetUri(ProjectDiscussionIdentification target)
        => Link($"/{target.ProjectId.Value}/goto/discussion/{target.DiscussionId}");
}
