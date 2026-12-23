namespace JoinRpg.XGameApi.Contract;

/// <param name="PlayerId"> Id </param>
/// <param name="NickName"> Nick name </param>
/// <param name="FullName"> Fulll name. null, если игрок не заполнил ФИО </param>
/// <param name="SurName"> Surname (фамилия). null, if not filled by player </param>
/// <param name="BornName"> First name (имя). null, if not filled by player </param>
/// <param name="FatherName"> Patronymic (отчество). null, if not filled by player </param>
/// <param name="AvatarUrl"></param>
/// <param name="PlayerContacts"></param>
public record PlayerInfo(
    int PlayerId,
    string NickName,
    string? FullName,
    string? SurName,
    string? BornName,
    string? FatherName,
    string AvatarUrl,
    PlayerContacts PlayerContacts);
