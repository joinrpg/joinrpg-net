using System.Net;
using HtmlAgilityPack;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Dal.Impl;
using JoinRpg.Data.Interfaces;
using JoinRpg.IntegrationTest.TestInfrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// Ошибка сохранения профиля возвращает ту же форму с сообщением и введёнными данными, а не 500 (#6859).
/// </summary>
public class SetupProfileErrorScenario(JoinApplicationFactory factory) : IClassFixture<JoinApplicationFactory>
{
    private const string PageUrl = "manage/setupprofile";

    [Fact]
    public async Task ForeignUserId_RedisplaysFullFormWithError()
    {
        var (userId, email, client, token) = await CreateLoggedInUser();

        var response = await Post(client, token, ("UserId", (userId.Value + 1).ToString()), ("SurName", "Введённая"));

        var page = await ShouldBeFormWithSummaryError(response, email);
        InputValue(page, "SurName").ShouldBe("Введённая");
        page.DocumentNode.SelectSingleNode("//h3[@id='avatar']/following::table").ShouldNotBeNull();
        (await GetProfile(userId)).UserFullName.SurName.ShouldBeNull();
    }

    /// <summary>
    /// Дата до 1753 года не влезает в datetime, и падает уже сам SaveChanges — сущность в контексте к этому
    /// моменту изменена. Несохранённая дата должна остаться в поле ввода, а не выглядеть как сохранённая.
    /// </summary>
    [Fact]
    public async Task DatabaseError_KeepsUnsavedBirthDateEditable()
    {
        var (userId, email, client, token) = await CreateLoggedInUser();

        var response = await Post(client, token,
            ("UserId", userId.Value.ToString()), ("SurName", "Введённая"), ("BirthDate", "1000-02-03"));

        var page = await ShouldBeFormWithSummaryError(response, email);
        InputValue(page, "SurName").ShouldBe("Введённая");
        InputValue(page, "BirthDate").ShouldBe("1000-02-03");
        (await GetProfile(userId)).BirthDate.ShouldBeNull();
    }

    [Fact]
    public async Task VerifiedProfile_StaysVerifiedAfterError()
    {
        var (userId, email, client, token) = await CreateLoggedInUser();
        using (var scope = factory.Services.CreateScope())
        {
            _ = await scope.ServiceProvider.GetRequiredService<MyDbContext>().Database.ExecuteSqlCommandAsync(
                "UPDATE dbo.Users SET VerifiedProfileFlag = 1, SurName = N'Подтверждённая' WHERE UserId = @p0", userId.Value);
        }

        var response = await Post(client, token, ("UserId", (userId.Value + 1).ToString()));

        var page = await ShouldBeFormWithSummaryError(response, email);
        InputValue(page, "SurName").ShouldBe("Подтверждённая");
        page.GetElementbyId("remove-verification").ShouldNotBeNull();
    }

    [Fact]
    public async Task InvalidBirthDate_IsNotSilentlyIgnored()
    {
        var (userId, _, client, token) = await CreateLoggedInUser();

        var response = await Post(client, token,
            ("UserId", userId.Value.ToString()), ("SurName", "Введённая"), ("BirthDate", "не дата"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.AsHtmlDocument()).DocumentNode
            .SelectSingleNode("//*[@data-valmsg-for='BirthDate' and contains(@class, 'field-validation-error')]").ShouldNotBeNull();
        (await GetProfile(userId)).UserFullName.SurName.ShouldBeNull();
    }

    [Fact]
    public async Task ValidForm_IsSaved()
    {
        var (userId, _, client, token) = await CreateLoggedInUser();

        // Пустые паспорт и адрес — обычное дело, проверка ModelState не должна их требовать.
        var response = await Post(client, token,
            ("UserId", userId.Value.ToString()), ("LastClaimId", ""), ("LastClaimProjectId", ""),
            ("SurName", "Введённая"), ("BirthDate", "1985-06-12"), ("PassportData", ""), ("RegistrationAddress", ""));

        response.StatusCode.ShouldBe(HttpStatusCode.Found, await response.DescribeValidationErrorsAsync());
        var profile = await GetProfile(userId);
        profile.UserFullName.SurName!.Value.ShouldBe("Введённая");
        profile.BirthDate.ShouldBe(new DateOnly(1985, 6, 12));
    }

    private static Task<HttpResponseMessage> Post(HttpClient client, string token, params (string Name, string Value)[] fields)
        => client.PostFormAsync(PageUrl, token, [("SocialNetworkAccess", "Public"), .. fields]);

    private static async Task<HtmlDocument> ShouldBeFormWithSummaryError(HttpResponseMessage response, string email)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var page = await response.AsHtmlDocument();
        page.DocumentNode.SelectSingleNode("//*[contains(@class, 'validation-summary-errors')]").ShouldNotBeNull();
        WebUtility.HtmlDecode(page.DocumentNode.SelectSingleNode("//h3[@id='account']/following::dd").ShouldNotBeNull().InnerText).ShouldContain(email);
        return page;
    }

    private static string InputValue(HtmlDocument page, string name)
        => WebUtility.HtmlDecode(page.DocumentNode.SelectSingleNode($"//input[@name='{name}']").ShouldNotBeNull().GetAttributeValue("value", ""));

    private async Task<DomainTypes.Users.UserInfoExtended> GetProfile(UserIdentification userId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IUserRepository>().GetRequiredUserInfoExtended(userId);
    }

    private async Task<(UserIdentification UserId, string Email, HttpClient Client, string Token)> CreateLoggedInUser()
    {
        using var scope = factory.Services.CreateScope();
        var (userId, email) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(scope.ServiceProvider);
        var client = await TestUserProjectHelpers.CreateAuthenticatedClientAsync(
            factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }),
            email,
            followsRedirects: false);
        return (userId, email, client, await client.GetAntiforgeryTokenAsync(PageUrl));
    }
}
