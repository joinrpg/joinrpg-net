using Bunit;
using JoinRpg.DomainTypes;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectMasterTools.Fields;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.ProjectMasterTools.Test.Fields;

public class FieldNameWarningsTest : BunitContext
{
    private static readonly ProjectIdentification ProjectId = new(1);

    public FieldNameWarningsTest()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IProjectFieldUriLocator>(new FakeUriLocator());
    }

    private IRenderedComponent<FieldNameWarnings> RenderWarnings(string? name = null)
        => Render<FieldNameWarnings>(p => p.Add(c => c.ProjectId, ProjectId).Add(c => c.Name, name));

    [Fact]
    public void SubscribesToServerInput()
    {
        var module = JSInterop.SetupModule("/_content/JoinRpg.Web.ProjectMasterTools/field-name-warnings.js");
        module.SetupVoid("subscribe", _ => true);

        _ = RenderWarnings();

        module.VerifyInvoke("subscribe").Arguments[0].ShouldBe("field_Name");
    }

    [Fact]
    public void NeutralName_NoWarnings()
        => RenderWarnings("Квента").FindAll(".join-alert").ShouldBeEmpty();

    [Fact]
    public void ProfileDuplicate_WarnsWithLinkToContactSettings()
    {
        var cut = RenderWarnings("ФИО игрока");

        cut.Find(".join-alert").TextContent.ShouldContain("дублирует информацию, которая уже заполнена игроком в профиле");
        cut.Find(".join-alert a").GetAttribute("href").ShouldBe("https://localhost/1/project/settings#settings-contacts");
    }

    [Fact]
    public void MedicalName_WarnsAboutMedicalData()
        => RenderWarnings("Медицинские противопоказания").Find(".join-alert").TextContent.ShouldContain("медицинские данные");

    [Fact]
    public void FoodAllergies_NoWarnings()
        => RenderWarnings("Пищевые аллергии").FindAll(".join-alert").ShouldBeEmpty();

    [Fact]
    public void NameTyped_WarningsFollowInput()
    {
        var cut = RenderWarnings("Квента");

        cut.InvokeAsync(() => cut.Instance.OnNameChanged("ФИО"));
        cut.FindAll(".join-alert").Count.ShouldBe(1);

        cut.InvokeAsync(() => cut.Instance.OnNameChanged("Квента"));
        cut.FindAll(".join-alert").ShouldBeEmpty();
    }

    // Режим Blazor-формы: JS не трогаем, подсказки следуют за параметром Name.
    [Fact]
    public void WithoutInputId_DoesNotSubscribe()
    {
        JSInterop.Mode = JSRuntimeMode.Strict;

        _ = Render<FieldNameWarnings>(p => p.Add(c => c.ProjectId, ProjectId).Add(c => c.Name, "Квента").Add(c => c.InputId, null));

        JSInterop.Invocations.ShouldBeEmpty();
    }

    [Fact]
    public void WithoutInputId_WarningsFollowNameParameter()
    {
        var cut = Render<FieldNameWarnings>(p => p.Add(c => c.ProjectId, ProjectId).Add(c => c.Name, "Квента").Add(c => c.InputId, null));
        cut.FindAll(".join-alert").ShouldBeEmpty();

        cut.Render(p => p.Add(c => c.Name, "ФИО"));
        cut.FindAll(".join-alert").Count.ShouldBe(1);

        cut.Render(p => p.Add(c => c.Name, "Квента"));
        cut.FindAll(".join-alert").ShouldBeEmpty();
    }

    private class FakeUriLocator : IProjectFieldUriLocator
    {
        public Uri GetListUri(ProjectIdentification projectId) => throw new NotSupportedException();
        public Uri GetEditUri(ProjectFieldIdentification fieldId) => throw new NotSupportedException();
        public Uri GetCreateVariantUri(ProjectFieldIdentification fieldId) => throw new NotSupportedException();
        public Uri GetEditVariantUri(ProjectFieldVariantIdentification variantId) => throw new NotSupportedException();
        public Uri GetFieldSettingsUri(ProjectIdentification projectId) => throw new NotSupportedException();
        public Uri GetContactSettingsUri(ProjectIdentification projectId) => new($"https://localhost/{projectId.Value}/project/settings#settings-contacts");
    }
}
