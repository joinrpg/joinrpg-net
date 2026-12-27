using JoinRpg.Web.Models.UserProfile;

namespace JoinRpg.Web.Models;

public class EditUserProfileViewModel
{
    public int UserId { get; set; }

    [Display(Name = "Имя")]
    public string? BornName { get; set; }

    [Display(Name = "Отчество", Description = "Если у вас есть отчество, скорее всего оно понадобится при поселении.")]
    public string? FatherName { get; set; }

    [Display(Name = "Фамилия")]
    public string? SurName { get; set; }

    [Display(Name = "Как называть",
        Description =
            "Под каким именем/ником вы хотите быть известны? Рекомендуем ввести ник русскими буквами (или фамилию/имя, если у вас нет ника).")]
    public string? PrefferedName { get; set; }

    [Display(Name = "Пол")]
    public Gender Gender { get; set; }

    [Display(Name = "Номер телефона"), DataType(DataType.PhoneNumber)]
    public string? PhoneNumber { get; set; }

    [Display(Name = "ЖЖ")]
    public string? Livejournal { get; set; }

    [Display(Name = "Все ник(и)",
        Description =
            "Все ники, через запятую, под которыми вас могут знать. Это позволит находить вас поиском даже тем, кто использует ваш старый или по другому написанный ник")]
    public string? Nicknames { get; set; }

    [Display(Name = "МГ/Клубы",
        Description =
            "Все мастерские группы/клубы, через запятую, к которым вы себя относите. ")]
    public string? GroupNames { get; set; }

    public int? LastClaimId { get; set; }
    public int? LastClaimProjectId { get; set; }

    [ReadOnly(true)]
    public bool IsVerifiedFlag { get; set; }

    [Display(Name = "Публичность соцсетей")]
    public ContactsAccessTypeView SocialNetworkAccess { get; set; }

    [Display(Name = "Дата рождения", Description = "Указание даты рождения подтверждает мастерам, что вы совершеннолетний (или несовершеннолетний). Мастера видят только возраст (для совершеннолетних — пометку «Совершеннолетний»). Дату целиком видят только проекты, которые запросили её как защищённые данные и которым вы дали на это согласие.")]
    public DateOnly? BirthDate { get; set; }

    /// <summary>
    /// Дата рождения уже сохранена, и поменять её самостоятельно нельзя. Отдельно от <see cref="BirthDate"/>:
    /// при ошибке сохранения там лежит введённая, но ещё не сохранённая дата.
    /// </summary>
    [ReadOnly(true)]
    public bool IsBirthDateSet { get; set; }

    /// <summary>
    /// То же самое, что видят мастера в профиле — «Совершеннолетний» или точный возраст.
    /// Показывается пользователю после того, как дата рождения уже установлена.
    /// </summary>
    [ReadOnly(true)]
    public string? AgeMarker { get; set; }

    public IList<UserLoginInfoViewModel>? SocialLoginStatus { get; set; }

    public string? Email { get; set; }
    public bool HasPassword { get; set; }

    public UserAvatarListViewModel? Avatars { get; set; }
    public ManageMessageId? Message { get; set; }
    public string? ConflictingAccountUrl { get; set; }

    [ReadOnly(true)]
    public string TelegramBotName { get; set; } = null!;

    [Display(Name = "Паспортные данные", Description = "Укажите: серию, номер, кем и когда выдан, код подразделения, дату рождения. Проще всего скопировать данные кнопкой «Скопировать» <a href=\"https://lk.gosuslugi.ru/profile/personal\" target=\"_blank\" rel=\"noopener noreferrer\">на Госуслугах</a>.")]
    [UIHint("MultilineText")]
    public required string PassportData { get; set; }


    [Display(Name = "Адрес регистрации", Description = "Полностью, как в паспорте: индекс, город, улица, дом, квартира.")]
    [UIHint("MultilineText")]
    public required string RegistrationAddress { get; set; }
}
