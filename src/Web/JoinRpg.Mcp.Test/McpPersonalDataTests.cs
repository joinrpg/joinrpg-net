using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.WebPortal.Managers.Characters;
using JoinRpg.XGameApi.Contract;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Server;
using OpenIddict.Abstractions;

namespace JoinRpg.Mcp.Test;

/// <summary>
/// LLM-клиенты не должны получать персональные данные игроков (#6664).
/// </summary>
public class McpPersonalDataTests
{
    private static readonly Type[] TypesWithPersonalData =
        [typeof(CharacterInfo), typeof(CharacterPlayerInfo), typeof(PlayerInfo), typeof(PlayerContacts), typeof(ClaimDetails)];

    /// <summary>
    /// Полный состав персонажа в ответах get_characters и create_character. Если тест упал из-за нового поля —
    /// убедись, что это не персональные данные игрока, и только потом дописывай его сюда.
    /// </summary>
    [Theory]
    [InlineData(nameof(CharacterMcpTools.GetCharacters))]
    [InlineData(nameof(CharacterMcpTools.CreateCharacter))]
    [InlineData(nameof(CharacterMcpTools.UpdateCharacterFields))]
    public void Character_ReturnsOnlyAllowedFields(string methodName)
    {
        var method = typeof(CharacterMcpTools).GetMethod(methodName).ShouldNotBeNull();

        Walk(ResultType(method)).Select(node => node.Path).ShouldBe(
            [
                "characterId",
                "updatedAt",
                "isActive",
                "inGame",
                "busyStatus",
                "groups",
                "groups.characterGroupId",
                "groups.characterGroupName",
                "allGroups",
                "allGroups.characterGroupId",
                "allGroups.characterGroupName",
                "fields",
                "fields.projectFieldId",
                "fields.value",
                "fields.variantIds",
                "fields.userIds",
                "fields.displayString",
                "characterName",
                "characterDescription",
                "playerInfo",
                "playerInfo.playerUserId",
                "playerInfo.playerDisplayName",
                "playerInfo.paidInFull",
                "claims",
                "claims.claimId",
                "claims.status",
                "claims.commentDiscussionId",
                "characterType",
                "characterVisibility",
                "isHot",
                "isAcceptingClaims",
                "slotLimit",
                "slotName",
                "detailsUrl",
                "editUrl",
            ],
            ignoreOrder: true,
            $"Состав ответа {methodName} изменился: проверь, что это не персональные данные игрока, см. #6664");
    }

    /// <summary>Полный состав ответов инструментов по заявкам — правила те же, что у get_characters.</summary>
    [Theory]
    [InlineData(nameof(ClaimMcpTools.SearchClaims),
        "totalCount",
        "claims",
        "claims.claimId",
        "claims.characterId",
        "claims.characterName",
        "claims.playerUserId",
        "claims.playerDisplayName",
        "claims.status",
        "claims.responsibleMasterUserId",
        "claims.createdAt",
        "claims.updatedAt",
        "claims.commentDiscussionId")]
    [InlineData(nameof(ClaimMcpTools.GetClaims),
        "claimId",
        "characterId",
        "characterName",
        "playerUserId",
        "playerDisplayName",
        "status",
        "denialReason",
        "responsibleMasterUserId",
        "createdAt",
        "updatedAt",
        "masterAcceptedAt",
        "masterDeclinedAt",
        "playerDeclinedAt",
        "checkedInAt",
        "commentDiscussionId",
        "fields",
        "fields.projectFieldId",
        "fields.value",
        "fields.variantIds",
        "fields.userIds",
        "fields.displayString",
        "feePaid",
        "feeDue",
        "paidInFull")]
    public void ClaimTools_ReturnOnlyAllowedFields(string methodName, params string[] allowedFields)
    {
        var method = typeof(ClaimMcpTools).GetMethod(methodName).ShouldNotBeNull();

        Walk(ResultType(method)).Select(node => node.Path).ShouldBe(
            allowedFields,
            ignoreOrder: true,
            $"Состав ответа {methodName} изменился: проверь, что это не персональные данные игрока, см. #6664");
    }

