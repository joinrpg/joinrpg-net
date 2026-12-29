using System.Text.Json;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Domain;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.WebPortal.Managers.Characters;
using JoinRpg.WebPortal.Managers.Projects;
using JoinRpg.XGameApi.Contract;
using ModelContextProtocol;

namespace JoinRpg.Mcp.Test;

public class CreateCharacterMcpToolTests
{
    private const string WriteScopes = "joinrpg.read joinrpg.characters.write";

    private readonly FakeCharacters characters = new();

    private Task<McpCharacterInfo> Create(string scopes = WriteScopes)
        => new CharacterMcpTools(
                characters, new NoSearch(), new FakeProjects(), new FakeCharacterUriLocator(),
                McpPersonalDataTests.CreateAuthContext("1", scopes))
            .CreateCharacter(
                new(1),
                CharacterTypeApi.Slot,
                CharacterVisibilityApi.PlayerHidden,
                [new McpFieldValue { FieldId = new(1, 5), Value = "Гэндальф" }],
                isHot: true,
                slotName: "Маг",
                slotLimit: 3);

    [Fact]
    public async Task PassesParameters_AndReturnsSavedCharacter()
    {
        var result = await Create();

        var request = characters.Request.ShouldNotBeNull();
        request.CharacterType.ShouldBe(CharacterTypeApi.Slot);
        request.CharacterVisibility.ShouldBe(CharacterVisibilityApi.PlayerHidden);
        request.IsHot.ShouldBeTrue();
        request.IsAcceptingClaims.ShouldBeTrue();
        request.SlotName.ShouldBe("Маг");
        request.SlotLimit.ShouldBe(3);
        request.FieldValues.ShouldHaveSingleItem().Value.GetString().ShouldBe("Гэндальф");

        result.CharacterId.ShouldBe(new CharacterIdentification(1, FakeCharacters.CreatedId));
        result.DetailsUrl.ShouldBe("https://example.com/1/character/10");
        result.EditUrl.ShouldBe("https://example.com/1/character/10/edit");
        var json = JsonSerializer.SerializeToElement(result, McpToolRegistration.SerializerOptions);
        json.GetProperty("characterVisibility").GetString().ShouldBe("PlayerHidden");
    }

    [Theory]
    [InlineData("joinrpg.read")]
    [InlineData("joinrpg.read joinrpg.comments.write")]
    public async Task WithoutScope_Throws(string scopes)
    {
        (await Should.ThrowAsync<McpException>(() => Create(scopes: scopes))).Message.ShouldContain("joinrpg.characters.write");
        characters.Request.ShouldBeNull();
    }

    public static TheoryData<Exception, string> Refusals => new()
    {
        { new ProjectBlockedException(new ProjectIdentification(1)), "заблокирован" },
        { new ProjectDeactivatedException(new ProjectIdentification(1)), "в архиве" },
        { new ArgumentException("Для шаблона нужно указать slotName"), "slotName" },
        {
            new FieldValueInvalidException(new ProjectFieldIdentification(new ProjectIdentification(1), 5), "Раса", 404),
            "поле «Раса» (ProjectFieldId(1-5)): значение ProjectFieldVariantId(1-5-404) не является"
        },
        { new FieldUserNotFoundException(new ProjectFieldIdentification(1, 5), "Друг", new UserIdentification(30)), "пользователь UserId(30) не найден" },
        { new FieldUserValueInvalidException(new ProjectFieldIdentification(1, 5), "30,31"), "только одного пользователя" },
        { new FieldNotAvailableException(new ProjectFieldIdentification(new ProjectIdentification(1), 5), "Заклинания"), "«Заклинания»" },
        { new ClaimFieldWithoutApprovedClaimException(new ProjectFieldIdentification(new ProjectIdentification(1), 5), "Взнос"), "принята заявка" },
        { new FieldReadOnlyException(new ProjectFieldIdentification(1, 5), "Кодовое имя"), "«Кодовое имя» (ProjectFieldId(1-5)) только для чтения" },
        { new FieldCannotHaveValueException("Заголовок"), "не может иметь значение" },
    };

    /// <summary>Внутренняя ошибка — не отказ: её текст модели не показываем.</summary>
    [Fact]
    public async Task InternalError_IsNotReportedAsRefusal()
    {
        characters.CreateError = new ArgumentNullException("secret");

        _ = await Should.ThrowAsync<ArgumentNullException>(() => Create());
    }

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task Refusal_IsExplained(Exception exception, string expected)
    {
        characters.CreateError = exception;

        var message = (await Should.ThrowAsync<McpException>(() => Create())).Message;

        message.ShouldStartWith("Персонаж не создан");
        message.ShouldContain(expected);
    }

