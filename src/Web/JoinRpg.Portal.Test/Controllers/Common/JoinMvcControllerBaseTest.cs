using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Portal.Controllers.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace JoinRpg.Portal.Test.Controllers.Common;

public class JoinMvcControllerBaseTest
{
    // Регрессия: JoinRpgSlotLimitedException (переполнение слота при одобрении заявки мастером —
    // ожидаемая бизнес-ситуация) должна показываться игроку понятным сообщением и не логироваться
    // как ошибка, а не проваливаться в default-ветку с LogError и "Неожиданная ошибка".
    [Fact]
    public void AddModelException_SlotLimitedException_ShouldAddFriendlyErrorWithoutLoggingError()
    {
        var mock = new MockedProject();
        var logger = new RecordingLogger();
        var controller = new TestController
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = CreateHttpContext(logger),
            },
        };

        controller.CallAddModelException(new JoinRpgSlotLimitedException(mock.Character));

        controller.ModelState.IsValid.ShouldBeFalse();
        var error = controller.ModelState[""]!.Errors.ShouldHaveSingleItem();
        error.ErrorMessage.ShouldBe("Не удалось принять заявку: свободные места на эту роль закончились");
        logger.ErrorCount.ShouldBe(0);
    }

    // Регрессия: OnlyOneApprovedClaimException (у игрока уже есть одобренная заявка, а проект
    // допускает только одного персонажа на игрока — ожидаемая бизнес-ситуация) должна показываться
    // понятным сообщением и не логироваться как ошибка, а не проваливаться в default-ветку
    // с LogError и "Неожиданная ошибка". См. #4691.
    [Fact]
    public void AddModelException_OnlyOneApprovedClaimException_ShouldAddFriendlyErrorWithoutLoggingError()
    {
        var logger = new RecordingLogger();
        var controller = new TestController
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = CreateHttpContext(logger),
            },
        };

        controller.CallAddModelException(new OnlyOneApprovedClaimException());

        controller.ModelState.IsValid.ShouldBeFalse();
        var error = controller.ModelState[""]!.Errors.ShouldHaveSingleItem();
        error.ErrorMessage.ShouldBe("Действие невозможно: у игрока уже есть принятая заявка на другого персонажа, а в этом проекте можно играть только одного");
        logger.ErrorCount.ShouldBe(0);
    }

    // Регрессия: InsufficientContactsException (мастера требуют заполнить контакты, а игрок их не
    // заполнил — ожидаемая бизнес-ситуация) не была разобрана в AddModelException и проваливалась
    // в default-ветку: игрок вместо объяснения видел "Неожиданная ошибка, обратитесь в техподдержку".
    [Fact]
    public void AddModelException_InsufficientContactsException_ShouldAddFriendlyErrorWithoutLoggingError()
    {
        var logger = new RecordingLogger();
        var controller = new TestController
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = CreateHttpContext(logger),
            },
        };

        controller.CallAddModelException(new InsufficientContactsException());

        controller.ModelState.IsValid.ShouldBeFalse();
        var error = controller.ModelState[""]!.Errors.ShouldHaveSingleItem();
        error.ErrorMessage.ShouldBe("Для отправки заявки необходимы контакты");
        logger.ErrorCount.ShouldBe(0);
    }

    // Регрессия: FieldValueInvalidException (форма устарела — выбранный вариант выключили, пока её
    // заполняли) уходила в default-ветку с LogError и "Неожиданная ошибка". См. #5891.
    [Fact]
    public void AddModelException_FieldValueInvalidException_ShouldAddFriendlyErrorAtFieldWithoutLoggingError()
    {
        var logger = new RecordingLogger();
        var controller = new TestController
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = CreateHttpContext(logger),
            },
        };
        var fieldId = new ProjectFieldIdentification(new ProjectIdentification(1), 42);

        controller.CallAddModelException(new FieldValueInvalidException(fieldId, "Заезд", 15802));

        var expected = "В поле «Заезд» выбран вариант, который больше недоступен (его отключили, удалили или закрыли для игроков), — выберите другой";
        controller.ModelState[""]!.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(expected);
        controller.ModelState[Web.Models.FieldValueViewModel.HtmlIdPrefix + 42]!.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(expected);
        logger.ErrorCount.ShouldBe(0);
    }

    /// <summary>Поле закрыли, пока форма была открыта (ADR037 §2).</summary>
    [Fact]
    public void AddModelException_FieldReadOnlyException_ShouldAddFriendlyErrorAtFieldWithoutLoggingError()
    {
        var logger = new RecordingLogger();
        var controller = new TestController
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = CreateHttpContext(logger),
            },
        };

        controller.CallAddModelException(new FieldReadOnlyException(new ProjectFieldIdentification(new ProjectIdentification(1), 42), "Кодовое имя"));

        controller.ModelState[""]!.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldStartWith("Поле «Кодовое имя» только для чтения");
        controller.ModelState[Web.Models.FieldValueViewModel.HtmlIdPrefix + 42]!.Errors.ShouldHaveSingleItem();
        logger.ErrorCount.ShouldBe(0);
    }

    [Theory]
    [InlineData("Заклинания", "«Заклинания» недоступно")]
    [InlineData(null, "Одно из заполненных полей недоступно")] // сохраняет игрок: название ему не раскрываем
    public void AddModelException_FieldNotAvailableException_ShouldAddFriendlyErrorAtFieldWithoutLoggingError(
        string? fieldName,
        string expected)
    {
        var logger = new RecordingLogger();
        var controller = new TestController
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = CreateHttpContext(logger),
            },
        };

        controller.CallAddModelException(new FieldNotAvailableException(
            new ProjectFieldIdentification(new ProjectIdentification(1), 42), fieldName));

        controller.ModelState[""]!.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldContain(expected);
        controller.ModelState[Web.Models.FieldValueViewModel.HtmlIdPrefix + 42]!.Errors.ShouldHaveSingleItem()
            .ErrorMessage.ShouldContain(expected);
        logger.ErrorCount.ShouldBe(0);
    }

    // Регрессия: вместо сообщения показывался ToString() — тип исключения и стек вызовов (#6786).
    // Стек есть только у брошенного исключения, поэтому здесь его именно бросаем.
    [Fact]
    public void AddModelException_JoinValidationException_ShouldShowOnlyMessage()
    {
        var logger = new RecordingLogger();
        var controller = new TestController
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = CreateHttpContext(logger),
            },
        };

        try
        {
            throw new JoinValidationException("Для вводной-сетки выберите сетку ролей.");
        }
        catch (JoinValidationException exception)
        {
            controller.CallAddModelException(exception);
        }

        controller.ModelState[""]!.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("Для вводной-сетки выберите сетку ролей.");
        logger.ErrorCount.ShouldBe(0);
    }

    private static DefaultHttpContext CreateHttpContext(ILogger<JoinMvcControllerBase> logger)
    {
        var httpContext = new DefaultHttpContext
        {
            RequestServices = new TestServiceProvider().WithService(logger),
        };
        return httpContext;
    }

    private sealed class TestController : JoinMvcControllerBase
    {
        public void CallAddModelException(Exception exception) => AddModelException(exception);
    }

    private sealed class TestServiceProvider : IServiceProvider
    {
        private readonly Dictionary<Type, object> services = new();

        public TestServiceProvider WithService<T>(T service) where T : notnull
        {
            services[typeof(T)] = service;
            return this;
        }

        public object? GetService(Type serviceType) => services.TryGetValue(serviceType, out var service) ? service : null;
    }

    private sealed class RecordingLogger : ILogger<JoinMvcControllerBase>
    {
        public int ErrorCount { get; private set; }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel >= LogLevel.Error)
            {
                ErrorCount++;
            }
        }
    }
}
