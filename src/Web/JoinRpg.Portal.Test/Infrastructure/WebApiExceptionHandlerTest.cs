using System.Text.Json;
using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.DomainTypes.SiteBanners;
using JoinRpg.Portal.Infrastructure;
using JoinRpg.Web.AdminTools;
using JoinRpg.Web.AdminTools.Advertisement;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Portal.Test.Infrastructure;

public class WebApiExceptionHandlerTest
{
    private static readonly ProjectIdentification ProjectId = new(1611);

    private static DefaultHttpContext CreateHttpContext(string path)
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        return new DefaultHttpContext
        {
            RequestServices = services,
            Request = { Path = path },
            Response = { Body = new MemoryStream() },
        };
    }

    private static async Task<(bool Handled, JsonElement Problem)> Handle(HttpContext httpContext, Exception exception)
    {
        var handler = new WebApiExceptionHandler(httpContext.RequestServices.GetRequiredService<IProblemDetailsService>());
        var handled = await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);
        httpContext.Response.Body.Position = 0;
        var problem = handled ? JsonDocument.Parse(httpContext.Response.Body).RootElement : default;
        return (handled, problem);
    }

    [Fact]
    public async Task BlockedProject_InWebApi_ReturnsConflictWithReason()
    {
        var httpContext = CreateHttpContext("/webapi/1611/project/SaveContactSettings");

        var (handled, problem) = await Handle(httpContext, new ProjectBlockedException(ProjectId));

        handled.ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        httpContext.Response.ContentType.ShouldBe("application/problem+json");
        problem.GetProperty("title").GetString().ShouldBe("Проект заблокирован на время восстановления данных, изменения в нём сейчас невозможны");
    }

    [Fact]
    public async Task ProjectNotFound_InWebApi_ReturnsNotFoundWithReason()
    {
        var httpContext = CreateHttpContext("/webapi/1611/project/SaveContactSettings");

        var (handled, problem) = await Handle(httpContext, new ProjectNotFoundException(ProjectId));

        handled.ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status404NotFound);
        problem.GetProperty("title").GetString().ShouldBe("Проект не найден");
    }

    // «Автопринять мою заявку» доступна только владельцу: чужой стук в endpoint — отказ, не 500
    [Fact]
    public async Task PlayerOnly_InWebApi_ReturnsForbiddenWithReason()
    {
        var httpContext = CreateHttpContext("/webapi/ClaimOperations/AutoApproveMyClaim");
        var exception = new PlayerOnlyException(new ClaimIdentification(ProjectId, 5), 42);

        var (handled, problem) = await Handle(httpContext, exception);

        handled.ShouldBeTrue();
        WebApiExceptionHandler.IsExpectedRefusal(exception).ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        problem.GetProperty("title").GetString().ShouldBe("Недоступно: заявку подал другой игрок");
    }

    // Остров настроек заявок показывает причину, если шаблоном по умолчанию выбран закрытый для игроков (#3303).
    [Fact]
    public async Task DefaultTemplateMustAcceptClaims_InWebApi_ReturnsConflictWithReason()
    {
        var httpContext = CreateHttpContext("/webapi/1611/project/SaveClaimSettings");
        var exception = new DefaultTemplateMustAcceptClaimsException(new CharacterIdentification(ProjectId, 5));

        var (handled, problem) = await Handle(httpContext, exception);

        handled.ShouldBeTrue();
        WebApiExceptionHandler.IsExpectedRefusal(exception).ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        problem.GetProperty("title").GetString().ShouldStartWith("Шаблон по умолчанию должен принимать заявки игроков");
    }

    [Fact]
    public async Task CharacterTypeChangeWithActiveClaims_InXGameApi_ReturnsConflictWithReason()
    {
        var httpContext = CreateHttpContext("/x-game-api/1611/characters/5/settings");
        var exception = new CharacterTypeChangeWithActiveClaimsException(new CharacterIdentification(ProjectId, 5));

        var (handled, problem) = await Handle(httpContext, exception);

        handled.ShouldBeTrue();
        WebApiExceptionHandler.IsExpectedRefusal(exception).ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        problem.GetProperty("title").GetString().ShouldNotBeNull().ShouldContain("активные заявки");
    }

    [Fact]
    public async Task ParentCommentNotFound_InWebApi_ReturnsNotFoundWithReason()
    {
        var httpContext = CreateHttpContext("/webapi/claim-comment/AddComment");

        var (handled, problem) = await Handle(httpContext, new ParentCommentNotFoundException(12345));

        handled.ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status404NotFound);
        problem.GetProperty("title").GetString().ShouldStartWith("Комментарий, на который вы отвечаете, не найден");
    }

    // Несуществующий персонаж/заявка/пользователь — «не найдено», а не 500 (#6072)
    [Fact]
    public async Task EntityNotFound_InWebApi_ReturnsNotFoundWithReason()
    {
        var httpContext = CreateHttpContext("/webapi/1611/character/LoadCharacters");
        var exception = new JoinRpgEntityNotFoundException(35747, "character");

        var (handled, problem) = await Handle(httpContext, exception);

        handled.ShouldBeTrue();
        WebApiExceptionHandler.IsExpectedRefusal(exception).ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status404NotFound);
        problem.GetProperty("title").GetString().ShouldBe("Запрошенный объект не найден — возможно, он был удалён");
    }

    // Отказ Identity при смене email в админке — штатный, не 500 (#5891)
    [Fact]
    public async Task UserAdminActionRefused_InWebApi_ReturnsBadRequestWithMessage()
    {
        var httpContext = CreateHttpContext("/webapi/UserAdmin/ChangeEmail");

        var (handled, problem) = await Handle(httpContext, new UserAdminActionRefusedException("Этот email уже используется другим пользователем"));

        handled.ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        problem.GetProperty("title").GetString().ShouldBe("Этот email уже используется другим пользователем");
        WebApiExceptionHandler.IsExpectedRefusal(new UserAdminActionRefusedException("")).ShouldBeTrue();
    }

    // Отказ при создании канала рекламы в админке — штатный, не 500
    [Fact]
    public async Task PostingChannelActionRefused_InWebApi_ReturnsBadRequestWithMessage()
    {
        var httpContext = CreateHttpContext("/webapi/PostingChannel/CreateChannel");

        var (handled, problem) = await Handle(httpContext, new PostingChannelActionRefusedException("Этот чат уже занят каналом рекламы"));

        handled.ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        problem.GetProperty("title").GetString().ShouldBe("Этот чат уже занят каналом рекламы");
        WebApiExceptionHandler.IsExpectedRefusal(new PostingChannelActionRefusedException("")).ShouldBeTrue();
    }

    // Два админа правят баннер одновременно: второй видит причину, а не 500 (ADR034)
    [Fact]
    public async Task SiteBannerNotCurrent_InWebApi_ReturnsConflictWithReason()
    {
        var httpContext = CreateHttpContext("/webapi/SiteBanner/Withdraw");
        var exception = new SiteBannerNotCurrentException(new SiteBannerIdentification(1));

        var (handled, problem) = await Handle(httpContext, exception);

        handled.ShouldBeTrue();
        WebApiExceptionHandler.IsExpectedRefusal(exception).ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        problem.GetProperty("title").GetString().ShouldStartWith("Этот баннер уже не показывается");
    }

    [Fact]
    public async Task VisibleReplyToHiddenComment_InWebApi_ReturnsConflictWithReason()
    {
        var httpContext = CreateHttpContext("/webapi/claim-comment/AddComment");

        var (handled, problem) = await Handle(httpContext, new VisibleReplyToHiddenCommentException(12345));

        handled.ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        problem.GetProperty("title").GetString().ShouldStartWith("Ответ на комментарий, скрытый от игрока");
    }

    // Форма создания поля показывает причину, а не «Не удалось сохранить поле», при втором поле расписания
    [Fact]
    public async Task ScheduleFieldShouldBeUnique_InWebApi_ReturnsConflictWithReason()
    {
        var httpContext = CreateHttpContext("/webapi/project-field-operations/CreateField");
        var exception = new JoinFieldScheduleShouldBeUniqueException(new Project { ProjectId = ProjectId.Value });

        var (handled, problem) = await Handle(httpContext, exception);

        handled.ShouldBeTrue();
        WebApiExceptionHandler.IsExpectedRefusal(exception).ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        problem.GetProperty("title").GetString().ShouldBe("Невозможно добавить второе поле с настройками расписания");
    }

    // Остров настроек полей показывает причину, если выбрать непубличное поле имени персонажа (#965)
    [Fact]
    public async Task NameFieldShouldBePublic_InWebApi_ReturnsConflictWithReason()
    {
        var httpContext = CreateHttpContext("/webapi/1611/project/SaveFieldSettings");
        var exception = Should.Throw<JoinRpgFieldSettingsViolationException>(
            new MockedProject().AddField(f => f.IsPublic = false).EnsureCanBeNameField);

        var (handled, problem) = await Handle(httpContext, exception);

        handled.ShouldBeTrue();
        WebApiExceptionHandler.IsExpectedRefusal(exception).ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        problem.GetProperty("title").GetString().ShouldStartWith("Поле, привязанное к имени персонажа, должно быть публичным");
    }

    // Поле удаляется только через webapi: без перевода в 409 мастер видел «Неизвестную ошибку на сервере»
    [Fact]
    public async Task NameFieldDelete_InWebApi_ReturnsConflictWithReason()
    {
        var httpContext = CreateHttpContext("/webapi/project-field-operations/Delete");
        var exception = new JoinRpgNameFieldDeleteException(new ProjectField { ProjectId = ProjectId.Value, FieldName = "Имя персонажа" });

        var (handled, problem) = await Handle(httpContext, exception);

        handled.ShouldBeTrue();
        WebApiExceptionHandler.IsExpectedRefusal(exception).ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        problem.GetProperty("title").GetString().ShouldBe("Невозможно удалить поле, потому что оно привязано к имени персонажа");
    }

    // Перекрёстные правила настроек поля проверяет сервис — остров настройки поля показывает их текстом
    [Fact]
    public async Task FieldSettingsViolation_InWebApi_ReturnsConflictWithAllReasons()
    {
        var httpContext = CreateHttpContext("/webapi/1611/fields/UpdateField");
        var exception = new JoinRpgFieldSettingsViolationException(
            new MockedProject().AddField(f => f.FieldName = "Скрытое поле"),
            [FieldSettingsViolation.PrintedFieldHiddenFromPlayer, FieldSettingsViolation.ClaimFieldValidForNpc]);

        var (handled, problem) = await Handle(httpContext, exception);

        handled.ShouldBeTrue();
        WebApiExceptionHandler.IsExpectedRefusal(exception).ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        problem.GetProperty("title").GetString().ShouldBe(
            "Невозможно включить в распечатки поле, скрытое от игрока. Невозможно разрешить NPC поля, связанные с заявкой.");
    }

    /// <summary>
    /// Каждое нарушение объясняется пользователю — новое значение enum без текста уронит запрос 500-й.
    /// </summary>
    [Fact]
    public void FieldSettingsViolation_EveryValueHasText()
    {
        foreach (var violation in Enum.GetValues<FieldSettingsViolation>())
        {
            FieldSettingsViolationTexts.GetText(violation).ShouldNotBeNullOrWhiteSpace();
        }
    }

    [Fact]
    public async Task UnknownException_InWebApi_ReturnsServerErrorProblem()
    {
        var httpContext = CreateHttpContext("/webapi/1611/project/SaveContactSettings");

        var (handled, problem) = await Handle(httpContext, new InvalidOperationException("секрет"));

        handled.ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status500InternalServerError);
        problem.GetProperty("title").GetString().ShouldBe("Неизвестная ошибка на сервере");
        problem.GetRawText().ShouldNotContain("секрет");
    }

    /// <summary>
    /// Так обработчик вызывает <c>UseExceptionHandler</c> со страницей ошибки: путь запроса уже переписан на
    /// <c>/error</c>, исходный — в <see cref="IExceptionHandlerPathFeature"/>.
    /// </summary>
    [Fact]
    public async Task WebApiPathRewrittenToErrorPage_StillHandled()
    {
        var httpContext = CreateHttpContext("/error");
        httpContext.Features.Set<IExceptionHandlerPathFeature>(
            new ExceptionHandlerFeature { Path = "/webapi/1611/project/SaveContactSettings", Error = new ProjectBlockedException(ProjectId) });

        var (handled, problem) = await Handle(httpContext, new ProjectBlockedException(ProjectId));

        handled.ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        problem.GetProperty("title").GetString().ShouldStartWith("Проект заблокирован");
    }

    [Fact]
    public async Task PageRewrittenToErrorPage_NotHandled()
    {
        var httpContext = CreateHttpContext("/error");
        httpContext.Features.Set<IExceptionHandlerPathFeature>(
            new ExceptionHandlerFeature { Path = "/1611/project/settings", Error = new ProjectBlockedException(ProjectId) });

        var (handled, _) = await Handle(httpContext, new ProjectBlockedException(ProjectId));

        handled.ShouldBeFalse();
    }

    [Fact]
    public async Task OutsideWebApi_NotHandled()
    {
        var httpContext = CreateHttpContext("/1611/project/settings");

        var (handled, _) = await Handle(httpContext, new ProjectBlockedException(ProjectId));

        handled.ShouldBeFalse();
    }

    // Внешнее API (x-api / x-game-api) получает ProblemDetails на тех же условиях, что и /webapi
    [Fact]
    public async Task ProjectNotFound_InXApi_ReturnsNotFoundWithReason()
    {
        var httpContext = CreateHttpContext("/x-api/users/1/");

        var (handled, problem) = await Handle(httpContext, new ProjectNotFoundException(ProjectId));

        handled.ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status404NotFound);
        problem.GetProperty("title").GetString().ShouldBe("Проект не найден");
    }

    [Fact]
    public async Task ProjectDeactivated_InXGameApi_ReturnsConflictWithReason()
    {
        var httpContext = CreateHttpContext("/x-game-api/1611/characters");

        var (handled, problem) = await Handle(httpContext, new ProjectDeactivatedException(ProjectId));

        handled.ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        problem.GetProperty("title").GetString().ShouldBe("Проект находится в архиве, изменения в нём невозможны");
    }

    // «/x-api-fake» — не сегмент «x-api»: обрабатывать нельзя, это обычная страница
    [Fact]
    public async Task LookalikePathOutsideApi_NotHandled()
    {
        var httpContext = CreateHttpContext("/x-api-fake/something");

        var (handled, _) = await Handle(httpContext, new ProjectNotFoundException(ProjectId));

        handled.ShouldBeFalse();
    }

    [Fact]
    public void UnknownException_IsNotExpectedRefusal()
    {
        WebApiExceptionHandler.IsExpectedRefusal(new InvalidOperationException()).ShouldBeFalse();
        WebApiExceptionHandler.IsExpectedRefusal(new ProjectDeactivatedException(ProjectId)).ShouldBeTrue();
    }
}