    /// <summary>Персонаж уже есть, и «не создан» подтолкнуло бы модель создать второго.</summary>
    [Fact]
    public async Task ReadFailureAfterCreation_IsNotReportedAsRefusal()
    {
        characters.ReadError = new ArgumentException("сбой");

        _ = await Should.ThrowAsync<ArgumentException>(() => Create());
    }

    private sealed class FakeCharacters : ICharacterApiViewService
    {
        public const int CreatedId = 10;

        public CreateCharacterRequest? Request { get; private set; }

        public Exception? CreateError { get; set; }

        public Exception? ReadError { get; set; }

        public Task<CharacterHeader> CreateCharacter(ProjectIdentification projectId, CreateCharacterRequest request)
        {
            if (CreateError is not null)
            {
                throw CreateError;
            }
            Request = request;
            return Task.FromResult(new CharacterHeader { CharacterId = CreatedId, CharacterLink = "" });
        }

        public Task<CharacterInfo> GetCharacterInfo(CharacterIdentification characterId)
        {
            if (ReadError is not null)
            {
                throw ReadError;
            }
            var character = McpPersonalDataTests.CreateCharacter();
            character.CharacterId = characterId.CharacterId;
            character.CharacterVisibility = Request!.CharacterVisibility;
            return Task.FromResult(character);
        }

        public Task<CharacterInfo> SetCharacterSettings(CharacterIdentification characterId, CharacterSettingsRequest request)
            => throw new NotSupportedException();

        public Task<IReadOnlyCollection<CharacterHeader>> GetCharacterHeaders(ProjectIdentification projectId, DateTime? modifiedSince)
            => throw new NotSupportedException();

        public Task<IReadOnlyCollection<CharacterInfo>> GetCharactersByIds(ProjectIdentification projectId, IReadOnlyCollection<int> characterIds)
            => throw new NotSupportedException();

        public Task<IReadOnlyCollection<CharacterInfo>> ListCharactersByGroup(CharacterGroupIdentification groupId)
            => throw new NotSupportedException();

        public Task SetCharacterFields(CharacterIdentification characterId, Dictionary<int, JsonElement> fieldValues)
            => throw new NotSupportedException();
    }

    internal sealed class NoSearch : ISearchApiViewService
    {
        public Task<IReadOnlyCollection<CharacterSearchResult>> SearchCharacters(ProjectIdentification projectId, string query)
            => throw new NotSupportedException();
    }

    internal sealed class FakeProjects : IProjectApiViewService
    {
        public Task<ProjectFieldsMetadata> GetFieldsMetadata(ProjectIdentification projectId)
            => Task.FromResult(new ProjectFieldsMetadata
            {
                ProjectName = "Игра",
                Fields =
                [
                    new() { ProjectFieldId = 5, FieldName = "Имя", FieldType = "String", IsActive = true },
                    new() { ProjectFieldId = 6, FieldName = "Раса", FieldType = "MultiSelect", IsActive = true },
                    new() { ProjectFieldId = 7, FieldName = "Друзья", FieldType = "MultiUserLink", IsActive = true },
                ],
            });

        public Task<ProjectOverview> GetOverview(ProjectIdentification projectId) => throw new NotSupportedException();

        public Task<IReadOnlyCollection<ProjectMaster>> GetMasters(ProjectIdentification projectId) => throw new NotSupportedException();

        public Task<IEnumerable<ProjectHeader>> GetActiveProjects(UserIdentification userId) => throw new NotSupportedException();

        public Task<IEnumerable<ProjectHeader>> ListMasterProjects(UserIdentification userId) => throw new NotSupportedException();
    }

    internal sealed class FakeCharacterUriLocator : ICharacterUriLocator
    {
        public Uri GetDetailsUri(CharacterIdentification characterId)
            => new($"https://example.com/{characterId.ProjectId.Value}/character/{characterId.CharacterId}");

        public Uri GetAddClaimUri(CharacterIdentification characterId) => throw new NotSupportedException();

        public Uri GetEditUri(CharacterIdentification characterId) => new($"{GetDetailsUri(characterId)}/edit");
    }
}
