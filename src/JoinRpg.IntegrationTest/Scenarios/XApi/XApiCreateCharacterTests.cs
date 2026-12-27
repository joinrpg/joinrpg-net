using JoinRpg.Data.Interfaces;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Interfaces;
using JoinRpg.Services.Interfaces.Projects;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.IntegrationTest.Scenarios.XApi;

[Collection("XApi")]
public class XApiCreateCharacterTests(XApiMasterFixture fixture)
{
    [Fact]
    public async Task CreatePlayerCharacter_Success()
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        var header = await fixture.MasterClient.CreateCharacterAsync(projectId, new CreateCharacterRequest
        {
            CharacterType = CharacterTypeApi.Player,
        });
        header.CharacterId.ShouldBePositive();
        header.IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task CreateNonPlayerCharacter_Success()
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        var header = await fixture.MasterClient.CreateCharacterAsync(projectId, new CreateCharacterRequest
        {
            CharacterType = CharacterTypeApi.NonPlayer,
        });
        header.CharacterId.ShouldBePositive();
        header.IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task CreateSlotCharacter_Success()
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        var header = await fixture.MasterClient.CreateCharacterAsync(projectId, new CreateCharacterRequest
        {
            CharacterType = CharacterTypeApi.Slot,
            SlotName = "Тестовый шаблон",
        });
        header.CharacterId.ShouldBePositive();
        header.IsActive.ShouldBeTrue();
    }

    /// <summary>
    /// В пустом проекте нет поля имени, поэтому имя шаблона берётся только из SlotName:
    /// его отсутствие — ошибка запроса.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task CreateSlotWithoutName_ProjectWithoutNameField_Returns400(string? slotName)
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId, ProjectTypeDto.EmptyProject);

        var error = await Should.ThrowAsync<HttpRequestException>(
            () => fixture.MasterClient.CreateCharacterAsync(projectId, new CreateCharacterRequest
            {
                CharacterType = CharacterTypeApi.Slot,
                SlotName = slotName,
            }));

        error.StatusCode.ShouldBe(System.Net.HttpStatusCode.BadRequest);
    }

    /// <summary>
    /// Поле ограничено группой, в которую новый персонаж не входит, или это поле заявки, а заявки у него нет.
    /// </summary>
    [Theory]
    [InlineData(FieldBoundTo.Character)]
    [InlineData(FieldBoundTo.Claim)]
    public async Task CreateCharacter_WithUnavailableField_Returns400(FieldBoundTo boundTo)
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        var fieldId = await fixture.Factory.Services.RunAsAsync(fixture.MasterUserId, async sp =>
        {
            var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId);
            var groupId = await sp.GetRequiredService<ICharacterGroupService>().AddCharacterGroup(
                projectId,
                "Маги",
                isPublic: true,
                parentCharacterGroupIds: [projectInfo.GroupTree.RootGroupId],
                description: "");
            return await sp.GetRequiredService<IFieldSetupService>().AddField(new CreateFieldRequest(
                projectId,
                ProjectFieldType.String,
                "Заклинания",
                fieldHint: "",
                canPlayerEdit: false,
                visibility: ProjectFieldVisibility.Public,
                fieldBoundTo: boundTo,
                MandatoryStatus.Optional,
                showForGroups: boundTo == FieldBoundTo.Character ? [groupId] : [],
                validForNpc: boundTo == FieldBoundTo.Character,
                includeInPrint: false,
                showForUnapprovedClaims: false,
                price: 0,
                masterFieldHint: "",
                programmaticValue: null));
        });

        var error = await Should.ThrowAsync<HttpRequestException>(
            () => fixture.MasterClient.CreateCharacterAsync(projectId, new CreateCharacterRequest
            {
                FieldValues = { [fieldId.ProjectFieldId] = System.Text.Json.JsonSerializer.SerializeToElement("Огненный шар") },
            }));

        error.StatusCode.ShouldBe(System.Net.HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateNonPlayerHot_ThrowsException()
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        await Should.ThrowAsync<HttpRequestException>(
            () => fixture.MasterClient.CreateCharacterAsync(projectId, new CreateCharacterRequest
            {
                CharacterType = CharacterTypeApi.NonPlayer,
                IsHot = true,
            }));
    }

    [Theory]
    [InlineData(ProjectTypeDto.Larp)]
    [InlineData(ProjectTypeDto.Convention)]
    [InlineData(ProjectTypeDto.ConventionProgram)]
    [InlineData(ProjectTypeDto.EmptyProject)]
    public async Task CreateCharacter_AllProjectTypes_Success(ProjectTypeDto projectType)
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId, projectType);
        var header = await fixture.MasterClient.CreateCharacterAsync(projectId, new CreateCharacterRequest());
        header.CharacterId.ShouldBePositive();
    }

    /// <summary>
    /// Когда в проекте есть обычная группа, список групп персонажа обязателен. Клиент API группы не
    /// задаёт, поэтому персонаж попадает в корневую, а не роняет запрос 500-й (#6765).
    /// </summary>
    [Fact]
    public async Task CreateCharacter_ProjectWithRegularGroup_PlacedInRootGroup()
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        var rootGroupId = await fixture.Factory.Services.RunAsAsync(fixture.MasterUserId, async sp =>
        {
            var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId);
            _ = await sp.GetRequiredService<ICharacterGroupService>().AddCharacterGroup(
                projectId,
                "Отряд",
                isPublic: true,
                parentCharacterGroupIds: [projectInfo.GroupTree.RootGroupId],
                description: "");
            return projectInfo.GroupTree.RootGroupId;
        });

        var header = await fixture.MasterClient.CreateCharacterAsync(projectId, new CreateCharacterRequest());

        var character = await fixture.MasterClient.GetCharacterAsync(projectId, header.CharacterId);
        character.Groups.ShouldHaveSingleItem().CharacterGroupId.ShouldBe(rootGroupId.CharacterGroupId);
    }

    /// <summary>Настройки, заданные при создании, видны при чтении (#6512).</summary>
    [Fact]
    public async Task CreateCharacter_TypeSettings_AreReturnedOnRead()
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId, ProjectTypeDto.EmptyProject);

        var closed = await CreateAndRead(new CreateCharacterRequest
        {
            CharacterVisibility = CharacterVisibilityApi.PlayerHidden,
            IsAcceptingClaims = false,
        });
        closed.CharacterType.ShouldBe(CharacterTypeApi.Player);
        closed.CharacterVisibility.ShouldBe(CharacterVisibilityApi.PlayerHidden);
        closed.IsAcceptingClaims.ShouldBeFalse();
        closed.IsHot.ShouldBeFalse();
        closed.SlotName.ShouldBeNull();

        var npc = await CreateAndRead(new CreateCharacterRequest
        {
            CharacterType = CharacterTypeApi.NonPlayer,
            CharacterVisibility = CharacterVisibilityApi.Private,
        });
        npc.CharacterType.ShouldBe(CharacterTypeApi.NonPlayer);
        npc.CharacterVisibility.ShouldBe(CharacterVisibilityApi.Private);
        npc.IsAcceptingClaims.ShouldBeFalse();

        var slot = await CreateAndRead(new CreateCharacterRequest
        {
            CharacterType = CharacterTypeApi.Slot,
            IsHot = true,
            SlotLimit = 5,
            SlotName = "Стражник",
        });
        slot.CharacterType.ShouldBe(CharacterTypeApi.Slot);
        slot.CharacterVisibility.ShouldBe(CharacterVisibilityApi.Public);
        slot.IsHot.ShouldBeTrue();
        slot.IsAcceptingClaims.ShouldBeTrue();
        slot.SlotLimit.ShouldBe(5);
        slot.SlotName.ShouldBe("Стражник");

        async Task<CharacterInfo> CreateAndRead(CreateCharacterRequest request)
        {
            var header = await fixture.MasterClient.CreateCharacterAsync(projectId, request);
            return await fixture.MasterClient.GetCharacterAsync(projectId, header.CharacterId);
        }
    }

    [Fact]
    public async Task WithoutAuth_Returns401()
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        await Should.ThrowAsync<HttpRequestException>(
            () => fixture.AnonymousXApiClient.CreateCharacterAsync(projectId, new CreateCharacterRequest()));
    }
}
