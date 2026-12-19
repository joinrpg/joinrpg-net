using AngleSharp.Dom;
using Bunit;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectCommon.Fields;
using JoinRpg.Web.ProjectMasterTools.Fields;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.ProjectMasterTools.Test.Fields;

/// <summary>
/// Форма создания и правки поля: что можно менять в каком режиме, куда ведёт сохранение, как показываются ошибки.
/// </summary>
public class FieldEditFormTest : BunitContext
{
    private static readonly ProjectIdentification ProjectId = new(1);
    private static readonly ProjectFieldIdentification ExistingFieldId = new(ProjectId, 5);
    private static readonly ProjectFieldIdentification CreatedFieldId = new(ProjectId, 42);

    private const string ListUri = "https://localhost/1/fields/";

    private readonly RecordingClient client = new();

    public FieldEditFormTest()
    {
        Services.AddSingleton<IProjectFieldOperationsClient>(client);
        Services.AddSingleton<IProjectFieldUriLocator>(new FakeUriLocator());
        Services.AddSingleton<ICharacterGroupsClient>(new EmptyCharacterGroupsClient());
        _ = Services.AddJoinRpgWebComponents();
        _ = AddBunitPersistentComponentState();
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        JSInterop.Mode = JSRuntimeMode.Loose;
        // Форма на JoinEditForm: до загрузки WASM ввод загейчен, проверяем интерактивный режим.
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    private static ProjectFieldFormViewModel CreateModel(ProjectFieldViewType type = ProjectFieldViewType.String) => new()
    {
        ProjectId = ProjectId,
        Name = "Квента",
        FieldViewType = type,
        CanPlayerView = true,
    };

    private static ProjectFieldFormViewModel EditModel(
        ProjectFieldViewType type = ProjectFieldViewType.Number,
        FieldBoundToViewModel boundTo = FieldBoundToViewModel.Character,
        bool isActive = true) => new()
        {
            ProjectId = ProjectId,
            FieldId = ExistingFieldId,
            Name = "Сила",
            FieldViewType = type,
            FieldBoundTo = boundTo,
            CanPlayerView = true,
            IsActive = isActive,
        };

    private IRenderedComponent<FieldEditForm> RenderForm(ProjectFieldFormViewModel model)
        => Render<FieldEditForm>(p => p.Add(x => x.ProjectId, ProjectId).Add(x => x.Model, model));

    private static IElement? Row(IRenderedComponent<FieldEditForm> cut, string label)
        => cut.FindAll(".join-form-row").SingleOrDefault(r => r.QuerySelector(".join-form-row__label")?.TextContent == label);

    private string CurrentUri => Services.GetRequiredService<NavigationManager>().Uri;

    private static IElement SubmitButton(IRenderedComponent<FieldEditForm> cut) => cut.Find("button[type=submit]");

    [Fact]
    public void Create_TypeAndBindingAreSelectable_EditOnlyRowsHidden()
    {
        var cut = RenderForm(CreateModel());

        Row(cut, "Тип поля")!.QuerySelectorAll("input[type=radio]").Length.ShouldBe(Enum.GetValues<ProjectFieldViewType>().Length);
        Row(cut, "Привязано к")!.QuerySelectorAll("input[type=radio]").Length.ShouldBe(Enum.GetValues<FieldBoundToViewModel>().Length);
        Row(cut, "Доступно NPC").ShouldNotBeNull();
        Row(cut, "Программный ID").ShouldBeNull();
        Row(cut, "Включать в распечатки").ShouldBeNull();
        Row(cut, "Цена").ShouldBeNull();
        SubmitButton(cut).TextContent.ShouldContain("Добавить");
    }

    [Fact]
    public void Edit_TypeAndBindingShownAsText_EditOnlyRowsVisible()
    {
        var cut = RenderForm(EditModel(ProjectFieldViewType.Number));

        var typeRow = Row(cut, "Тип поля")!;
        typeRow.QuerySelectorAll("input").ShouldBeEmpty();
        typeRow.TextContent.ShouldContain("Число");
        var boundRow = Row(cut, "Привязано к")!;
        boundRow.QuerySelectorAll("input").ShouldBeEmpty();
        boundRow.TextContent.ShouldContain("персонажу");
        Row(cut, "Программный ID").ShouldNotBeNull();
        Row(cut, "Включать в распечатки").ShouldNotBeNull();
        Row(cut, "Цена").ShouldNotBeNull();
        Row(cut, "Доступно NPC").ShouldNotBeNull();
        SubmitButton(cut).TextContent.ShouldContain("Сохранить");
    }

    // Цену на самом поле вводят только у типов без списка значений, у выбора цена — на значениях.
    [Fact]
    public void Edit_TypeWithoutPriceOnField_NoPriceRow()
        => Row(RenderForm(EditModel(ProjectFieldViewType.Dropdown)), "Цена").ShouldBeNull();

    // NPC бывают только у персонажей.
    [Fact]
    public void Edit_ClaimField_NpcRowHidden()
        => Row(RenderForm(EditModel(boundTo: FieldBoundToViewModel.Claim)), "Доступно NPC").ShouldBeNull();

    [Fact]
    public void Edit_InactiveField_OffersRestore()
        => SubmitButton(RenderForm(EditModel(isActive: false))).TextContent.ShouldContain("Восстановить");

    [Theory]
    [InlineData(ProjectFieldViewType.Dropdown)]
    [InlineData(ProjectFieldViewType.MultiSelect)]
    [InlineData(ProjectFieldViewType.ScheduleTimeSlotField)]
    public void Create_FieldWithValueList_GoesToEditOfNewField(ProjectFieldViewType type)
    {
        var model = CreateModel(type);
        var cut = RenderForm(model);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => CurrentUri.ShouldBe("https://localhost/field/edit/42"));
        client.Created.ShouldBe([model]);
    }

