using JoinRpg.DomainTypes;
using JoinRpg.Web.ProjectCommon;

namespace JoinRpg.Web.ProjectMasterTools.Test.Fields;

/// <summary>
/// Общий фейк ссылок на поля для bUnit-тестов: каждая ссылка содержит id, по которому построена,
/// чтобы тест мог проверить, куда ведёт ссылка.
/// </summary>
internal sealed class FakeProjectFieldUriLocator : IProjectFieldUriLocator
{
    public Uri GetListUri(ProjectIdentification projectId)
        => new($"https://localhost/{projectId.Value}/fields/");

    public Uri GetEditUri(ProjectFieldIdentification fieldId)
        => new($"https://localhost/{fieldId.ProjectId.Value}/fields/edit?projectFieldId={fieldId.ProjectFieldId}");

    public Uri GetCreateVariantUri(ProjectFieldIdentification fieldId)
        => new($"https://localhost/{fieldId.ProjectId.Value}/fields/{fieldId.ProjectFieldId}/variants/create");

    public Uri GetEditVariantUri(ProjectFieldVariantIdentification variantId)
        => new($"https://localhost/{variantId.FieldId.ProjectId.Value}/fields/{variantId.FieldId.ProjectFieldId}/variants/{variantId.ProjectFieldVariantId}/edit");

    public Uri GetFieldSettingsUri(ProjectIdentification projectId)
        => new($"https://localhost/{projectId.Value}/project/settings#settings-fields");

    public Uri GetContactSettingsUri(ProjectIdentification projectId)
        => new($"https://localhost/{projectId.Value}/project/settings#settings-contacts");
}
