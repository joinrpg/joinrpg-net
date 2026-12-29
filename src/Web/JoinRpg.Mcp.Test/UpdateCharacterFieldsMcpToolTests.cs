using System.Text.Json;
using JoinRpg.Domain;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.WebPortal.Managers.Characters;
using JoinRpg.XGameApi.Contract;
using ModelContextProtocol;

namespace JoinRpg.Mcp.Test;

public class UpdateCharacterFieldsMcpToolTests
{
    private readonly FakeCharacters characters = new();

    private Task<McpCharacterInfo> Update(string scopes = "joinrpg.read joinrpg.characters.write", params McpFieldValue?[] fields)
        => new CharacterMcpTools(
                characters,
                new CreateCharacterMcpToolTests.NoSearch(),
                new CreateCharacterMcpToolTests.FakeProjects(),
                new CreateCharacterMcpToolTests.FakeCharacterUriLocator(),
                McpPersonalDataTests.CreateAuthContext("1", scopes))
            .UpdateCharacterFields(
                characterId: new(1, 10),
                fields.Length == 0
                    ? [new McpFieldValue { FieldId = new(1, 5), Value = "Гэндальф" }]
                    : [.. fields.Select(field => field!)]);

    [Fact]
    public async Task PassesFields_AndReturnsCharacter()
    {
        var result = await Update();

        var (id, fields) = characters.Saved.ShouldNotBeNull();
        id.ShouldBe(new CharacterIdentification(1, 10));
        fields.ShouldHaveSingleItem().Value.GetString().ShouldBe("Гэндальф");
        result.CharacterId.ShouldBe(new CharacterIdentification(1, 10));
        result.DetailsUrl.ShouldBe("https://example.com/1/character/10");
    }

    [Fact]
    public async Task NullInsteadOfFieldOrVariant_IsRefusedWithExplanation()
    {
        foreach (var field in new[] { null, new McpFieldValue { FieldId = new(1, 6), VariantIds = [null!] } })
        {
            (await Should.ThrowAsync<McpException>(() => Update(fields: field))).Message.ShouldContain("null вместо id");
        }
        characters.Saved.ShouldBeNull();
    }

    [Fact]
    public async Task WithoutScope_Throws()
    {
        (await Should.ThrowAsync<McpException>(() => Update(scopes: "joinrpg.read joinrpg.comments.write")))
            .Message.ShouldContain("joinrpg.characters.write");
        characters.Saved.ShouldBeNull();
    }

    public static TheoryData<Exception, string> Refusals => new()
    {
        { new JoinRpgEntityNotFoundException(10, "Character"), "персонажа CharacterId(1-10) нет" },
        { new ProjectNotFoundException(new ProjectIdentification(1)), "проект Project(1) не найден" },
        { new ProjectDeactivatedException(new ProjectIdentification(1)), "в архиве" },
        {
            new CharacterFieldRequiredException(
                "Имя", new ProjectFieldIdentification(new ProjectIdentification(1), 5), new CharacterIdentification(1, 10)),
            "«Имя» обязательно"
        },
        {
            new FieldNotAvailableException(new ProjectFieldIdentification(new ProjectIdentification(1), 5), "Заклинания"),
            "«Заклинания»"
        },
        {
            new ClaimFieldWithoutApprovedClaimException(new ProjectFieldIdentification(new ProjectIdentification(1), 5), "Взнос"),
            "принята заявка"
        },
        {
            new FieldReadOnlyException(new ProjectFieldIdentification(new ProjectIdentification(1), 5), "Кодовое имя"),
            "поле «Кодовое имя» (ProjectFieldId(1-5)) только для чтения"
        },
        { new ArgumentException("для чекбокса передайте true или false"), "true или false" },
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task Refusal_IsExplained(Exception exception, string expected)
    {
        characters.SaveError = exception;

        var message = (await Should.ThrowAsync<McpException>(() => Update())).Message;

        message.ShouldStartWith("Поля персонажа не изменены");
        message.ShouldContain(expected);
    }

    [Fact]
    public async Task DeletedCharacter_IsRefused()
    {
        characters.IsActive = false;

        (await Should.ThrowAsync<McpException>(() => Update())).Message.ShouldContain("удалён");
        characters.Saved.ShouldBeNull();
    }

    /// <summary>Поля уже записаны, и «не изменены» было бы неправдой.</summary>
    [Fact]
    public async Task ReadFailureAfterSave_IsNotReportedAsRefusal()
    {
        characters.ReadAfterSaveError = new ArgumentException("сбой");

        _ = await Should.ThrowAsync<ArgumentException>(() => Update());
        characters.Saved.ShouldNotBeNull();
    }

    private sealed class FakeCharacters : ICharacterApiViewService
    {
        public bool IsActive { get; set; } = true;

        public Exception? ReadAfterSaveError { get; set; }

        public (CharacterIdentification Id, Dictionary<int, JsonElement> Fields)? Saved { get; private set; }

        public Exception? SaveError { get; set; }

        public Task SetCharacterFields(CharacterIdentification characterId, Dictionary<int, JsonElement> fieldValues)
        {
            if (SaveError is not null)
            {
                throw SaveError;
            }
            Saved = (characterId, fieldValues);
            return Task.CompletedTask;
        }

        public Task<CharacterInfo> GetCharacterInfo(CharacterIdentification characterId)
        {
            if (Saved is not null && ReadAfterSaveError is not null)
            {
                throw ReadAfterSaveError;
            }
            var character = McpPersonalDataTests.CreateCharacter();
            character.IsActive = IsActive;
            return Task.FromResult(character);
        }

        public Task<CharacterHeader> CreateCharacter(ProjectIdentification projectId, CreateCharacterRequest request)
            => throw new NotSupportedException();

        public Task<CharacterInfo> SetCharacterSettings(CharacterIdentification characterId, CharacterSettingsRequest request)
            => throw new NotSupportedException();

        public Task<IReadOnlyCollection<CharacterHeader>> GetCharacterHeaders(ProjectIdentification projectId, DateTime? modifiedSince)
            => throw new NotSupportedException();

        public Task<IReadOnlyCollection<CharacterInfo>> GetCharactersByIds(ProjectIdentification projectId, IReadOnlyCollection<int> characterIds)
            => throw new NotSupportedException();

        public Task<IReadOnlyCollection<CharacterInfo>> ListCharactersByGroup(CharacterGroupIdentification groupId)
            => throw new NotSupportedException();
    }
}
