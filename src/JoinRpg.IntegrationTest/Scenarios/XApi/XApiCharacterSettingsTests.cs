using System.Net;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Interfaces.Projects;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.IntegrationTest.Scenarios.XApi;

/// <summary>Смена типа и видимости существующего персонажа (#6512).</summary>
[Collection("XApi")]
public class XApiCharacterSettingsTests(XApiMasterFixture fixture)
{
    private static CharacterSettingsRequest Settings(CharacterTypeApi type, string? slotName = null, int? slotLimit = null) => new()
    {
        CharacterType = type,
        CharacterVisibility = CharacterVisibilityApi.PlayerHidden,
        IsHot = false,
        IsAcceptingClaims = true,
        SlotName = slotName,
        SlotLimit = slotLimit,
    };

    private async Task<(int ProjectId, int CharacterId)> CreateCharacter()
    {
        // В пустом проекте нет поля имени, поэтому название шаблона берётся из SlotName.
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId, ProjectTypeDto.EmptyProject);
        var header = await fixture.MasterClient.CreateCharacterAsync(projectId, new CreateCharacterRequest());
        return (projectId, header.CharacterId);
    }

    [Fact]
    public async Task ChangesTypeThereAndBack()
    {
        var (projectId, characterId) = await CreateCharacter();
        var original = await fixture.MasterClient.GetCharacterAsync(projectId, characterId);

        var slot = await Change(Settings(CharacterTypeApi.Slot, "Стражник", slotLimit: 5));
        slot.CharacterType.ShouldBe(CharacterTypeApi.Slot);
        slot.CharacterVisibility.ShouldBe(CharacterVisibilityApi.PlayerHidden);
        slot.CharacterName.ShouldBe("Стражник");
        slot.SlotLimit.ShouldBe(5);
        slot.Groups.Select(g => g.CharacterGroupId).ShouldBe(original.Groups.Select(g => g.CharacterGroupId));

        var player = await Change(Settings(CharacterTypeApi.Player));
        player.CharacterType.ShouldBe(CharacterTypeApi.Player);
        player.SlotLimit.ShouldBeNull();
        player.CharacterName.ShouldBe("Стражник", "прежнее имя сохраняется, как и при правке на сайте");

        async Task<CharacterInfo> Change(CharacterSettingsRequest request)
        {
            var response = await fixture.MasterClient.SetCharacterSettingsRawAsync(projectId, characterId, request);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            return (await response.Content.ReadFromJsonAsync<CharacterInfo>()).ShouldNotBeNull();
        }
    }

    /// <summary>
    /// Имя персонажа здесь живёт в поле: SlotName его не меняет. А пустое поле имени при сохранении получает текущее имя —
    /// значение по умолчанию, как и при правке на сайте.
    /// </summary>
    [Fact]
    public async Task ProjectWithNameField_IgnoresSlotName_AndFillsDefaults()
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        var nameFieldId = (await fixture.MasterClient.GetFieldsMetadataAsync(projectId)).Fields.Single(f => f.IsNameField).ProjectFieldId;
        var header = await fixture.MasterClient.CreateCharacterAsync(projectId, new CreateCharacterRequest());
        var original = await fixture.MasterClient.GetCharacterAsync(projectId, header.CharacterId);

        var response = await fixture.MasterClient.SetCharacterSettingsRawAsync(
            projectId, header.CharacterId, Settings(CharacterTypeApi.Slot, "Другое имя"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var changed = (await response.Content.ReadFromJsonAsync<CharacterInfo>()).ShouldNotBeNull();
        changed.CharacterType.ShouldBe(CharacterTypeApi.Slot);
        changed.CharacterName.ShouldBe(original.CharacterName);
        changed.Fields.Single(f => f.ProjectFieldId == nameFieldId).Value.ShouldBe(original.CharacterName);
    }

    public static TheoryData<object> InvalidRequests => new()
    {
        // Пропущенная видимость не должна молча стать Public.
        new { characterType = 1, isHot = false, isAcceptingClaims = true },
        new { characterType = 1, characterVisibility = 0, isHot = true, isAcceptingClaims = true },
        new { characterType = 0, characterVisibility = 0, isHot = false, isAcceptingClaims = true, slotLimit = 1 },
        new { characterType = 2, characterVisibility = 0, isHot = false, isAcceptingClaims = true, slotName = "Маг", slotLimit = -1 },
        new { characterType = 2, characterVisibility = 0, isHot = false, isAcceptingClaims = true },
        new { characterType = 42, characterVisibility = 0, isHot = false, isAcceptingClaims = true },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests), DisableDiscoveryEnumeration = true)]
    public async Task InvalidSettings_Return400(object request)
    {
        var (projectId, characterId) = await CreateCharacter();

        var response = await fixture.MasterClient.SetCharacterSettingsRawAsync(projectId, characterId, request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await fixture.MasterClient.GetCharacterAsync(projectId, characterId)).CharacterType.ShouldBe(CharacterTypeApi.Player);
    }

    [Fact]
    public async Task UnknownCharacter_Returns404()
    {
        var (projectId, _) = await CreateCharacter();

        var response = await fixture.MasterClient.SetCharacterSettingsRawAsync(projectId, int.MaxValue, Settings(CharacterTypeApi.Player));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
