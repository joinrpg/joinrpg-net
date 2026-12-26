using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace JoinRpg.IdPortal.Test.Scenarios;

[Collection("IdPortal")]
public class ChangePasswordScenario(IdPortalApplicationFactory factory)
{
    /// <summary>
    /// Поля пароля в JoinEditForm Static привязываются к модели по полному пути (Input.OldPassword): форма проходит валидацию
    /// и доходит до проверки текущего пароля. Неверный текущий пароль — состояние пользователя не меняется.
    /// </summary>
    [Fact]
    public async Task ChangePassword_WithWrongOldPassword_ShowsIdentityErrorAndHidesPasswords()
    {
        const string wrongOldPassword = "WrongOldPassword1!";
        const string newPassword = "AnotherPassword1!";
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = true });

        var loginPage = await client.GetAsync("/Account/Login");
        var loginDoc = await loginPage.AsHtmlDocument();
        var loginFields = loginDoc.GetFormFields();
        loginFields.Fill("Input.Email", IdPortalApplicationFactory.TestUserEmail);
        loginFields.Fill("Input.Password", IdPortalApplicationFactory.TestUserPassword);
        await client.PostAsync(loginDoc.GetFormAction("/Account/Login"), new FormUrlEncodedContent(loginFields!));

        var page = await client.GetAsync("/Account/Manage/ChangePassword");
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.RequestMessage!.RequestUri!.AbsolutePath.ShouldBe("/Account/Manage/ChangePassword");
        var doc = await page.AsHtmlDocument();
        var fields = doc.GetFormFields();
        fields.Fill("Input.OldPassword", wrongOldPassword);
        fields.Fill("Input.NewPassword", newPassword);
        fields.Fill("Input.ConfirmPassword", newPassword);

        var response = await client.PostAsync(doc.GetFormAction("/Account/Manage/ChangePassword"), new FormUrlEncodedContent(fields!));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        // Нет сообщений валидации (ни в JoinValidationSummary, ни под полями) — поля привязались к модели
        html.ShouldNotContain("join-validation-summary");
        html.ShouldNotContain("validation-message");
        html.ShouldContain("join-alert--danger");
        html.ShouldNotContain(wrongOldPassword);
        html.ShouldNotContain(newPassword);
    }
}
