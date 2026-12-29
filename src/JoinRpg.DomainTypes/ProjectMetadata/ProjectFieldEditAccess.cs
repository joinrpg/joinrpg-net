namespace JoinRpg.DomainTypes.ProjectMetadata;

/// <summary>
/// Кто может менять значение поля (ADR037). Числа заданы явно: они хранятся в БД.
/// </summary>
public enum ProjectFieldEditAccess
{
    /// <summary>Только мастер.</summary>
    MasterOnly = 0,

    /// <summary>Мастер и игрок, но игрок — только после принятия заявки.</summary>
    PlayerAfterApproval = 1,

    /// <summary>Мастер и игрок, в том числе до принятия заявки.</summary>
    Player = 2,

    /// <summary>Никто, даже мастер: поле только для чтения.</summary>
    ReadOnly = 3,
}

/// <summary>
/// Перевод между <see cref="ProjectFieldEditAccess"/> и парой флагов «игрок может менять» / «показывать
/// при непринятой заявке», которыми настройка хранилась в БД раньше.
/// </summary>
public static class ProjectFieldEditAccessExtensions
{
    /// <summary>
    /// Настройка по флагам. Второй флаг без первого ни на что не влияет. <see cref="ProjectFieldEditAccess.ReadOnly"/>
    /// флагами невыразимо.
    /// </summary>
    public static ProjectFieldEditAccess FromFlags(bool canPlayerEdit, bool showOnUnApprovedClaims)
        => (canPlayerEdit, showOnUnApprovedClaims) switch
        {
            (true, true) => ProjectFieldEditAccess.Player,
            (true, false) => ProjectFieldEditAccess.PlayerAfterApproval,
            (false, _) => ProjectFieldEditAccess.MasterOnly,
        };

    /// <summary>Игрок может менять поле хотя бы в принятой заявке.</summary>
    public static bool CanPlayerEdit(this ProjectFieldEditAccess editAccess)
        => editAccess is ProjectFieldEditAccess.Player or ProjectFieldEditAccess.PlayerAfterApproval;

    /// <summary>Игрок может менять (а значит, и видеть) поле ещё до принятия заявки.</summary>
    public static bool ShowOnUnApprovedClaims(this ProjectFieldEditAccess editAccess)
        => editAccess == ProjectFieldEditAccess.Player;
}