    /// <summary>Автор комментария — только id и отображаемое имя: правила те же, что у get_characters.</summary>
    [Fact]
    public void GetComments_ReturnsOnlyAllowedFields()
    {
        var method = typeof(CommentMcpTools).GetMethod(nameof(CommentMcpTools.GetComments)).ShouldNotBeNull();

        Walk(ResultType(method)).Select(node => node.Path).ShouldBe(
            [
                "discussionId",
                "claimId",
                "forumThreadId",
                "totalCount",
                "hasOlderComments",
                "comments",
                "comments.commentId",
                "comments.parentCommentId",
                "comments.authorUserId",
                "comments.authorDisplayName",
                "comments.isCommentByPlayer",
                "comments.isVisibleToPlayer",
                "comments.createdAt",
                "comments.text",
                "comments.extraAction",
                "comments.finance",
                "comments.finance.moneyAmount",
                "comments.finance.operationType",
                "comments.finance.state",
                "comments.finance.operationDate",
                "comments.finance.linkedClaimId",
            ],
            ignoreOrder: true,
            "Состав ответа get_comments изменился: проверь, что это не персональные данные автора, см. #6664");
    }

    [Fact]
    public void AddComment_ReturnsOnlyAllowedFields()
    {
        var method = typeof(CommentMcpTools).GetMethod(nameof(CommentMcpTools.AddComment)).ShouldNotBeNull();

        Walk(ResultType(method)).Select(node => node.Path).ShouldBe(
            ["discussionId", "claimId", "forumThreadId", "text", "discussionUrl"],
            ignoreOrder: true,
            "Состав ответа add_comment изменился: проверь, что это не персональные данные, см. #6664");
    }

    /// <summary>Автор правки — только id и отображаемое имя: правила те же, что у get_characters.</summary>
    [Theory]
    [InlineData(nameof(PlotMcpTools.SearchPlots),
        "totalCount",
        "hasMore",
        "plots",
        "plots.plotFolderId",
        "plots.title",
        "plots.summary",
        "plots.summaryTruncated",
        "plots.tags",
        "plots.status",
        "plots.elementsCount")]
    [InlineData(nameof(PlotMcpTools.GetPlotsForTarget),
        "totalCount",
        "hasMore",
        "plots",
        "plots.plotFolderId",
        "plots.title",
        "plots.summary",
        "plots.summaryTruncated",
        "plots.tags",
        "plots.status",
        "plots.elementsCount",
        "plots.targetedElements",
        "plots.targetedElements.plotElementId",
        "plots.targetedElements.relation",
        "plots.targetedElements.lastVersion",
        "plots.targetedElements.publishedVersion")]
    [InlineData(nameof(PlotMcpTools.SearchPlotElements),
        "totalCount",
        "hasMore",
        "elements",
        "elements.plotElementId",
        "elements.plotFolderId",
        "elements.plotTitle",
        "elements.targetCharacters",
        "elements.targetCharacters.characterId",
        "elements.targetCharacters.characterName",
        "elements.targetGroups",
        "elements.targetGroups.characterGroupId",
        "elements.targetGroups.characterGroupName",
        "elements.isMasterOnly",
        "elements.lastVersion",
        "elements.publishedVersion",
        "elements.fragmentPlace",
        "elements.fragment",
        "elements.textLength")]
    [InlineData(nameof(PlotMcpTools.GetPlots),
        "plotFolderId",
        "title",
        "summary",
        "todo",
        "tags",
        "status",
        "mentions",
        "mentions.characters",
        "mentions.characters.characterId",
        "mentions.characters.characterName",
        "mentions.groups",
        "mentions.groups.characterGroupId",
        "mentions.groups.characterGroupName",
        "elements",
        "elements.plotElementId",
        "elements.plotFolderId",
        "elements.plotTitle",
        "elements.elementType",
        "elements.targetCharacters",
        "elements.targetCharacters.characterId",
        "elements.targetCharacters.characterName",
        "elements.targetGroups",
        "elements.targetGroups.characterGroupId",
        "elements.targetGroups.characterGroupName",
        "elements.isMasterOnly",
        "elements.isCompleted",
        "elements.lastVersion",
        "elements.publishedVersion",
        "elements.version",
        "elements.text",
        "elements.textOmitted",
        "elements.textLength",
        "elements.todo",
        "elements.modifiedAt",
        "elements.modifiedBy",
        "elements.modifiedBy.userId",
        "elements.modifiedBy.displayName",
        "elements.mentions",
        "elements.mentions.characters",
        "elements.mentions.characters.characterId",
        "elements.mentions.characters.characterName",
        "elements.mentions.groups",
        "elements.mentions.groups.characterGroupId",
        "elements.mentions.groups.characterGroupName",
        "elements.roleGridId",
        "elements.roleGridName",
        "moreElementIds")]
    [InlineData(nameof(PlotMcpTools.GetPlotElements),
        "plotElementId",
        "plotFolderId",
        "plotTitle",
        "elementType",
        "targetCharacters",
        "targetCharacters.characterId",
        "targetCharacters.characterName",
        "targetGroups",
        "targetGroups.characterGroupId",
        "targetGroups.characterGroupName",
        "isMasterOnly",
        "isCompleted",
        "lastVersion",
        "publishedVersion",
        "version",
        "text",
        "textOmitted",
        "textLength",
        "todo",
        "modifiedAt",
        "modifiedBy",
        "modifiedBy.userId",
        "modifiedBy.displayName",
        "mentions",
        "mentions.characters",
        "mentions.characters.characterId",
        "mentions.characters.characterName",
        "mentions.groups",
        "mentions.groups.characterGroupId",
        "mentions.groups.characterGroupName",
        "roleGridId",
        "roleGridName")]
    [InlineData(nameof(PlotMcpTools.UpdatePlot), "plotFolderId", "title", "tags", "summary", "todo", "status", "plotUrl")]
    public void PlotTools_ReturnOnlyAllowedFields(string methodName, params string[] allowedFields)
    {
        var method = typeof(PlotMcpTools).GetMethod(methodName).ShouldNotBeNull();

        Walk(ResultType(method)).Select(node => node.Path).ShouldBe(
            allowedFields,
            ignoreOrder: true,
            $"Состав ответа {methodName} изменился: проверь, что это не персональные данные автора, см. #6664");
    }

