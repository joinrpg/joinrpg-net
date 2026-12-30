using System.Text.Json;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DataModel.Mocks.Fakes;
using JoinRpg.DomainTypes;
using JoinRpg.Interfaces;
using JoinRpg.WebPortal.Managers.Projects;
using JoinRpg.XGameApi.Contract;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ProjectFieldInfo = JoinRpg.XGameApi.Contract.ProjectFieldInfo;
using ProjectFieldVariant = JoinRpg.XGameApi.Contract.ProjectFieldVariant;

namespace JoinRpg.Mcp.Test;

public class ProjectMcpToolsTests
{
    private static ProjectMcpTools Tools => new(
        new FakeProjectApiViewService(), new FakeCurrentUserAccessor(), McpPersonalDataTests.CreateAuthContext("1"));

    /// <summary>В MCP enum'ы уходят строками: число модели ничего не говорит.</summary>
    [Fact]
    public async Task PermissionsAreStrings()
    {
        var result = await Tools.GetMasters(new(1));

        var master = JsonSerializer.SerializeToElement(result, McpToolRegistration.SerializerOptions)[0];
        master.GetProperty("userId").GetString().ShouldBe("UserId(5)");
        master.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()).ShouldBe(["CanManageClaims"]);
        master.TryGetProperty("description", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task ListProjects_ReturnsOnlyGranted()
        => (await Tools.ListProjects()).ShouldHaveSingleItem().ProjectId.ShouldBe(new ProjectIdentification(1));

    [Fact]
    public async Task Overview_HasOnlyActiveFieldsAndVariantNames()
    {
        var overview = JsonSerializer.SerializeToElement(
            await Tools.GetProjectOverview(new(1)), McpToolRegistration.SerializerOptions);

        overview.GetRawText().ShouldBe(
            """
            {"projectId":"Project(1)","projectName":"Игра","fields":[
            {"projectFieldId":"ProjectFieldId(1-2)","fieldName":"Раса","fieldType":"Dropdown","boundTo":"Character","mandatoryStatus":"Optional","validForNpc":true,"showForGroups":["Город","CharacterGroupId(1-99)"],"variants":["Эльф"]},
            {"projectFieldId":"ProjectFieldId(1-4)","fieldName":"Имя","fieldType":"String","boundTo":"Character","mandatoryStatus":"Required","validForNpc":true,"isNameField":true},
            {"projectFieldId":"ProjectFieldId(1-7)","fieldName":"Клан","fieldType":"MultiSelect","boundTo":"Character","mandatoryStatus":"Required","validForNpc":true,"showForGroups":["Раса: любой вариант","Раса: Эльф","Раса: Удалённый (удалён)"],"variants":[]}
            ]}
            """.ReplaceLineEndings(""));
    }

    [Fact]
    public async Task Fields_HaveVariantAndGroupIds()
    {
        var list = (await Tools.GetProjectFields([new(1, 2)])).ShouldHaveSingleItem();

        list.ProjectFieldId.ShouldBe(new ProjectFieldIdentification(1, 2));
        list.SpecialGroupId.ShouldBe(new CharacterGroupIdentification(1, 20));
        list.ShowForGroupIds.ShouldBe([new CharacterGroupIdentification(1, 21), new CharacterGroupIdentification(1, 99)]);
        var variants = list.ValueList.ShouldNotBeNull();
        variants.Select(variant => (variant.ProjectFieldVariantId, variant.IsActive)).ShouldBe(
            [(new ProjectFieldVariantIdentification(1, 2, 3), true), (new ProjectFieldVariantIdentification(1, 2, 5), false)]);
        variants[0].CharacterGroupId.ShouldBe(new CharacterGroupIdentification(1, 22));
    }

    /// <summary>Описание инструмента называет значения словами, поэтому и в ответе они строкой.</summary>
    [Fact]
    public async Task Fields_EditAccessIsString()
        => JsonSerializer.SerializeToElement(await Tools.GetProjectFields([new(1, 2)]), McpToolRegistration.SerializerOptions)[0]
            .GetProperty("editAccess").GetString().ShouldBe("PlayerAfterApproval");

    /// <summary>В значениях персонажа остаются id удалённых полей, а в обзоре этих полей нет.</summary>
    [Fact]
    public async Task Fields_DeletedFieldIsReturnedById()
    {
        var field = (await Tools.GetProjectFields([new(1, 6)])).ShouldHaveSingleItem();

        field.FieldName.ShouldBe("Старое");
        field.IsActive.ShouldBeFalse();
        field.ValueList.ShouldBeNull();
        field.SpecialGroupId.ShouldBeNull();
    }

    [Fact]
    public async Task Fields_UnknownId_IsRefused()
        => (await Should.ThrowAsync<McpException>(() => Tools.GetProjectFields([new(1, 2), new(1, 777)])))
            .Message.ShouldContain("Не найдены поля: ProjectFieldId(1-777).");

    [Fact]
    public async Task Fields_TooMany_IsRefused()
        => (await Should.ThrowAsync<McpException>(() => Tools.GetProjectFields(
                [.. Enumerable.Range(1, ProjectMcpTools.MaxFieldsPerCall + 1).Select(id => new ProjectFieldIdentification(1, id))])))
            .Message.ShouldContain("не больше 50");

    [Fact]
    public async Task Groups_HaveNoSpecialGroups()
    {
        var groups = await Tools.GetProjectGroups(new(1));

        groups.Select(group => group.CharacterGroupId).ShouldBe(
            [new CharacterGroupIdentification(1, 19), new CharacterGroupIdentification(1, 21)]);
        groups.Last().DirectParentGroupIds.ShouldBe([new CharacterGroupIdentification(1, 19)]);
    }

    /// <summary>
    /// Кириллица в ответе — буквами, а не \u0420: так она занимает в контексте модели в шесть раз меньше символов.
    /// Проверяется через SDK, потому что текст ответа собирает он.
    /// </summary>
    [Fact]
    public async Task Cyrillic_IsNotEscaped()
    {
        var services = new ServiceCollection()
            .AddSingleton<IProjectApiViewService>(new FakeProjectApiViewService())
            .AddSingleton<ICurrentUserAccessor>(new FakeCurrentUserAccessor())
            .AddSingleton(McpPersonalDataTests.CreateAuthContext("1"));
        _ = services.AddMcpServer().WithJoinTools<ProjectMcpTools>();
        await using var provider = services.BuildServiceProvider();
        await using var server = McpServer.Create(
            new StreamServerTransport(Stream.Null, Stream.Null), new McpServerOptions(), serviceProvider: provider);

        var result = await provider.GetServices<McpServerTool>().Single(tool => tool.ProtocolTool.Name == "list_projects")
            .InvokeAsync(new RequestContext<CallToolRequestParams>(
                server,
                new JsonRpcRequest { Method = RequestMethods.ToolsCall },
                new CallToolRequestParams { Name = "list_projects" })
            {
                Services = provider,
            });

        result.Content.ShouldHaveSingleItem().ShouldBeOfType<TextContentBlock>().Text
            .ShouldBe("""[{"projectId":"Project(1)","projectName":"Игра"}]""");
    }

    private sealed class FakeProjectApiViewService : IProjectApiViewService
    {
        public Task<IReadOnlyCollection<ProjectMaster>> GetMasters(ProjectIdentification projectId)
            => Task.FromResult<IReadOnlyCollection<ProjectMaster>>(
            [
                new ProjectMaster
                {
                    UserId = 5,
                    DisplayName = "Вася",
                    Role = "Мастер по боёвке",
                    Description = null,
                    Permissions = [MasterPermissionApi.CanManageClaims],
                    ExternalKeys = ["can_view_economic_data"],
                },
            ]);

        public async Task<ProjectFieldsMetadata> GetFieldsMetadata(ProjectIdentification projectId)
        {
            var overview = await GetOverview(projectId);
            return new ProjectFieldsMetadata { ProjectId = 1, ProjectName = overview.ProjectName, Fields = overview.Fields };
        }

        public Task<ProjectOverview> GetOverview(ProjectIdentification projectId) => Task.FromResult(new ProjectOverview
        {
            ProjectId = 1,
            ProjectName = "Игра",
            Fields =
            [
                new ProjectFieldInfo
                {
                    ProjectFieldId = 2,
                    FieldName = "Раса",
                    FieldType = "Dropdown",
                    IsActive = true,
                    ValidForNpc = true,
                    SpecialGroupId = 20,
                    EditAccess = FieldEditAccessApi.PlayerAfterApproval,
                    ShowForGroupIds = [21, 99],
                    ValueList =
                    [
                        new ProjectFieldVariant { ProjectFieldVariantId = 3, Label = "Эльф", IsActive = true, CharacterGroupId = 22 },
                        new ProjectFieldVariant { ProjectFieldVariantId = 5, Label = "Удалённый", IsActive = false, CharacterGroupId = 23 },
                    ],
                },
                new ProjectFieldInfo
                {
                    ProjectFieldId = 4,
                    FieldName = "Имя",
                    FieldType = "String",
                    IsActive = true,
                    IsNameField = true,
                    ValidForNpc = true,
                    MandatoryStatus = FieldMandatoryStatusApi.Required,
                    ValueList = [],
                },
                // Все варианты удалены.
                new ProjectFieldInfo
                {
                    ProjectFieldId = 7,
                    FieldName = "Клан",
                    FieldType = "MultiSelect",
                    IsActive = true,
                    ValidForNpc = true,
                    MandatoryStatus = FieldMandatoryStatusApi.Required,
                    ShowForGroupIds = [20, 22, 23],
                    ValueList = [new ProjectFieldVariant { ProjectFieldVariantId = 8, Label = "Волки", IsActive = false }],
                },
                new ProjectFieldInfo { ProjectFieldId = 6, FieldName = "Старое", FieldType = "String", IsActive = false, ValueList = [] },
            ],
            Groups =
            [
                new ProjectOverviewGroup { CharacterGroupId = 19, CharacterGroupName = "Все", DirectParentGroupIds = [] },
                new ProjectOverviewGroup { CharacterGroupId = 20, CharacterGroupName = "Раса", DirectParentGroupIds = [19], IsSpecial = true },
                new ProjectOverviewGroup { CharacterGroupId = 22, CharacterGroupName = "Эльф", DirectParentGroupIds = [20], IsSpecial = true },
                new ProjectOverviewGroup { CharacterGroupId = 21, CharacterGroupName = "Город", DirectParentGroupIds = [19] },
            ],
        });

        public Task<IEnumerable<ProjectHeader>> GetActiveProjects(UserIdentification userId) => throw new NotSupportedException();

        public Task<IEnumerable<ProjectHeader>> ListMasterProjects(UserIdentification userId)
            => Task.FromResult<IEnumerable<ProjectHeader>>(
                [new() { ProjectId = 1, ProjectName = "Игра" }, new() { ProjectId = 2, ProjectName = "Не выбранная" }]);
    }
}
