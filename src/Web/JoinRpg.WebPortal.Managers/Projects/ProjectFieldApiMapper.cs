using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Projects;

/// <summary>
/// Перевод признаков доменного поля в enum'ы контракта x-game-api.
/// </summary>
public static class ProjectFieldApiMapper
{
    public static FieldBoundToApi MapBoundTo(FieldBoundTo boundTo) => boundTo switch
    {
        FieldBoundTo.Character => FieldBoundToApi.Character,
        FieldBoundTo.Claim => FieldBoundToApi.Claim,
        _ => throw new ArgumentException($"Unknown FieldBoundTo value: {boundTo}", nameof(boundTo)),
    };

    public static FieldMandatoryStatusApi MapMandatoryStatus(MandatoryStatus status) => status switch
    {
        MandatoryStatus.Optional => FieldMandatoryStatusApi.Optional,
        MandatoryStatus.Recommended => FieldMandatoryStatusApi.Recommended,
        MandatoryStatus.Required => FieldMandatoryStatusApi.Required,
        _ => throw new ArgumentException($"Unknown MandatoryStatus value: {status}", nameof(status)),
    };

    public static FieldVisibilityApi MapVisibility(ProjectFieldVisibility visibility) => visibility switch
    {
        ProjectFieldVisibility.MasterOnly => FieldVisibilityApi.MasterOnly,
        ProjectFieldVisibility.PlayerAndMaster => FieldVisibilityApi.PlayerAndMaster,
        ProjectFieldVisibility.Public => FieldVisibilityApi.Public,
        _ => throw new ArgumentException($"Unknown ProjectFieldVisibility value: {visibility}", nameof(visibility)),
    };

    public static FieldEditAccessApi MapEditAccess(ProjectFieldEditAccess editAccess) => editAccess switch
    {
        ProjectFieldEditAccess.MasterOnly => FieldEditAccessApi.MasterOnly,
        ProjectFieldEditAccess.PlayerAfterApproval => FieldEditAccessApi.PlayerAfterApproval,
        ProjectFieldEditAccess.Player => FieldEditAccessApi.Player,
        _ => throw new ArgumentException($"Unknown ProjectFieldEditAccess value: {editAccess}", nameof(editAccess)),
    };
}