    [Fact]
    public void Create_FieldWithoutValueList_GoesToList()
    {
        var cut = RenderForm(CreateModel(ProjectFieldViewType.String));

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => CurrentUri.ShouldBe(ListUri));
        client.Created.Count.ShouldBe(1);
        client.Updated.ShouldBeEmpty();
    }

    [Fact]
    public void Edit_UpdatesAndGoesToList()
    {
        var model = EditModel();
        var cut = RenderForm(model);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => CurrentUri.ShouldBe(ListUri));
        client.Updated.ShouldBe([model]);
        client.Created.ShouldBeEmpty();
    }

    [Fact]
    public void InvalidModel_NotSentAndErrorShown()
    {
        var model = CreateModel();
        model.IsPublic = true;
        model.CanPlayerView = false;
        var cut = RenderForm(model);

        cut.Find("form").Submit();

        // Ошибка видна под полями и не дублируется в общей сводке
        Row(cut, "Публичное (видно всем)")!.TextContent.ShouldContain("Нельзя скрыть публичное поле от игрока.");
        cut.FindAll(".validation-errors li").ShouldBeEmpty();
        client.Created.ShouldBeEmpty();
        CurrentUri.ShouldNotBe(ListUri);
    }

    [Fact]
    public void PriceOnUnsupportedType_ErrorShownInSummary()
    {
        // Строки «Цена» у выбора нет — ошибка должна быть видна в общей сводке
        var model = EditModel(ProjectFieldViewType.Dropdown);
        model.Price = 100;
        var cut = RenderForm(model);

        cut.Find("form").Submit();

        Row(cut, "Цена").ShouldBeNull();
        cut.Find(".validation-errors").TextContent.ShouldContain("Поле этого типа не поддерживает ввод цены.");
    }

    [Fact]
    public void ServerRefusal_ShownAsIs_ButtonsEnabledAgain()
    {
        const string refusal = "Проект заблокирован на время восстановления данных, изменения в нём сейчас невозможны";
        client.FailWith = new ServerProblemException(refusal);
        var cut = RenderForm(EditModel());

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => cut.Find(".join-alert").TextContent.Trim().ShouldBe(refusal));
        SubmitButton(cut).HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public void UnexpectedError_GenericTextShown()
    {
        client.FailWith = new HttpRequestException("Response status code does not indicate success: 502 (Bad Gateway).");
        var cut = RenderForm(EditModel());

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Не удалось сохранить поле"));
        cut.Markup.ShouldNotContain("Bad Gateway");
    }

    [Fact]
    public void WhileSaving_ButtonsDisabled()
    {
        client.Pending = new TaskCompletionSource();
        var cut = RenderForm(EditModel());

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => SubmitButton(cut).HasAttribute("disabled").ShouldBeTrue());
        client.Pending.SetResult();
        cut.WaitForAssertion(() => CurrentUri.ShouldBe(ListUri));
        // Браузер уходит со страницы не сразу — повторный клик не должен сохранить второй раз
        SubmitButton(cut).HasAttribute("disabled").ShouldBeTrue();
    }

    [Fact]
    public void NameTyped_WarningsFollowInput()
    {
        var cut = RenderForm(CreateModel());
        var nameInput = Row(cut, "Название поля")!.QuerySelector("input")!;
        cut.FindAll(".join-alert").ShouldBeEmpty();

        nameInput.Input("Медицинские противопоказания");

        cut.Find(".join-alert").TextContent.ShouldContain("медицинские данные");
    }

    private sealed class RecordingClient : IProjectFieldOperationsClient
    {
        public Exception? FailWith { get; set; }
        public TaskCompletionSource? Pending { get; set; }
        public List<ProjectFieldFormViewModel> Created { get; } = [];
        public List<ProjectFieldFormViewModel> Updated { get; } = [];

        public async Task<ProjectFieldIdentification> CreateField(ProjectFieldFormViewModel model)
        {
            await Complete();
            Created.Add(model);
            return CreatedFieldId;
        }

        public async Task UpdateField(ProjectFieldFormViewModel model)
        {
            await Complete();
            Updated.Add(model);
        }

        private async Task Complete()
        {
            if (Pending is not null)
            {
                await Pending.Task;
            }
            if (FailWith is not null)
            {
                throw FailWith;
            }
        }

        public Task Delete(ProjectFieldIdentification fieldId) => throw new NotSupportedException();
        public Task DeleteVariant(ProjectFieldVariantIdentification variantId) => throw new NotSupportedException();
        public Task DeleteUnusedVariants(ProjectFieldIdentification fieldId) => throw new NotSupportedException();
        public Task CreateTimeSlots(TimeSlotMassAddRequest request) => throw new NotSupportedException();
        public Task SortTimeSlotsByStartTime(ProjectFieldIdentification fieldId) => throw new NotSupportedException();
        public Task SortVariantsByLabel(ProjectFieldIdentification fieldId) => throw new NotSupportedException();
        public Task CreateVariants(FieldValuesMassAddRequest request) => throw new NotSupportedException();
        public Task<ProjectFieldSettingsViewModel> GetFieldSettings(ProjectIdentification projectId) => throw new NotSupportedException();
        public Task SaveFieldSettings(ProjectFieldSettingsViewModel model) => throw new NotSupportedException();
        public Task<ProjectFieldFormViewModel> GetFieldForEdit(ProjectFieldIdentification fieldId) => throw new NotSupportedException();
    }

    private sealed class FakeUriLocator : IProjectFieldUriLocator
    {
        public Uri GetListUri(ProjectIdentification projectId) => new($"https://localhost/{projectId.Value}/fields/");
        public Uri GetEditUri(ProjectFieldIdentification fieldId) => new($"https://localhost/field/edit/{fieldId.ProjectFieldId}");
        public Uri GetCreateVariantUri(ProjectFieldIdentification fieldId) => throw new NotSupportedException();
        public Uri GetEditVariantUri(ProjectFieldVariantIdentification variantId) => throw new NotSupportedException();
        public Uri GetFieldSettingsUri(ProjectIdentification projectId) => throw new NotSupportedException();
        public Uri GetContactSettingsUri(ProjectIdentification projectId) => new($"https://localhost/{projectId.Value}/project/settings#settings-contacts");
    }

    private sealed class EmptyCharacterGroupsClient : ICharacterGroupsClient
    {
        public Task<List<CharacterGroupDto>> GetRealCharacterGroups(int projectId) => Task.FromResult(new List<CharacterGroupDto>());
        public Task<List<CharacterGroupDto>> GetCharacterGroupsWithSpecial(int projectId) => Task.FromResult(new List<CharacterGroupDto>());
        public Task<List<CharacterGroupDto>> GetValidParentGroups(CharacterGroupIdentification groupId) => Task.FromResult(new List<CharacterGroupDto>());
    }
}
