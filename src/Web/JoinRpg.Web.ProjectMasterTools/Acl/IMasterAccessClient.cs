using System.ComponentModel.DataAnnotations;

namespace JoinRpg.Web.ProjectMasterTools.Acl;

/// <summary>
/// Добавление мастера и правка его прав (ADR019, §4) — только с правом выдавать доступ.
/// Профиль уже добавленного мастера правится отдельно, через <see cref="IMasterProfileClient"/>.
/// </summary>
public interface IMasterAccessClient
{
    /// <summary>Форма добавления нового мастера — с ролью «Мастер». Бывшего возвращают правкой прав.</summary>
    Task<AddMasterViewModel> GetAddMaster(ProjectIdentification projectId, UserIdentification userId);

    Task AddMaster(AddMasterViewModel model);

    Task<MasterPermissionsViewModel> GetPermissions(ProjectIdentification projectId, UserIdentification userId);

    /// <summary>Сохранить права. Бывшего мастера это возвращает в проект с прежним профилем (ADR019, §1).</summary>
    Task SavePermissions(MasterPermissionsViewModel model);
}

public class MasterPermissionValueViewModel
{
    public required Permission Permission { get; set; }
    public bool Value { get; set; }
}

public class MasterPermissionsViewModel : IValidatableObject
{
    public required ProjectIdentification ProjectId { get; set; }
    public required UserIdentification UserId { get; set; }
    public required List<MasterPermissionValueViewModel> Permissions { get; set; }

    /// <summary>Мастер снят с проекта: сохранение прав вернёт его.</summary>
    public bool IsFormerMaster { get; set; }

    // required: запрос со страницы, открытой до появления поля, должен получить отказ, а не стереть ключи.
    [Display(Name = MasterExternalKeysText.DisplayName, Description = MasterExternalKeysText.Description)]
    // Явный null required не ловит — его отклоняет Validate.
    public required string ExternalKeys { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        => ExternalKeys is null
            ? [new ValidationResult("Не переданы ключи для внешних приложений", [nameof(ExternalKeys)])]
            : MasterExternalKeysText.Validate(ExternalKeys, nameof(ExternalKeys));
}

/// <summary>Профиль и права нового мастера: поля профиля — те же, что при его правке.</summary>
public class AddMasterViewModel : MasterProfileViewModel, IValidatableObject
{
    /// <summary>Роль, которой предзаполнена форма добавления мастера.</summary>
    public const string DefaultRole = "Мастер";

    public required List<MasterPermissionValueViewModel> Permissions { get; set; }

    [Display(Name = MasterExternalKeysText.DisplayName, Description = MasterExternalKeysText.Description)]
    public string ExternalKeys { get; set; } = "";

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        => MasterExternalKeysText.Validate(ExternalKeys, nameof(ExternalKeys));
}
