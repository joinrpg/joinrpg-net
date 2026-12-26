using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Data.Interfaces;
using JoinRpg.DataModel;
using JoinRpg.DataModel.Extensions;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Advertisement;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Portal.Controllers;
using JoinRpg.Services.Interfaces.Characters;
using JoinRpg.Web.Models.Characters;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;

namespace JoinRpg.Portal.Test.Controllers;

/// <summary>
/// Регрессия: в POST <see cref="JoinRpg.Portal.Controllers.CharacterController.Create(JoinRpg.Web.Models.Characters.AddCharacterViewModel)"/> не было проверки
/// <c>ModelState.IsValid</c>. Если <c>ProjectEntityIdModelBinder</c> отвергал идентификатор
/// группы (чужой проект, нераспознанная строка), элемент просто выбрасывался из коллекции —
/// роль создавалась не в тех группах, и пользователь об этом не узнавал.
/// </summary>
public class CharacterControllerCreateTest
{
    [Fact]
    public async Task InvalidModelState_DoesNotCreateCharacter()
    {
        var mock = new MockedProject();
        var characterService = new RecordingCharacterService();
        var controller = CreateController(mock, characterService);
        // Так ведёт себя биндер, отвергнувший идентификатор группы: ошибка в ModelState,
        // а сам идентификатор в коллекцию не попал.
        controller.ModelState.AddModelError(
            nameof(AddCharacterViewModel.ParentCharacterGroupIds),
            "Идентификатор CharacterGroupIdentification относится к другому проекту");

        _ = await controller.Create(CreateViewModel(mock));

        characterService.AddCharacterCalls.ShouldBe(0);
    }

    [Fact]
    public async Task InvalidModelState_ReturnsFormWithError()
    {
        var mock = new MockedProject();
        var controller = CreateController(mock, new RecordingCharacterService());
        controller.ModelState.AddModelError(
            nameof(AddCharacterViewModel.ParentCharacterGroupIds),
            "Идентификатор CharacterGroupIdentification относится к другому проекту");

        var result = await controller.Create(CreateViewModel(mock));

        result.ShouldBeOfType<ViewResult>().Model.ShouldBeOfType<AddCharacterViewModel>();
        controller.ModelState.IsValid.ShouldBeFalse();
    }

    [Fact]
    public async Task ValidModelState_CreatesCharacter()
    {
        var mock = new MockedProject();
        var characterService = new RecordingCharacterService();
        var controller = CreateController(mock, characterService);

        _ = await controller.Create(CreateViewModel(mock));

        characterService.AddCharacterCalls.ShouldBe(1);
    }

    [Fact]
    public async Task AfterCreate_RedirectsToCreatedCharacter()
    {
        var mock = new MockedProject();
        var controller = CreateController(mock, new RecordingCharacterService());

        var result = await controller.Create(CreateViewModel(mock));

        var redirect = result.ShouldBeOfType<RedirectToActionResult>();
        redirect.ActionName.ShouldBe(nameof(CharacterController.Details));
        // Контроллер не указан — значит, текущий, то есть карточка персонажа.
        redirect.ControllerName.ShouldBeNull();
        var routeValues = redirect.RouteValues.ShouldNotBeNull();
        routeValues["ProjectId"].ShouldBe(mock.Project.ProjectId);
        routeValues["CharacterId"].ShouldBe(RecordingCharacterService.CreatedCharacterId);
    }

    [Fact]
    public async Task AfterCreate_WhenContinueCreating_RedirectsToCreateForm()
    {
        var mock = new MockedProject();
        var controller = CreateController(mock, new RecordingCharacterService());
        var viewModel = CreateViewModel(mock);
        viewModel.ContinueCreating = true;

        var result = await controller.Create(viewModel);

        var redirect = result.ShouldBeOfType<RedirectToActionResult>();
        redirect.ActionName.ShouldBe(nameof(CharacterController.Create));
        var routeValues = redirect.RouteValues.ShouldNotBeNull();
        // Именно число: типизированный id GET Create не разберёт и молча подставит корневую группу.
        routeValues["characterGroupId"].ShouldBe(mock.Group.CharacterGroupId);
        routeValues["ContinueCreating"].ShouldBe(true);
    }

    /// <summary>
    /// Регрессия #5323 (симметрично Edit): пустой список групп в проекте, где группы обязательны,
    /// должен давать дружелюбную ошибку на форме, а не доезжать до сервиса, который падает
    /// JoinValidationException. Проверка IValidatableObject в модели не срабатывает, потому что
    /// AllowToSetGroups при POST не заполняется.
    /// </summary>
    [Fact]
    public async Task EmptyGroups_WhenProjectRequiresGroups_DoesNotCreateCharacter()
    {
        var mock = new MockedProject();
        var characterService = new RecordingCharacterService();
        var controller = CreateController(mock, characterService);
        // Пустой список групп: так POST выглядит, когда мастер не выбрал ни одной группы.
        var viewModel = CreateViewModel(mock);
        viewModel.ParentCharacterGroupIds = [];

        var result = await controller.Create(viewModel);

        characterService.AddCharacterCalls.ShouldBe(0);
        result.ShouldBeOfType<ViewResult>().Model.ShouldBeOfType<AddCharacterViewModel>();
        controller.ModelState[nameof(AddCharacterViewModel.ParentCharacterGroupIds)]
            .ShouldNotBeNull()
            .Errors.ShouldContain(e => e.ErrorMessage == CharacterViewModelBase.GroupsRequiredErrorMessage);
    }

