using Bunit;
using JoinRpg.DomainTypes;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectCommon.Claims;
using JoinRpg.Web.ProjectMasterTools.CaptainRules;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.ProjectMasterTools.Test.CaptainRules;

/// <summary>Форма добавления капитана: отправка формы отдаёт модель родителю (#6692).</summary>
public class CaptainRuleFormTest : BunitContext
{
    public CaptainRuleFormTest()
    {
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        // Селекторы ходят на сервер — для отправки формы они не важны.
        _ = ComponentFactories.AddStub<SingleCharacterGroupSelector>();
        _ = ComponentFactories.AddStub<ClaimSelector>();
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Fact]
    public async Task SubmitPassesModelToParent()
    {
        AddCaptainRuleViewModel? submitted = null;
        var cut = Render<CaptainRuleForm>(parameters => parameters
            .Add(p => p.ProjectId, new ProjectIdentification(123))
            .Add(p => p.OnSubmit, (AddCaptainRuleViewModel model) => submitted = model)
            .Add(p => p.OnCancelAdd, () => { }));

        await cut.Find("form").SubmitAsync();

        submitted.ShouldNotBeNull();
    }
}
