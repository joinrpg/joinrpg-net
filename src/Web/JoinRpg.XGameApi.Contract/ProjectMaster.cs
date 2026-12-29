namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// Active master of a project
/// </summary>
public class ProjectMaster
{
    /// <summary>
    /// User id
    /// </summary>
    public required int UserId { get; set; }

    /// <summary>
    /// Name to show
    /// </summary>
    public required string DisplayName { get; set; }

    /// <summary>
    /// Role in the project. Free text for people, do not use it for authorization.
    /// </summary>
    public required string Role { get; set; }

    /// <summary>
    /// What this master is responsible for, markdown. Null if not filled.
    /// </summary>
    public required string? Description { get; set; }

    /// <summary>
    /// What this master can do in JoinRpg. Empty if the master has only basic access.
    /// </summary>
    public required MasterPermissionApi[] Permissions { get; set; }

    /// <summary>
    /// Keys for authorization in external applications, set by project masters. Case-sensitive.
    /// JoinRpg itself does not interpret them. Empty if no keys are set.
    /// </summary>
    public required string[] ExternalKeys { get; set; }
}