    private static AddCharacterViewModel CreateViewModel(MockedProject mock)
        => new()
        {
            ProjectId = mock.Project.ProjectId,
            ProjectName = mock.Project.ProjectName,
            ParentCharacterGroupIds = [mock.Group.GetId()],
            CharacterTypeInfo = CharacterTypeInfo.Default(),
        };

    private static CharacterController CreateController(MockedProject mock, ICharacterService characterService)
        // Остальные зависимости на пути POST Create не используются.
        => new(
            projectRepository: new FakeProjectRepository(mock),
            characterRepository: null!,
            characterInfoRepository: null!,
            characterService: characterService,
            projectMetadataRepository: new FakeProjectMetadataRepository(mock),
            currentUser: new FakeCurrentUserAccessor(mock.Master.UserId),
            userRepository: null!,
            characterPlotViewService: null!,
            linkRendererFactory: null!)
        {
            ControllerContext = new ControllerContext { HttpContext = CreateHttpContextWithEmptyForm() },
        };

    /// <summary>Значения полей персонажа читаются прямо из формы — она должна быть, пусть и пустая.</summary>
    private static DefaultHttpContext CreateHttpContextWithEmptyForm()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Form = new FormCollection(new Dictionary<string, StringValues>());
        return httpContext;
    }

    private sealed class RecordingCharacterService : ICharacterService
    {
        public const int CreatedCharacterId = 100;

        public int AddCharacterCalls { get; private set; }

        public Task<CharacterIdentification> AddCharacter(AddCharacterRequest addCharacterRequest)
        {
            AddCharacterCalls++;
            return Task.FromResult(new CharacterIdentification(addCharacterRequest.ProjectId, CreatedCharacterId));
        }

        public Task DeleteCharacter(DeleteCharacterRequest deleteCharacterRequest) => throw new NotSupportedException();

        public Task EditCharacter(EditCharacterRequest editCharacterRequest) => throw new NotSupportedException();

        public Task SetTypeSettings(CharacterIdentification characterId, CharacterTypeInfo characterTypeInfo) => throw new NotSupportedException();

        public Task SetFields(CharacterIdentification characterId, FieldLayerContainer fieldsToSet) => throw new NotSupportedException();
    }

    /// <summary>Из всего репозитория проектов возврат формы использует только загрузку группы.</summary>
    private sealed class FakeProjectRepository(MockedProject mock) : IProjectRepository
    {
        public Task<CharacterGroup?> GetGroupAsync(CharacterGroupIdentification characterGroupId)
            => Task.FromResult<CharacterGroup?>(
                mock.Project.CharacterGroups.SingleOrDefault(g => g.CharacterGroupId == characterGroupId.CharacterGroupId));

        public void Dispose() { }

        public Task<Project> GetProjectAsync(int project) => Task.FromResult(mock.Project);


        public Task<CharacterGroup?> LoadGroupWithTreeAsync(int projectId, int? characterGroupId = null) => throw new NotSupportedException();

        public Task<IList<CharacterGroup>> LoadGroups(IReadOnlyCollection<CharacterGroupIdentification> groupIds) => throw new NotSupportedException();

        public Task<Project> GetProjectWithFinances(int projectid) => throw new NotSupportedException();

        public Task<Project> GetProjectForFinanceSetup(int projectid) => throw new NotSupportedException();
        public Task<Guid?> GetMasterExportToken(ProjectIdentification projectId, UserIdentification userId) => throw new NotSupportedException();
        public Task<bool> IsActiveMasterExportToken(ProjectIdentification projectId, Guid token) => throw new NotSupportedException();

        public Task<ICollection<Character>> GetCharacterByGroups(IReadOnlyCollection<CharacterGroupIdentification> characterGroupIds) => throw new NotSupportedException();

        public Task<IReadOnlyDictionary<ProjectIdentification, DateOnly>> GetLastUpdateDates(IReadOnlyCollection<ProjectIdentification> projectIds) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<ProjectWithUpdateDateDto>> GetStaleProjects(DateTime inActiveSince) => throw new NotSupportedException();
        public Task<IReadOnlyCollection<ProjectWithUpdateDateDto>> GetBlockedProjects() => throw new NotSupportedException();
        public Task<IReadOnlyCollection<FormerMasterCandidate>> GetFormerMasterCandidates() => throw new NotSupportedException();

        public Task<ProjectPersonalizedInfo[]> GetPersonalizedProjectsBySpecification(PersonalizedProjectListSpecification projectListSpecification) => throw new NotSupportedException();

        public Task<ProjectShortInfo[]> GetProjectsBySpecification(ProjectListSpecification projectListSpecification) => throw new NotSupportedException();

        public Task<bool> HasActiveProjects() => throw new NotSupportedException();

        public Task<ProjectPersonalizedInfo[]> GetProjectsByIds(UserIdentification? userId, ProjectIdentification[] ids) => throw new NotSupportedException();

        public Task<IReadOnlyCollection<ProjectAdvertisementCandidate>> GetPublicProjectsOpenForHotRoleAdvertisement(IReadOnlySet<Region>? regions = null) => throw new NotSupportedException();

        public Task<IReadOnlyCollection<ProjectAdvertisementCandidate>> GetPublicProjectsOpenedForClaimsInLastWeek(IReadOnlySet<Region>? regions = null) => throw new NotSupportedException();
    }
}
