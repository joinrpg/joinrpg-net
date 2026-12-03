using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Claims;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.Interfaces;
using JoinRpg.Portal.Infrastructure.Logging;
using JoinRpg.Web.Games.Projects;
using JoinRpg.Web.Models;
using JoinRpg.Web.Models.ClaimList;
using JoinRpg.Web.UserProfile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers;

public class UserController(IUserRepository userRepository, ICurrentUserAccessor currentUserAccessor, YandexLogLink yandexLogLink,
    IProjectRepository projectRepository, IClaimsRepository claimsRepository,
    UserProfileDetailsBuilder cardBuilder) : Common.JoinMvcControllerBase()
{
    [HttpGet("user/{userId:int}")]
    [AllowAnonymous]
    public async Task<ActionResult> Details(UserIdentification? userId)
    {
        if (userId is null)
        {
            return NotFound();
        }

        var user = await userRepository.GetUserInfoExtended(userId);
        if (user is null)
        {
            return NotFound();
        }

        // Отбираем проекты хозяина профиля, но «мой проект»/«мои заявки» считаем относительно того, кто смотрит (#5039).
        // Непубличное мастерство видно только мастерам того же проекта и администраторам сайта (ADR019, §3).
        var userProjects = await projectRepository.GetPersonalizedProjectsBySpecification(
            (currentUserAccessor.IsAdmin
                ? ProjectListSpecification.AllProjectsWithMasterAccess(userId)
                : ProjectListSpecification.MasterProjectsForProfile(userId))
                .PersonalizedFor(currentUserAccessor.UserIdentificationOrDefault));
        var activeUserProjects = userProjects.Where(p => p.Active).ToList();

        // Непубличные проекты в профиле видны только администраторам сайта
        var visibleUserProjects = currentUserAccessor.IsAdmin ? userProjects : userProjects.Where(p => p.IsPublicProject).ToArray();

        var currentUser = User.Identity?.IsAuthenticated == true ? await userRepository.GetUserInfoExtended(currentUserAccessor.UserIdentification) : null;

        var userProfileViewModel = new UserProfileViewModel()
        {
            DisplayName = user.DisplayName.DisplayName,
            ThisUserProjects = activeUserProjects.ToLinkViewModels().ToList(),
            ActiveMasterProjects = [.. visibleUserProjects.Where(p => p.Active).Select(p => new ProjectListItemViewModel(p))],
            ArchivedProjects = visibleUserProjects.Where(p => !p.Active).ToLinkViewModels().ToList(),
            UserId = user.UserId,
            Details = cardBuilder.Build(user, currentUser),
            Admin = currentUserAccessor.IsAdmin ? new UserAdminOperationsViewModel(yandexLogLink.GetLinkForUser(user.Email)) : null,
        };

        if (currentUser != null)
        {
            var canGrantProjects = await projectRepository.GetPersonalizedProjectsBySpecification(ProjectListSpecification.ActiveProjectsWithGrantMasterAccess(currentUserAccessor.UserIdentification));

            userProfileViewModel.CanGrantAccessProjects = canGrantProjects.ToLinkViewModels().ToList();

            var canInviteProjects = await projectRepository.GetPersonalizedProjectsBySpecification(ProjectListSpecification.ActiveProjectsWithManageClaimsAccess(currentUserAccessor.UserIdentification));

            userProfileViewModel.CanInviteProjects = canInviteProjects.ToLinkViewModels().ToList();

            var claims = await claimsRepository.GetClaimsForPlayer(userId, ClaimStatusSpec.Any);
            // Непрочитанное — для смотрящего: его отметки прочтения и его мастерство в проекте заявки.
            var unreadComments = await claimsRepository.GetUnreadDiscussionsForPlayerClaims(userId, currentUserAccessor.UserIdentification);

            userProfileViewModel.Claims = new MyClaimListViewModel(
                [.. claims.Where(claim => currentUserAccessor.IsAdmin || claim.PlayerUserId == currentUser.UserId || currentUser.AllProjects.Contains(new(claim.ProjectId)))],
                unreadComments);
        }

        return View(userProfileViewModel);
    }

    [Authorize]
    [HttpGet("user/me")]
    public ActionResult Me() => RedirectToAction("Details", new { currentUserAccessor.UserId });
}
