using JoinRpg.DataModel.Extensions;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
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

    [Fact]
    public async Task CreateForm_ForUnknownGroup_ReturnsNotFound()
    {
        var mock = new MockedProject();
        var controller = CreateController(mock, new RecordingCharacterService());

        var result = await controller.Create(mock.ProjectInfo.ProjectId, charactergroupid: 100500);

        result.ShouldBeOfType<NotFoundResult>();
    }

    /// <summary>Удалённая группа — не 404: форма открывается и по ней.</summary>
    [Fact]
    public async Task CreateForm_ForInactiveGroup_IsShown()
    {
        var mock = new MockedProject();
        mock.Group.IsActive = false;
        mock.ReInitProjectInfo();
        var controller = CreateController(mock, new RecordingCharacterService());

        var result = await controller.Create(mock.ProjectInfo.ProjectId, mock.Group.CharacterGroupId);

        var viewModel = result.ShouldBeOfType<ViewResult>().Model.ShouldBeOfType<AddCharacterViewModel>();
        viewModel.ProjectId.ShouldBe(mock.Project.ProjectId);
        viewModel.ProjectName.ShouldBe(mock.Project.ProjectName);
        viewModel.ParentCharacterGroupIds.ShouldBe([mock.Group.GetId()]);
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
        // Остальные зависимости на пути Create не используются.
        => new(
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
}