    /// <summary>Контактов мастера в ответе нет (#6668).</summary>
    [Fact]
    public void GetMasters_ReturnsOnlyAllowedFields()
    {
        var method = typeof(ProjectMcpTools).GetMethod(nameof(ProjectMcpTools.GetMasters)).ShouldNotBeNull();

        Walk(ResultType(method)).Select(node => node.Path).ShouldBe(
            ["userId", "displayName", "role", "description", "permissions"],
            ignoreOrder: true,
            "Состав ответа get_masters изменился: проверь, что это не контакты мастера, см. #6668");
    }

    [Theory]
    [InlineData(nameof(CharacterMcpTools.ListCharacters), "characterId", "characterName", "isActive")]
    [InlineData(nameof(CharacterMcpTools.SearchCharacters), "characterId", "characterName", "isPerfectMatch")]
    public void CharacterLists_ReturnOnlyAllowedFields(string methodName, params string[] allowedFields)
    {
        var method = typeof(CharacterMcpTools).GetMethod(methodName).ShouldNotBeNull();

        Walk(ResultType(method)).Select(node => node.Path).ShouldBe(
            allowedFields,
            ignoreOrder: true,
            $"Состав ответа {methodName} изменился: проверь, что это не персональные данные игрока, см. #6664");
    }

    public static TheoryData<string, string> AllTools()
    {
        var data = new TheoryData<string, string>();
        foreach (var method in ToolMethods())
        {
            data.Add(method.DeclaringType!.Name, method.Name);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(AllTools))]
    public void Tool_DoesNotReturnTypesWithPersonalData(string typeName, string methodName)
    {
        var method = ToolMethods().Single(m => m.DeclaringType!.Name == typeName && m.Name == methodName);

        Walk(ResultType(method))
            .Where(node => TypesWithPersonalData.Contains(node.OwnerType) || TypesWithPersonalData.Contains(node.Type))
            .Select(node => node.Path)
            .ShouldBeEmpty($"{typeName}.{methodName} отдаёт LLM-клиенту персональные данные игрока, см. #6664");
    }

    /// <summary>
    /// Без <c>get_links</c>: он возвращает id разных типов строками, как получил (<see cref="LinkMcpToolsTests"/>).
    /// </summary>
    public static IEnumerable<object[]> ToolsWithTypedIds() =>
        AllTools().Where(row => row is not [_, nameof(LinkMcpTools.GetLinks)]);

