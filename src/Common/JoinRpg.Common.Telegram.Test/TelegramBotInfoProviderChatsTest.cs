using System.Net;
using System.Text.Json;
using JoinRpg.Common.PrimitiveTypes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JoinRpg.Common.Telegram.Test;

public class TelegramBotInfoProviderChatsTest
{
    private const long BotId = 123456;
    private static readonly TelegramBotOptions EnabledOptions = new() { BotId = new TelegramChatId(BotId), BotSecret = "bot-secret" };

    [Fact]
    public async Task GetRecentChatsAsync_RequestsOnlyMyChatMemberWithoutOffset()
    {
        var handler = new TelegramBotApiTestHandler(HttpStatusCode.OK, Updates());
        var service = CreateService(handler);

        var result = await service.GetRecentChatsAsync();

        _ = result.ShouldBeOfType<TelegramRecentChatsSucceeded>();
        var request = handler.Requests.ShouldHaveSingleItem();
        request.RequestUri.ShouldNotBeNull().AbsolutePath.ShouldBe($"/bot{BotId}:bot-secret/getUpdates");
        request.RequestUri.Query.ShouldNotContain("offset");
        using var json = JsonDocument.Parse(request.Content.ShouldNotBeNull());
        var root = json.RootElement;
        root.EnumerateObject().Select(property => property.Name).ShouldBe(["allowed_updates"]);
        root.GetProperty("allowed_updates").EnumerateArray().Select(value => value.GetString())
            .ShouldBe(["my_chat_member"]);
        root.TryGetProperty("offset", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task GetRecentChatsAsync_IgnoresPrivateChatsAndOtherUpdates()
    {
        var service = CreateService(Updates(
            """{"update_id":1,"message":{"message_id":10,"date":1700000000,"chat":{"id":42,"type":"private"},"text":"other update"}}""",
            MyChatMember(2, """{"id":42,"type":"private","first_name":"User"}""", "kicked"),
            MyChatMember(3, """{"id":-333,"type":"group","title":"Группа"}""", "member")));

        var result = await service.GetRecentChatsAsync();

        result.ShouldBeOfType<TelegramRecentChatsSucceeded>().Chats.ShouldBe([
            new TelegramBotChat(new TelegramChatId(-333), "Группа", TelegramChatKind.Group),
        ]);
    }

    [Theory]
    [InlineData("member")]
    [InlineData("administrator")]
    public async Task GetRecentChatsAsync_LatestActiveStatusKeepsChat(string latestStatus)
    {
        var service = CreateService(Updates(
            MyChatMember(1, """{"id":-100111,"type":"channel","title":"Канал А"}""", "kicked"),
            MyChatMember(2, """{"id":-100111,"type":"channel","title":"Канал А"}""", latestStatus)));

        var result = await service.GetRecentChatsAsync();

        result.ShouldBeOfType<TelegramRecentChatsSucceeded>().Chats.ShouldHaveSingleItem()
            .ShouldBe(new TelegramBotChat(new TelegramChatId(-100111), "Канал А", TelegramChatKind.Channel));
    }

    [Theory]
    [InlineData("left")]
    [InlineData("kicked")]
    public async Task GetRecentChatsAsync_LatestInactiveStatusRemovesChat(string latestStatus)
    {
        var service = CreateService(Updates(
            MyChatMember(1, """{"id":-100111,"type":"channel","title":"Канал А"}""", "administrator"),
            MyChatMember(2, """{"id":-100111,"type":"channel","title":"Канал А"}""", latestStatus)));

        var result = await service.GetRecentChatsAsync();

        result.ShouldBeOfType<TelegramRecentChatsSucceeded>().Chats.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetRecentChatsAsync_MapsKindsAndFallsBackFromTitleToUsernameToId()
    {
        var service = CreateService(Updates(
            MyChatMember(1, """{"id":-100111,"type":"channel","title":"Канал А","username":"ignored"}""", "administrator"),
            MyChatMember(2, """{"id":-222,"type":"group","username":"group_username"}""", "member"),
            MyChatMember(3, """{"id":-100333,"type":"supergroup"}""", "member")));

        var result = await service.GetRecentChatsAsync();

        result.ShouldBeOfType<TelegramRecentChatsSucceeded>().Chats.ShouldBe([
            new TelegramBotChat(new TelegramChatId(-100111), "Канал А", TelegramChatKind.Channel),
            new TelegramBotChat(new TelegramChatId(-222), "group_username", TelegramChatKind.Group),
            new TelegramBotChat(new TelegramChatId(-100333), "-100333", TelegramChatKind.Supergroup),
        ]);
    }

    [Fact]
    public async Task GetRecentChatsAsync_WhenDisabled_ReturnsDisabledWithoutHttpRequest()
    {
        var handler = new TelegramBotApiTestHandler(HttpStatusCode.OK, Updates());
        var service = CreateService(handler, new TelegramBotOptions { Enabled = false });

        var result = await service.GetRecentChatsAsync();

        _ = result.ShouldBeOfType<TelegramRecentChatsDisabled>();
        handler.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetRecentChatsAsync_WithApiFailure_ReturnsStructuredError()
    {
        var handler = new TelegramBotApiTestHandler(
            HttpStatusCode.TooManyRequests,
            """{"ok":false,"error_code":429,"description":"Too Many Requests: retry after 7","parameters":{"retry_after":7}}""");
        var service = CreateService(handler);

        var result = await service.GetRecentChatsAsync();

        var error = result.ShouldBeOfType<TelegramRecentChatsFailed>().Error;
        error.Kind.ShouldBe(TelegramErrorKind.RateLimited);
        error.HttpStatusCode.ShouldBe(429);
        error.TelegramErrorCode.ShouldBe(429);
        error.Description.ShouldBe("Too Many Requests: retry after 7");
        error.RetryAfter.ShouldBe(TimeSpan.FromSeconds(7));
        handler.Requests.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task GetRecentChatsAsync_WithTransportFailure_ReturnsTemporaryUnavailable()
    {
        var exception = new HttpRequestException("Network is unavailable");
        var handler = new TelegramBotApiTestHandler(exception);
        var service = CreateService(handler);

        var result = await service.GetRecentChatsAsync();

        var error = result.ShouldBeOfType<TelegramRecentChatsFailed>().Error;
        error.Kind.ShouldBe(TelegramErrorKind.TemporaryUnavailable);
        error.HttpStatusCode.ShouldBeNull();
        error.TelegramErrorCode.ShouldBeNull();
        error.Description.ShouldBe(exception.Message);
        handler.Requests.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task GetRecentChatsAsync_WithCallerCancellation_PropagatesOperationCanceledException()
    {
        var handler = CreatePendingHandler();
        using var callerCancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var service = CreateService(handler);

        _ = await Should.ThrowAsync<OperationCanceledException>(
            () => service.GetRecentChatsAsync(callerCancellation.Token));

        callerCancellation.IsCancellationRequested.ShouldBeTrue();
        handler.Requests.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task CheckAccessAsync_GetsChatBeforeMemberUsingConfiguredBotId()
    {
        var service = CreateAccessService(
            """{"id":-100111,"type":"channel","title":"Канал А"}""",
            ChatMember("administrator", ",\"can_post_messages\":true"),
            out var handler);

        var result = await service.CheckAccessAsync(new TelegramChatId(-100111));

        result.ShouldBe(new TelegramChatAccessSucceeded(TelegramChatAccessStatus.Allowed));
        handler.Requests.Select(GetApiMethod).ShouldBe(["getChat", "getChatMember"]);
        AssertChatId(handler.Requests[0], -100111);
        AssertChatId(handler.Requests[1], -100111);
        using var memberRequest = JsonDocument.Parse(handler.Requests[1].Content.ShouldNotBeNull());
        memberRequest.RootElement.GetProperty("user_id").GetInt64().ShouldBe(BotId);
    }

    [Fact]
    public async Task CheckAccessAsync_ChannelAdminWithoutPostRights_ReturnsNoPostingRights()
    {
        var service = CreateAccessService(
            """{"id":-100111,"type":"channel","title":"Канал А"}""",
            ChatMember("administrator", ",\"can_post_messages\":false"),
            out _);

        var result = await service.CheckAccessAsync(new TelegramChatId(-100111));

        result.ShouldBe(new TelegramChatAccessSucceeded(TelegramChatAccessStatus.NoPostingRights));
    }

    [Fact]
    public async Task CheckAccessAsync_GroupAdminWithoutChannelOnlyPostField_ReturnsAllowed()
    {
        var service = CreateAccessService(
            """{"id":-222,"type":"group","title":"Группа"}""",
            ChatMember("administrator"),
            out _);

        var result = await service.CheckAccessAsync(new TelegramChatId(-222));

        result.ShouldBe(new TelegramChatAccessSucceeded(TelegramChatAccessStatus.Allowed));
    }

    [Theory]
    [InlineData("group", true, TelegramChatAccessStatus.Allowed)]
    [InlineData("group", false, TelegramChatAccessStatus.NoPostingRights)]
    [InlineData("supergroup", true, TelegramChatAccessStatus.Allowed)]
    [InlineData("supergroup", false, TelegramChatAccessStatus.NoPostingRights)]
    public async Task CheckAccessAsync_GroupMember_UsesDefaultSendMessagesPermission(
        string chatType,
        bool canSendMessages,
        TelegramChatAccessStatus expectedStatus)
    {
        var service = CreateAccessService(
            "{\"id\":-222,\"type\":\"" + chatType + "\",\"title\":\"Группа\",\"permissions\":{\"can_send_messages\":"
                + canSendMessages.ToString().ToLowerInvariant() + "}}",
            ChatMember("member"),
            out _);

        var result = await service.CheckAccessAsync(new TelegramChatId(-222));

        result.ShouldBe(new TelegramChatAccessSucceeded(expectedStatus));
    }

    [Fact]
    public async Task CheckAccessAsync_GroupMemberWithoutDefaultPermissions_ReturnsUnknown()
    {
        var service = CreateAccessService(
            """{"id":-222,"type":"group","title":"Группа"}""",
            ChatMember("member"),
            out _);

        var result = await service.CheckAccessAsync(new TelegramChatId(-222));

        result.ShouldBe(new TelegramChatAccessSucceeded(TelegramChatAccessStatus.Unknown));
    }

    [Fact]
    public async Task CheckAccessAsync_GroupMemberWithEmptyDefaultPermissions_ReturnsUnknown()
    {
        var service = CreateAccessService(
            """{"id":-222,"type":"group","title":"Группа","permissions":{}}""",
            ChatMember("member"),
            out _);

        var result = await service.CheckAccessAsync(new TelegramChatId(-222));

        result.ShouldBe(new TelegramChatAccessSucceeded(TelegramChatAccessStatus.Unknown));
    }

    [Fact]
    public async Task CheckAccessAsync_ChannelMember_ReturnsNoPostingRights()
    {
        var service = CreateAccessService(
            """{"id":-100111,"type":"channel","title":"Канал А"}""",
            ChatMember("member"),
            out _);

        var result = await service.CheckAccessAsync(new TelegramChatId(-100111));

        result.ShouldBe(new TelegramChatAccessSucceeded(TelegramChatAccessStatus.NoPostingRights));
    }

    [Fact]
    public async Task CheckAccessAsync_ChannelCreator_ReturnsAllowed()
    {
        var service = CreateAccessService(
            """{"id":-100111,"type":"channel","title":"Канал А"}""",
            ChatMember("creator"),
            out _);

        var result = await service.CheckAccessAsync(new TelegramChatId(-100111));

        result.ShouldBe(new TelegramChatAccessSucceeded(TelegramChatAccessStatus.Allowed));
    }

    [Fact]
    public async Task CheckAccessAsync_ChannelRestrictedMember_DoesNotUseGroupSendPermission()
    {
        var service = CreateAccessService(
            """{"id":-100111,"type":"channel","title":"Канал А"}""",
            ChatMember("restricted", ",\"is_member\":true,\"can_send_messages\":true"),
            out _);

        var result = await service.CheckAccessAsync(new TelegramChatId(-100111));

        result.ShouldBe(new TelegramChatAccessSucceeded(TelegramChatAccessStatus.NoPostingRights));
    }

    [Fact]
    public async Task CheckAccessAsync_RestrictedMemberWhoIsNotMember_ReturnsNotMember()
    {
        var service = CreateAccessService(
            """{"id":-222,"type":"group","title":"Группа"}""",
            ChatMember("restricted", ",\"is_member\":false,\"can_send_messages\":true"),
            out _);

        var result = await service.CheckAccessAsync(new TelegramChatId(-222));

        result.ShouldBe(new TelegramChatAccessSucceeded(TelegramChatAccessStatus.NotMember));
    }

    [Theory]
    [InlineData(true, TelegramChatAccessStatus.Allowed)]
    [InlineData(false, TelegramChatAccessStatus.NoPostingRights)]
    public async Task CheckAccessAsync_RestrictedMember_UsesSendMessagesPermission(
        bool canSendMessages,
        TelegramChatAccessStatus expectedStatus)
    {
        var service = CreateAccessService(
            """{"id":-222,"type":"group","title":"Группа"}""",
            ChatMember("restricted", $",\"is_member\":true,\"can_send_messages\":{canSendMessages.ToString().ToLowerInvariant()}"),
            out _);

        var result = await service.CheckAccessAsync(new TelegramChatId(-222));

        result.ShouldBe(new TelegramChatAccessSucceeded(expectedStatus));
    }

    [Theory]
    [InlineData("left")]
    [InlineData("kicked")]
    public async Task CheckAccessAsync_LeftOrKickedMember_ReturnsNotMember(string status)
    {
        var service = CreateAccessService(
            """{"id":-100111,"type":"channel","title":"Канал А"}""",
            ChatMember(status),
            out _);

        var result = await service.CheckAccessAsync(new TelegramChatId(-100111));

        result.ShouldBe(new TelegramChatAccessSucceeded(TelegramChatAccessStatus.NotMember));
    }

    [Theory]
    [InlineData(400, "getChat", 1)]
    [InlineData(403, "getChat", 1)]
    [InlineData(400, "getChatMember", 2)]
    [InlineData(403, "getChatMember", 2)]
    public async Task CheckAccessAsync_WithMembershipApiError_ReturnsNotMember(
        int errorCode,
        string failingMethod,
        int expectedRequestCount)
    {
        var handler = new TelegramBotApiTestHandler((request, _) =>
        {
            var response = GetApiMethod(request) == failingMethod
                ? ApiError(errorCode, "Membership is unavailable")
                : Ok(GetApiMethod(request) == "getChat"
                    ? """{"id":-100111,"type":"channel","title":"Канал А"}"""
                    : ChatMember("administrator", ",\"can_post_messages\":true"));
            return Task.FromResult(response);
        });
        var service = CreateService(handler);

        var result = await service.CheckAccessAsync(new TelegramChatId(-100111));

        result.ShouldBe(new TelegramChatAccessSucceeded(TelegramChatAccessStatus.NotMember));
        handler.Requests.Count.ShouldBe(expectedRequestCount);
    }

    [Fact]
    public async Task CheckAccessAsync_WhenDisabled_ReturnsDisabledWithoutHttpRequest()
    {
        var handler = new TelegramBotApiTestHandler(HttpStatusCode.OK, Updates());
        var service = CreateService(handler, new TelegramBotOptions { Enabled = false });

        var result = await service.CheckAccessAsync(new TelegramChatId(-100111));

        _ = result.ShouldBeOfType<TelegramChatAccessDisabled>();
        handler.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task CheckAccessAsync_WithApiFailure_ReturnsStructuredTemporaryUnavailable()
    {
        var handler = new TelegramBotApiTestHandler(
            HttpStatusCode.InternalServerError,
            """{"ok":false,"error_code":500,"description":"Internal Server Error"}""");
        var service = CreateService(handler);

        var result = await service.CheckAccessAsync(new TelegramChatId(-100111));

        var error = result.ShouldBeOfType<TelegramChatAccessFailed>().Error;
        error.Kind.ShouldBe(TelegramErrorKind.TemporaryUnavailable);
        error.HttpStatusCode.ShouldBe(500);
        error.TelegramErrorCode.ShouldBe(500);
        error.Description.ShouldBe("Internal Server Error");
        handler.Requests.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task CheckAccessAsync_WithTransportFailure_ReturnsStructuredTemporaryUnavailable()
    {
        var exception = new HttpRequestException("Network is unavailable");
        var handler = new TelegramBotApiTestHandler(exception);
        var service = CreateService(handler);

        var result = await service.CheckAccessAsync(new TelegramChatId(-100111));

        var error = result.ShouldBeOfType<TelegramChatAccessFailed>().Error;
        error.Kind.ShouldBe(TelegramErrorKind.TemporaryUnavailable);
        error.HttpStatusCode.ShouldBeNull();
        error.TelegramErrorCode.ShouldBeNull();
        error.Description.ShouldBe(exception.Message);
        handler.Requests.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task CheckAccessAsync_WithCallerCancellation_PropagatesOperationCanceledException()
    {
        var handler = CreatePendingHandler();
        using var callerCancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var service = CreateService(handler);

        _ = await Should.ThrowAsync<OperationCanceledException>(
            () => service.CheckAccessAsync(new TelegramChatId(-100111), callerCancellation.Token));

        callerCancellation.IsCancellationRequested.ShouldBeTrue();
        handler.Requests.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task GetChatAsync_ByUsername_SendsAtPrefixedUsernameAndMapsForum()
    {
        var handler = new TelegramBotApiTestHandler((_, _) => Task.FromResult(Ok(
            """{"id":-100333,"type":"supergroup","title":"Форум","username":"forum_chat","is_forum":true}""")));
        var service = CreateService(handler);

        var result = await service.GetChatAsync("forum_chat");

        result.ShouldBe(new TelegramChatInfoSucceeded(
            new TelegramChatInfo(new TelegramChatId(-100333), "Форум", TelegramChatKind.Supergroup, IsForum: true)));
        var request = handler.Requests.ShouldHaveSingleItem();
        GetApiMethod(request).ShouldBe("getChat");
        using var json = JsonDocument.Parse(request.Content.ShouldNotBeNull());
        json.RootElement.GetProperty("chat_id").GetString().ShouldBe("@forum_chat");
    }

    [Fact]
    public async Task GetChatAsync_ByUsernameWithAt_DoesNotDoublePrefix()
    {
        var handler = new TelegramBotApiTestHandler((_, _) => Task.FromResult(Ok(
            """{"id":-100111,"type":"channel","title":"Канал А"}""")));
        var service = CreateService(handler);

        _ = await service.GetChatAsync("@channel_a");

        using var json = JsonDocument.Parse(handler.Requests.ShouldHaveSingleItem().Content.ShouldNotBeNull());
        json.RootElement.GetProperty("chat_id").GetString().ShouldBe("@channel_a");
    }

    [Fact]
    public async Task GetChatAsync_ById_MapsChatWithoutForumFlag()
    {
        var handler = new TelegramBotApiTestHandler((_, _) => Task.FromResult(Ok(
            """{"id":-100111,"type":"channel","title":"Канал А"}""")));
        var service = CreateService(handler);

        var result = await service.GetChatAsync(new TelegramChatId(-100111));

        result.ShouldBe(new TelegramChatInfoSucceeded(
            new TelegramChatInfo(new TelegramChatId(-100111), "Канал А", TelegramChatKind.Channel, IsForum: false)));
        AssertChatId(handler.Requests.ShouldHaveSingleItem(), -100111);
    }

    [Theory]
    [InlineData("@")]
    [InlineData("  ")]
    [InlineData("bad name")]
    [InlineData("имя")]
    public async Task GetChatAsync_InvalidUsername_ReturnsNotFoundWithoutHttpRequest(string username)
    {
        var handler = new TelegramBotApiTestHandler(HttpStatusCode.OK, Updates());
        var service = CreateService(handler);

        var result = await service.GetChatAsync(username);

        _ = result.ShouldBeOfType<TelegramChatInfoNotFound>();
        handler.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetChatAsync_UsernameWithSpaces_IsTrimmed()
    {
        var handler = new TelegramBotApiTestHandler((_, _) => Task.FromResult(Ok(
            """{"id":-100111,"type":"channel","title":"Канал А"}""")));
        var service = CreateService(handler);

        _ = await service.GetChatAsync(" @channel_a ");

        using var json = JsonDocument.Parse(handler.Requests.ShouldHaveSingleItem().Content.ShouldNotBeNull());
        json.RootElement.GetProperty("chat_id").GetString().ShouldBe("@channel_a");
    }

    [Fact]
    public async Task GetChatAsync_PrivateChat_ReturnsNotFound()
    {
        var handler = new TelegramBotApiTestHandler((_, _) => Task.FromResult(Ok(
            """{"id":5,"type":"private","first_name":"User","username":"some_user"}""")));
        var service = CreateService(handler);

        var result = await service.GetChatAsync("some_user");

        _ = result.ShouldBeOfType<TelegramChatInfoNotFound>();
    }

    [Theory]
    [InlineData(400)]
    [InlineData(403)]
    public async Task GetChatAsync_WithMembershipApiError_ReturnsNotFound(int errorCode)
    {
        var handler = new TelegramBotApiTestHandler((_, _) => Task.FromResult(ApiError(errorCode, "Bad Request: chat not found")));
        var service = CreateService(handler);

        var result = await service.GetChatAsync(new TelegramChatId(-100111));

        _ = result.ShouldBeOfType<TelegramChatInfoNotFound>();
    }

    [Fact]
    public async Task GetChatAsync_WithApiFailure_ReturnsStructuredError()
    {
        var handler = new TelegramBotApiTestHandler(
            HttpStatusCode.InternalServerError,
            """{"ok":false,"error_code":500,"description":"Internal Server Error"}""");
        var service = CreateService(handler);

        var result = await service.GetChatAsync("channel_a");

        result.ShouldBeOfType<TelegramChatInfoFailed>().Error.Kind.ShouldBe(TelegramErrorKind.TemporaryUnavailable);
    }

    [Fact]
    public async Task GetChatAsync_WhenDisabled_ReturnsDisabledWithoutHttpRequest()
    {
        var handler = new TelegramBotApiTestHandler(HttpStatusCode.OK, Updates());
        var service = CreateService(handler, new TelegramBotOptions { Enabled = false });

        var result = await service.GetChatAsync("channel_a");

        _ = result.ShouldBeOfType<TelegramChatInfoDisabled>();
        handler.Requests.ShouldBeEmpty();
    }

    [Fact]
    public void AddJoinRpgTelegram_ResolvesFactoryAndAllDefaultContracts()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Telegram:BotId"] = BotId.ToString(),
            ["Telegram:BotSecret"] = "bot-secret",
            ["Telegram:BotKey"] = "default",
        }).Build();
        using var provider = new ServiceCollection()
            .AddLogging()
            .AddJoinRpgTelegram(configuration)
            .BuildServiceProvider();

        var factory = provider.GetRequiredService<ITelegramServiceFactory>();

        factory.GetSender().ShouldBeOfType<TelegramSender>();
        factory.GetBotInfo().ShouldBeOfType<TelegramBotInfoProvider>();
    }

    private static string Updates(params string[] updates)
        => "{\"ok\":true,\"result\":[" + string.Join(",", updates) + "]}";

    private static string MyChatMember(int updateId, string chatJson, string newStatus)
        => "{\"update_id\":" + updateId
            + ",\"my_chat_member\":{\"chat\":" + chatJson
            + ",\"from\":{\"id\":5,\"is_bot\":false,\"first_name\":\"Admin\"},\"date\":1700000000,"
            + "\"old_chat_member\":{\"status\":\"left\",\"user\":{\"id\":123456,\"is_bot\":true,\"first_name\":\"Bot\"}},"
            + "\"new_chat_member\":{\"status\":\"" + newStatus
            + "\",\"user\":{\"id\":123456,\"is_bot\":true,\"first_name\":\"Bot\"}}}}";

    private static string ChatMember(string status, string additionalProperties = "")
        => "{\"status\":\"" + status
            + "\",\"user\":{\"id\":123456,\"is_bot\":true,\"first_name\":\"Bot\"}"
            + additionalProperties + "}";

    private static TelegramBotInfoProvider CreateAccessService(
        string chatJson,
        string memberJson,
        out TelegramBotApiTestHandler handler)
    {
        handler = new TelegramBotApiTestHandler((request, _) => Task.FromResult(GetApiMethod(request) switch
        {
            "getChat" => Ok(chatJson),
            "getChatMember" => Ok(memberJson),
            var method => throw new InvalidOperationException("Unexpected Telegram method " + method),
        }));
        return CreateService(handler);
    }

    private static TelegramBotInfoProvider CreateService(string responseJson)
        => CreateService(new TelegramBotApiTestHandler(HttpStatusCode.OK, responseJson));

    private static TelegramBotInfoProvider CreateService(
        HttpMessageHandler handler,
        TelegramBotOptions? options = null)
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.telegram.org"),
            Timeout = TimeSpan.FromSeconds(10),
        };
        return new TelegramBotInfoProvider(
            Options.Create(options ?? EnabledOptions),
            new SingleHttpClientFactory(httpClient));
    }

    private static TelegramBotApiTestHandler CreatePendingHandler()
        => new(async cancellationToken =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return Ok("""{"id":-100111,"type":"channel","title":"Канал А"}""");
        });

    private static HttpResponseMessage Ok(string resultJson)
        => TelegramBotApiTestHandler.CreateJsonResponse(
            HttpStatusCode.OK,
            "{\"ok\":true,\"result\":" + resultJson + "}");

    private static HttpResponseMessage ApiError(int errorCode, string description)
        => TelegramBotApiTestHandler.CreateJsonResponse(
            (HttpStatusCode)errorCode,
            JsonSerializer.Serialize(new { ok = false, error_code = errorCode, description }));

    private static string GetApiMethod(TelegramBotApiRequest request)
        => request.RequestUri.ShouldNotBeNull().AbsolutePath.Split('/').Last();

    private static void AssertChatId(TelegramBotApiRequest request, long expectedChatId)
    {
        using var json = JsonDocument.Parse(request.Content.ShouldNotBeNull());
        json.RootElement.GetProperty("chat_id").GetInt64().ShouldBe(expectedChatId);
    }

    private sealed class SingleHttpClientFactory(HttpClient httpClient) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
            name.ShouldBe(TelegramHttpClientFactory.HttpClientName);
            return httpClient;
        }
    }
}
