using System.Security.Claims;
using JoinRpg.Common.WebInfrastructure;
using JoinRpg.DomainTypes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using ModelContextProtocol;

namespace JoinRpg.Mcp.Test;

/// <summary>
/// Главный MCP-специфичный риск (ADR012 §4): токен с урезанным списком проектов не должен
/// давать доступ к проектам вне claim <c>projects</c>, даже если сам пользователь мастер и там.
/// </summary>
public class McpAuthContextTests
{
    [Fact]
    public void IsProjectGranted_ProjectInClaim_ReturnsTrue()
    {
        var context = CreateContext("1,2,3");

        context.IsProjectGranted(2).ShouldBeTrue();
    }

    [Fact]
    public void IsProjectGranted_ProjectNotInClaim_ReturnsFalse()
    {
        var context = CreateContext("1,2,3");

        context.IsProjectGranted(999).ShouldBeFalse();
    }

    [Fact]
    public void IsProjectGranted_NoClaimAtAll_ReturnsFalse()
    {
        var context = CreateContext(claimValue: null);

        context.IsProjectGranted(1).ShouldBeFalse();
    }

    [Fact]
    public void EnsureProjectGranted_ProjectNotInClaim_ThrowsMcpException()
    {
        var context = CreateContext("1,2,3");

        var exception = Should.Throw<McpException>(() => context.EnsureProjectGranted(999));

        // Без отзыва переподключение берёт старый список проектов — ошибка обязана вести на страницу отзыва.
        exception.Message.ShouldContain("https://id.example.com/oauth/applications");
    }

    [Fact]
    public void EnsureProjectGranted_ProjectInClaim_DoesNotThrow()
    {
        var context = CreateContext("1,2,3");

        Should.NotThrow(() => context.EnsureProjectGranted(1));
    }

    [Fact]
    public void GetGrantedProject_ReturnsProjectOfId()
        => CreateContext("1,2").GetGrantedProject(new ClaimIdentification(2, 10)).ShouldBe(new ProjectIdentification(2));

    [Fact]
    public void GetGrantedProject_OptionalIdsMayBeNull()
        => CreateContext("1,2")
            .GetGrantedProject(new ProjectIdentification(2), optionalIds: [null, new CharacterIdentification(2, 3)])
            .ShouldBe(new ProjectIdentification(2));

    [Fact]
    public void GetGrantedProject_NullInRequiredList_IsRefused()
        => Should.Throw<McpException>(() => CreateContext("1")
                .GetGrantedProject(new CharacterIdentification(1, 3), requiredIds: [new ProjectFieldIdentification(1, 4), null]))
            .Message.ShouldContain("null");

    [Fact]
    public void GetGrantedProject_RequiredIdFromOtherProject_IsRefused()
        => Should.Throw<McpException>(() => CreateContext("1,2")
                .GetGrantedProject(new CharacterIdentification(1, 3), requiredIds: [new ProjectFieldIdentification(2, 4)]))
            .Message.ShouldContain("из разных проектов");

    [Fact]
    public void GetGrantedProject_NotGranted_IsRefused()
        => Should.Throw<McpException>(() => CreateContext("1").GetGrantedProject(new ClaimIdentification(999, 10)))
            .Message.ShouldContain("999");

    [Fact]
    public void GetGrantedProject_NullId_NamesParameter()
    {
        ClaimIdentification? claimId = null;

        Should.Throw<McpException>(() => CreateContext("1").GetGrantedProject(claimId)).Message.ShouldContain("claimId");
    }

    /// <summary>Необязательный id (например, курсор страницы) тоже не должен вести в чужой проект.</summary>
    [Theory]
    [InlineData("1", "не предоставлен")]
    [InlineData("1,2", "из разных проектов")]
    public void GetGrantedProject_OptionalIdFromOtherProject_IsRefused(string granted, string expected)
        => Should.Throw<McpException>(() => CreateContext(granted)
                .GetGrantedProject(new ProjectIdentification(1), optionalIds: [new CharacterIdentification(2, 3)]))
            .Message.ShouldContain(expected);

    [Fact]
    public void GetGrantedProjectOfAll_ReturnsCommonProject()
        => CreateContext("1,2")
            .GetGrantedProjectOfAll([new ClaimIdentification(2, 10), new ClaimIdentification(2, 11)])
            .ShouldBe(new ProjectIdentification(2));

    [Theory]
    [InlineData("1", "не предоставлен")]
    [InlineData("1,2", "из разных проектов")]
    public void GetGrantedProjectOfAll_LastIdFromOtherProject_IsRefused(string granted, string expected)
        => Should.Throw<McpException>(() => CreateContext(granted)
                .GetGrantedProjectOfAll([new ClaimIdentification(1, 10), new ClaimIdentification(2, 10)]))
            .Message.ShouldContain(expected);

    [Fact]
    public void GetGrantedProjectOfAll_EmptyOrNull_IsRefused()
    {
        var context = CreateContext("1");
        List<ClaimIdentification?>? missing = null;
        List<ClaimIdentification?> withNull = [new ClaimIdentification(1, 10), null];

        Should.Throw<McpException>(() => context.GetGrantedProjectOfAll(missing)).Message.ShouldContain("missing");
        Should.Throw<McpException>(() => context.GetGrantedProjectOfAll<ClaimIdentification>([]));
        Should.Throw<McpException>(() => context.GetGrantedProjectOfAll(withNull)).Message.ShouldContain("withNull");
    }

    internal static readonly IOptions<JoinRpgHostNamesOptions> HostNames = Options.Create(new JoinRpgHostNamesOptions
    {
        MainHost = "example.com",
        IdHost = "id.example.com",
        KogdaIgraHost = "kogda-igra.example.com",
        RatingHost = "rating.example.com",
    });

    private static McpAuthContext CreateContext(string? claimValue)
    {
        var identity = claimValue is null
            ? new ClaimsIdentity()
            : new ClaimsIdentity([new Claim("projects", claimValue)]);

        var httpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
        var accessor = new FakeHttpContextAccessor { HttpContext = httpContext };

        return new McpAuthContext(accessor, HostNames);
    }

    private sealed class FakeHttpContextAccessor : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get; set; }
    }
}
