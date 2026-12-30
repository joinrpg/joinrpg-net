namespace JoinRpg.Domain;

[Flags]
public enum ExtraAccessReason
{
    None,
    Player = 1 << 0,
    ResponsibleMaster = 1 << 1,
    PlayerOrResponsible = Player | ResponsibleMaster,
}
