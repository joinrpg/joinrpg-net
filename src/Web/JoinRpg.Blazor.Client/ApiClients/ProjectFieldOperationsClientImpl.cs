using JoinRpg.Web.ProjectMasterTools.Fields;

namespace JoinRpg.Blazor.Client.ApiClients;

internal class ProjectFieldOperationsClientImpl(
    HttpClient httpClient,
    CsrfTokenProvider csrfTokenProvider,
    ILogger<ProjectFieldOperationsClientImpl> logger) : IProjectFieldOperationsClient
{
    public async Task Delete(ProjectFieldIdentification fieldId)
    {
        try
        {
            await csrfTokenProvider.SetCsrfToken(httpClient);
            var response = await httpClient.PostAsJsonAsync(
                $"webapi/project-field-operations/delete?projectId={fieldId.ProjectId.Value}",
                fieldId);
            await response.EnsureSuccessOrThrowProblem();
        }
        catch (Exception e) when (e is not ServerProblemException)
        {
            logger.LogError(e, "Error during field delete");
            throw;
        }
    }

    public async Task DeleteVariant(ProjectFieldVariantIdentification variantId)
    {
        try
        {
            await csrfTokenProvider.SetCsrfToken(httpClient);
            var response = await httpClient.PostAsJsonAsync(
                $"webapi/project-field-operations/deletevariant?projectId={variantId.FieldId.ProjectId.Value}",
                variantId);
            await response.EnsureSuccessOrThrowProblem();
        }
        catch (Exception e) when (e is not ServerProblemException)
        {
            logger.LogError(e, "Error during field variant delete");
            throw;
        }
    }

    public async Task DeleteUnusedVariants(ProjectFieldIdentification fieldId)
    {
        try
        {
            await csrfTokenProvider.SetCsrfToken(httpClient);
            var response = await httpClient.PostAsJsonAsync(
                $"webapi/project-field-operations/deleteunusedvariants?projectId={fieldId.ProjectId.Value}",
                fieldId);
            await response.EnsureSuccessOrThrowProblem();
        }
        catch (Exception e) when (e is not ServerProblemException)
        {
            logger.LogError(e, "Error during unused field variants delete");
            throw;
        }
    }

    public async Task CreateTimeSlots(TimeSlotMassAddRequest request)
    {
        try
        {
            await csrfTokenProvider.SetCsrfToken(httpClient);
            var response = await httpClient.PostAsJsonAsync(
                $"webapi/project-field-operations/createtimeslots?projectId={request.FieldId.ProjectId.Value}",
                request);
            await response.EnsureSuccessOrThrowProblem();
        }
        catch (Exception e) when (e is not ServerProblemException)
        {
            logger.LogError(e, "Error during time slots mass creation");
            throw;
        }
    }

    public async Task SortTimeSlotsByStartTime(ProjectFieldIdentification fieldId)
    {
        try
        {
            await csrfTokenProvider.SetCsrfToken(httpClient);
            var response = await httpClient.PostAsJsonAsync(
                $"webapi/project-field-operations/sorttimeslotsbystarttime?projectId={fieldId.ProjectId.Value}",
                fieldId);
            await response.EnsureSuccessOrThrowProblem();
        }
        catch (Exception e) when (e is not ServerProblemException)
        {
            logger.LogError(e, "Error during time slots sort");
            throw;
        }
    }

    public async Task SortVariantsByLabel(ProjectFieldIdentification fieldId)
    {
        try
        {
            await csrfTokenProvider.SetCsrfToken(httpClient);
            var response = await httpClient.PostAsJsonAsync(
                $"webapi/project-field-operations/sortvariantsbylabel?projectId={fieldId.ProjectId.Value}",
                fieldId);
            await response.EnsureSuccessOrThrowProblem();
        }
        catch (Exception e) when (e is not ServerProblemException)
        {
            logger.LogError(e, "Error during field variants sort");
            throw;
        }
    }

    public async Task CreateVariants(FieldValuesMassAddRequest request)
    {
        try
        {
            await csrfTokenProvider.SetCsrfToken(httpClient);
            var response = await httpClient.PostAsJsonAsync(
                $"webapi/project-field-operations/createvariants?projectId={request.FieldId.ProjectId.Value}",
                request);
            await response.EnsureSuccessOrThrowProblem();
        }
        catch (Exception e) when (e is not ServerProblemException)
        {
            logger.LogError(e, "Error during field variants mass creation");
            throw;
        }
    }

    public async Task<ProjectFieldSettingsViewModel> GetFieldSettings(ProjectIdentification projectId)
        => await (await httpClient.GetAsync(
            $"webapi/project-field-operations/getfieldsettings?projectId={projectId.Value}"))
            .ReadFromJsonOrThrowProblem<ProjectFieldSettingsViewModel>();

    public async Task SaveFieldSettings(ProjectFieldSettingsViewModel model)
    {
        try
        {
            await csrfTokenProvider.SetCsrfToken(httpClient);
            var response = await httpClient.PostAsJsonAsync(
                $"webapi/project-field-operations/savefieldsettings?projectId={model.ProjectId.Value}",
                model);
            await response.EnsureSuccessOrThrowProblem();
        }
        catch (Exception e) when (e is not ServerProblemException)
        {
            logger.LogError(e, "Error during field settings save");
            throw;
        }
    }

    public async Task<ProjectFieldFormViewModel> GetFieldForEdit(ProjectFieldIdentification fieldId)
        => await (await httpClient.GetAsync(
            $"webapi/project-field-operations/getfieldforedit?projectId={fieldId.ProjectId.Value}&projectFieldId={fieldId.ProjectFieldId}"))
            .ReadFromJsonOrThrowProblem<ProjectFieldFormViewModel>();

    public async Task<ProjectFieldIdentification> CreateField(ProjectFieldFormViewModel model)
    {
        try
        {
            await csrfTokenProvider.SetCsrfToken(httpClient);
            var response = await httpClient.PostAsJsonAsync(
                $"webapi/project-field-operations/createfield?projectId={model.ProjectId.Value}",
                model);
            return await response.ReadFromJsonOrThrowProblem<ProjectFieldIdentification>();
        }
        catch (Exception e) when (e is not ServerProblemException)
        {
            logger.LogError(e, "Error during field create");
            throw;
        }
    }

    public async Task UpdateField(ProjectFieldFormViewModel model)
    {
        try
        {
            await csrfTokenProvider.SetCsrfToken(httpClient);
            var response = await httpClient.PostAsJsonAsync(
                $"webapi/project-field-operations/updatefield?projectId={model.ProjectId.Value}",
                model);
            await response.EnsureSuccessOrThrowProblem();
        }
        catch (Exception e) when (e is not ServerProblemException)
        {
            logger.LogError(e, "Error during field update");
            throw;
        }
    }
}