    /// <summary>Ни одного числового id в ответах: число из одного инструмента не подошло бы другому (ADR036).</summary>
    [Theory]
    [MemberData(nameof(ToolsWithTypedIds))]
    public void Tool_ReturnsOnlyTypedIds(string typeName, string methodName)
    {
        var method = ToolMethods().Single(m => m.DeclaringType!.Name == typeName && m.Name == methodName);

        var ids = Walk(ResultType(method))
            // С учётом регистра: feePaid — не id.
            .Where(node => node.Path.EndsWith("Id", StringComparison.Ordinal) || node.Path.EndsWith("Ids", StringComparison.Ordinal))
            .ToArray();

        ids.ShouldNotBeEmpty();
        ids.Where(node => !McpEntityIdFormat.IsEntityId(
                McpToolRegistration.SerializerOptions.GetTypeInfo(node.Type).ElementType ?? node.Type))
            .Select(node => node.Path)
            .ShouldBeEmpty($"{typeName}.{methodName}: id в ответе должен быть типизированным, а не числом, см. ADR036");
    }

    [Fact]
    public async Task GetCharacters_DropsContactsAndFullName()
    {
        var result = await CreateTools(CreateCharacter()).GetCharacters([new(1, 10)]);

        var character = result.ShouldHaveSingleItem();
        character.CharacterId.ShouldBe(new CharacterIdentification(1, 10));
        character.CharacterName.ShouldBe("Character");
        character.CharacterDescription.ShouldBe("Description");
        character.BusyStatus.ShouldBe(CharacterBusyStatus.HasPlayer);
        character.IsActive.ShouldBeTrue();
        character.InGame.ShouldBeTrue();
        character.UpdatedAt.ShouldBe(new DateTime(2026, 1, 2));
        character.Groups.ShouldHaveSingleItem().CharacterGroupId.ShouldBe(new CharacterGroupIdentification(1, 20));
        character.AllGroups.Select(g => g.CharacterGroupId)
            .ShouldBe([new CharacterGroupIdentification(1, 20), new CharacterGroupIdentification(1, 21)]);
        character.Fields.ShouldHaveSingleItem().Value.ShouldBe("FieldValue");
        var player = character.PlayerInfo.ShouldNotBeNull();
        player.PlayerUserId.ShouldBe(new UserIdentification(30));
        player.PlayerDisplayName.ShouldBe("Nick");
        player.PaidInFull.ShouldBeTrue();
        var claim = character.Claims.ShouldHaveSingleItem();
        claim.ClaimId.ShouldBe(new ClaimIdentification(1, 50));
        claim.CommentDiscussionId.ShouldBe(new ProjectDiscussionIdentification(1, 60));

        var json = JsonSerializer.Serialize(result, McpToolRegistration.SerializerOptions);
        foreach (var secret in new[]
            { "SecretSurName", "SecretBornName", "SecretFatherName", "secret@example.com", "SecretPhone", "SecretVk", "SecretTelegram", "987654321" })
        {
            json.ShouldNotContain(secret);
        }
    }

    [Fact]
    public async Task GetCharacters_NoPlayer_ReturnsNullPlayerInfo()
    {
        var source = CreateCharacter();
        source.PlayerInfo = null;

        var result = await CreateTools(source).GetCharacters([new(1, 10)]);

        result.ShouldHaveSingleItem().PlayerInfo.ShouldBeNull();
    }

    private static CharacterMcpTools CreateTools(CharacterInfo character) => new(
        new FakeCharacterApiViewService(character),
        new FakeSearchApiViewService(),
        new CreateCharacterMcpToolTests.FakeProjects(),
        new CreateCharacterMcpToolTests.FakeCharacterUriLocator(),
        CreateAuthContext("1"));

    private static IEnumerable<MethodInfo> ToolMethods() =>
        typeof(CharacterMcpTools).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(method => method.GetCustomAttribute<McpServerToolAttribute>() is not null);

    private static Type ResultType(MethodInfo method) =>
        method.ReturnType is { IsGenericType: true } type
        && (type.GetGenericTypeDefinition() == typeof(Task<>) || type.GetGenericTypeDefinition() == typeof(ValueTask<>))
            ? type.GetGenericArguments()[0]
            : method.ReturnType;

