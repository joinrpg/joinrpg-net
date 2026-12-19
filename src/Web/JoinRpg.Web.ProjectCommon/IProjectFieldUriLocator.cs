namespace JoinRpg.Web.ProjectCommon;

public interface IProjectFieldUriLocator
{
    /// <summary>Список активных полей проекта.</summary>
    Uri GetListUri(ProjectIdentification projectId);

    Uri GetEditUri(ProjectFieldIdentification fieldId);
    Uri GetCreateVariantUri(ProjectFieldIdentification fieldId);
    Uri GetEditVariantUri(ProjectFieldVariantIdentification variantId);

    /// <summary>Настройки полей проекта: поле-имя и поле-описание персонажа.</summary>
    Uri GetFieldSettingsUri(ProjectIdentification projectId);

    /// <summary>Настройки проекта: какие данные профиля игрока обязательны.</summary>
    Uri GetContactSettingsUri(ProjectIdentification projectId);
}
