using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Projects;

/// <summary>
/// Перевод прав мастера в enum контракта x-game-api.
/// </summary>
public static class ProjectMasterApiMapper
{
    /// <remarks>
    /// <see cref="Permission.None"/> есть у каждого мастера и значит «вообще мастер» — наружу не отдаётся.
    /// </remarks>
    public static MasterPermissionApi[] MapPermissions(IEnumerable<Permission> permissions)
        => [.. permissions.Where(permission => permission != Permission.None).Select(MapPermission)];

    private static MasterPermissionApi MapPermission(Permission permission) => permission switch
    {
        Permission.CanChangeFields => MasterPermissionApi.CanChangeFields,
        Permission.CanChangeProjectProperties => MasterPermissionApi.CanChangeProjectProperties,
        Permission.CanGrantRights => MasterPermissionApi.CanGrantRights,
        Permission.CanManageClaims => MasterPermissionApi.CanManageClaims,
        Permission.CanEditRoles => MasterPermissionApi.CanEditRoles,
        Permission.CanManageMoney => MasterPermissionApi.CanManageMoney,
        Permission.CanSendMassMails => MasterPermissionApi.CanSendMassMails,
        Permission.CanManagePlots => MasterPermissionApi.CanManagePlots,
        Permission.CanManageAccommodation => MasterPermissionApi.CanManageAccommodation,
        Permission.CanSetPlayersAccommodations => MasterPermissionApi.CanSetPlayersAccommodations,
        _ => throw new ArgumentException($"Unknown Permission value: {permission}", nameof(permission)),
    };
}