    private sealed record Node(string Path, Type OwnerType, Type Type);

    /// <summary>
    /// Все поля результата так, как их видит сериализатор MCP. Элементы коллекций своего уровня в пути не дают.
    /// </summary>
    private static IEnumerable<Node> Walk(Type type, string prefix = "")
    {
        var typeInfo = McpToolRegistration.SerializerOptions.GetTypeInfo(type);

        if (typeInfo.Kind is JsonTypeInfoKind.Enumerable or JsonTypeInfoKind.Dictionary)
        {
            return Walk(typeInfo.ElementType.ShouldNotBeNull(), prefix);
        }

        return typeInfo.Kind is JsonTypeInfoKind.Object
            ? typeInfo.Properties.SelectMany(property => (IEnumerable<Node>)[
                new Node(prefix + property.Name, type, property.PropertyType),
                .. Walk(property.PropertyType, prefix + property.Name + ".")])
            : [];
    }

    internal static CharacterInfo CreateCharacter() => new()
    {
        CharacterId = 10,
        CharacterName = "Character",
        CharacterDescription = "Description",
        BusyStatus = CharacterBusyStatus.HasPlayer,
        IsActive = true,
        InGame = true,
        UpdatedAt = new DateTime(2026, 1, 2),
        Groups = [new GroupHeader { CharacterGroupId = 20, CharacterGroupName = "Group" }],
        AllGroups =
        [
            new GroupHeader { CharacterGroupId = 20, CharacterGroupName = "Group" },
            new GroupHeader { CharacterGroupId = 21, CharacterGroupName = "Parent" },
        ],
        Fields = [new FieldValue { ProjectFieldId = 40, Value = "FieldValue", DisplayString = "FieldValue" }],
        PlayerInfo = new CharacterPlayerInfo(
            30, PaidInFull: true, "Nick", "SecretSurName", "SecretBornName", "SecretFatherName",
            new PlayerContacts("secret@example.com", "SecretPhone", "SecretVk", "SecretTelegram", 987654321)),
        Claims = [new CharacterClaimHeader { ClaimId = 50, Status = ClaimStatusEnum.Approved, CommentDiscussionId = 60 }],
    };

    /// <param name="projects">Проекты из согласия, через запятую.</param>
    /// <param name="scopes">Scope токена, через пробел.</param>
    internal static McpAuthContext CreateAuthContext(string projects, string scopes = "joinrpg.read") =>
        new(new McpAuthContextTests.FakeHttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("projects", projects)]))
                    .SetScopes(scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries)),
            },
        }, McpAuthContextTests.HostNames);

    private sealed class FakeCharacterApiViewService(CharacterInfo character) : ICharacterApiViewService
    {
        public Task<IReadOnlyCollection<CharacterInfo>> GetCharactersByIds(ProjectIdentification projectId, IReadOnlyCollection<int> characterIds)
            => Task.FromResult<IReadOnlyCollection<CharacterInfo>>([character]);

        public Task<IReadOnlyCollection<CharacterHeader>> GetCharacterHeaders(ProjectIdentification projectId, DateTime? modifiedSince)
            => throw new NotSupportedException();

        public Task<CharacterInfo> GetCharacterInfo(CharacterIdentification characterId) => throw new NotSupportedException();

        public Task<IReadOnlyCollection<CharacterInfo>> ListCharactersByGroup(CharacterGroupIdentification groupId)
            => throw new NotSupportedException();

        public Task<CharacterHeader> CreateCharacter(ProjectIdentification projectId, CreateCharacterRequest request)
            => throw new NotSupportedException();

        public Task<CharacterInfo> SetCharacterSettings(CharacterIdentification characterId, CharacterSettingsRequest request)
            => throw new NotSupportedException();

        public Task SetCharacterFields(CharacterIdentification characterId, Dictionary<int, JsonElement> fieldValues)
            => throw new NotSupportedException();
    }

    private sealed class FakeSearchApiViewService : ISearchApiViewService
    {
        public Task<IReadOnlyCollection<CharacterSearchResult>> SearchCharacters(ProjectIdentification projectId, string query)
            => throw new NotSupportedException();
    }
}
