using Bunit;
using JoinRpg.DomainTypes;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectMasterTools.ResponsibleMaster;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.ProjectMasterTools.Test.ResponsibleMaster;

/// <summary>Форма добавления правила ответственного мастера: отправка формы отдаёт модель родителю (#6692).</summary>
public class AddResponsibleMasterRuleFormTest : BunitContext
{
    public AddResponsibleMasterRuleFormTest()
    {
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        // Селекторы ходят на сервер — для отправки формы они не важны.
        _ = ComponentFactories.AddStub<SingleCharacterGroupSelector>();
        _ = ComponentFactories.AddStub<MasterSelector>();
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    [Fact]
    public async Task SubmitPassesModelToParent()
    {
        AddRespMasterRuleViewModel? submitted = null;
        var cut = Render<AddResponsibleMasterRuleForm>(parameters => parameters
            .Add(p => p.ProjectId, new ProjectIdentification(123))
            .Add(p => p.OnSubmit, (AddRespMasterRuleViewModel model) => submitted = model)
            .Add(p => p.OnCancelAdd, () => { }));

        await cut.Find("form").SubmitAsync();

        submitted.ShouldNotBeNull();
    }
}
