using JoinRpg.Common.PrimitiveTypes;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace JoinRpg.Common.WebComponents.Test;

public class JoinUserLinkEditorTest
{
    /// <summary>
    /// Резолв включён ровно тогда, когда клиент есть в DI, поэтому обычный контекст его регистрирует.
    /// </summary>
    private static BunitContext CreateContext(FakeUserLinkResolveClient? client = null)
    {
        var ctx = CreateBareContext();
        _ = ctx.Services.AddSingleton<IUserLinkResolveClient>(client ?? new FakeUserLinkResolveClient());
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        return ctx;
    }

    private static BunitContext CreateContextWithoutResolveClient()
    {
        var ctx = CreateBareContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        return ctx;
    }

    private static BunitContext CreateBareContext()
    {
        var ctx = new BunitContext();
        _ = ctx.Services.AddSingleton<IUriLocator<UserLinkViewModel>>(new FakeUserLinkLocator());
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        return ctx;
    }

    private const string PasteModulePath = "./_content/JoinRpg.Common.WebComponents/component-interop.js";

    private static BunitJSModuleInterop SetupPasteModule(BunitContext ctx)
    {
        var module = ctx.JSInterop.SetupModule(PasteModulePath);
        module.Mode = JSRuntimeMode.Loose;
        return module;
    }

    /// <summary>Приёмник, который компонент отдал скрипту: его методы вызывает браузер при вставке.</summary>
    private static UserLinkPasteHandler PasteHandler(BunitJSModuleInterop module)
        => module.Invocations["handleListPaste"].ShouldHaveSingleItem()
            .Arguments[1].ShouldBeOfType<DotNetObjectReference<UserLinkPasteHandler>>().Value;

    /// <summary>
    /// Вставленный столбик встаёт на место строки, в которую вставляли, соседние строки целы (#6878).
    /// Строка 2 — пустая строка для новой ссылки.
    /// </summary>
    [Theory]
    [InlineData(2, new[] { "a", "b", "1", "42" })]
    [InlineData(0, new[] { "1", "42", "b" })]
    public async Task PasteList_ReplacesRow_KeepsNeighbours(int row, string[] expected)
    {
        using var ctx = CreateContext();
        var module = SetupPasteModule(ctx);
        var passed = new List<string> { "a", "b" };
        IReadOnlyList<string>? received = null;
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, passed)
            .Add(x => x.ValuesChanged, v => received = v));

        await PasteHandler(module).PasteRows(row, ["1", "42"]);

        received.ShouldBe(expected);
        passed.ShouldBe(["a", "b"]);
        cut.FindAll("input[type=text]").Select(i => i.GetAttribute("value") ?? "").ShouldBe([.. expected, ""]);
    }

    /// <summary>
    /// Островом в MVC-форме (без ValuesChanged) новый список снаружи не придёт: компонент сам хранит вставленное
    /// и проверяет каждую строку.
    /// </summary>
    [Fact]
    public async Task PasteList_WithoutValuesChanged_ResolvesEveryRow()
    {
        using var ctx = CreateContext(new FakeUserLinkResolveClient { Users = { ["1"] = (1, "Вася"), ["42"] = (42, "Петя") } });
        var module = SetupPasteModule(ctx);
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, [])
            .Add(x => x.Name, "field_1"));

        await PasteHandler(module).PasteRows(0, ["1", "кто-то", "42"]);

        cut.WaitForAssertion(() => cut.Find("input[type=hidden]").GetAttribute("value").ShouldBe("1,42"));
        cut.FindAll(".join-user-link-editor__status").Count.ShouldBe(3);
    }

    /// <summary>
    /// Пока проверка не дошла до строки, её id не уходит с формой — это должно быть видно. Ответа скрипту
    /// проверка не задерживает: после него он ставит фокус.
    /// </summary>
    [Fact]
    public async Task PasteList_MarksRowsAwaitingCheck()
    {
        var gate = new TaskCompletionSource();
        using var ctx = CreateContext(new FakeUserLinkResolveClient { Users = { ["1"] = (1, "Вася"), ["42"] = (42, "Петя") }, Gate = gate.Task });
        var module = SetupPasteModule(ctx);
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, [])
            .Add(x => x.Name, "field_1"));

        await PasteHandler(module).PasteRows(0, ["1", "42"]);

        cut.FindAll(".join-user-link-editor__status").Select(s => s.TextContent.Trim()).ShouldBe(["Проверяем…", "Проверяем…"]);

        gate.SetResult();

        cut.WaitForAssertion(() => cut.Find("input[type=hidden]").GetAttribute("value").ShouldBe("1,42"));
        cut.Markup.ShouldNotContain("Проверяем…");
    }

    /// <summary>
    /// Родитель с <c>@bind-Values</c> возвращает список обратно, и его проверяют два прохода сразу. Запросы всё равно
    /// идут по одному: в Blazor Server клиент может работать на общем DbContext, а тот параллельных запросов не терпит.
    /// </summary>
    [Fact]
    public async Task PasteList_WithBoundParent_ResolvesOneAtATime()
    {
        var client = new FakeUserLinkResolveClient { Delay = TimeSpan.FromMilliseconds(10) };
        using var ctx = CreateContext(client);
        var module = SetupPasteModule(ctx);
        IRenderedComponent<JoinUserLinkEditor> cut = null!;
        cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, [])
            .Add(x => x.ValuesChanged, v => cut.Render(p => p.Add(x => x.Values, [.. v]))));

        await PasteHandler(module).PasteRows(0, ["1", "2", "3", "4"]);

        cut.WaitForAssertion(() => cut.FindAll("[role=alert]").Count.ShouldBe(4));
        client.CallCount.ShouldBe(4);
        client.MaxConcurrentCalls.ShouldBe(1);
    }

    /// <summary>О вставке узнаёт форма, как и об обычном вводе.</summary>
    [Fact]
    public async Task PasteList_NotifiesEditContext()
    {
        using var ctx = CreateContext();
        var module = SetupPasteModule(ctx);
        var model = new ScopeModel();
        var editContext = new EditContext(model);
        var changed = new List<string>();
        editContext.OnFieldChanged += (_, args) => changed.Add(args.FieldIdentifier.FieldName);
        _ = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "Merge")
            .Add(x => x.EditContext, editContext)
            .AddChildContent<JoinUserLinkEditor>(f => f
                .Add(x => x.Multiple, true)
                .Add(x => x.Values, model.Links)
                .Add(x => x.ValuesChanged, v => model.Links = v)
                .Add(x => x.ValuesExpression, () => model.Links)));

        await PasteHandler(module).PasteRows(0, ["1", "42"]);

        model.Links.ShouldBe(["1", "42"]);
        changed.ShouldBe([nameof(ScopeModel.Links)]);
    }

    /// <summary>Слишком длинная вставка значений не меняет, а сообщение висит до следующей правки.</summary>
    [Fact]
    public async Task PasteRejected_ShowsErrorUntilNextEdit()
    {
        using var ctx = CreateContextWithoutResolveClient();
        var module = SetupPasteModule(ctx);
        IReadOnlyList<string> values = ["a"];
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, values)
            .Add(x => x.ValuesChanged, v => values = v));

        await PasteHandler(module).RejectPaste();

        cut.Find("[role=alert]").TextContent.ShouldContain("Слишком длинный список");
        values.ShouldBe(["a"]);

        cut.FindAll("input[type=text]")[1].Input("b");

        cut.FindAll("[role=alert]").ShouldBeEmpty();
    }

    /// <summary>Одиночному полю и неактивному до загрузки WebAssembly острову перехват вставки не нужен.</summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void PasteHandler_NotAttached_WhenSingleOrNotInteractive(bool multiple, bool interactive)
    {
        using var ctx = CreateContext();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: interactive));
        _ = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, multiple)
            .Add(x => x.Values, ["123"]));

        ctx.JSInterop.Invocations.ShouldBeEmpty();
    }

    /// <summary>Скрипт не подключился — ссылки по-прежнему можно вводить по одной.</summary>
    [Fact]
    public void PasteScriptFailure_DoesNotBreakEditor()
    {
        using var ctx = CreateContext();
        _ = SetupPasteModule(ctx).SetupVoid("handleListPaste", _ => true).SetException(new JSException("сбой"));
        IReadOnlyList<string> values = [];
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, values)
            .Add(x => x.ValuesChanged, v => values = v));

        cut.Find("input[type=text]").Input("a");

        values.ShouldBe(["a"]);
    }

    [Fact]
    public void SingleMode_RendersExactlyOneRow_AndNoRemoveButton()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, false)
            .Add(x => x.Values, ["123"]));

        cut.FindAll("input").Count.ShouldBe(1);
        cut.FindAll("button").Count.ShouldBe(0);
    }

    [Fact]
    public void MultipleMode_EmptyValues_RendersOneEmptyRow()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, []));

        cut.FindAll("input").Count.ShouldBe(1);
        cut.FindAll("button").Count.ShouldBe(0);
    }

    [Fact]
    public void MultipleMode_FillingLastRow_AddsNewEmptyRow()
    {
        using var ctx = CreateContext();
        IReadOnlyList<string> captured = ["a"];
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, captured)
            .Add(x => x.ValuesChanged, v => captured = v));

        cut.FindAll("input").Count.ShouldBe(2);

        cut.FindAll("input")[1].Input("b");

        captured.ShouldBe(["a", "b"]);
        cut.FindAll("input").Count.ShouldBe(3);
        cut.FindAll("button").Count.ShouldBe(2);
    }

    [Fact]
    public void MultipleMode_ClearingLastRealRow_CollapsesToVirtualEmptyRow()
    {
        using var ctx = CreateContext();
        IReadOnlyList<string> captured = ["a", "b"];
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, captured)
            .Add(x => x.ValuesChanged, v => captured = v));

        cut.FindAll("input")[1].Input("");

        captured.ShouldBe(["a"]);
        cut.FindAll("input").Count.ShouldBe(2);
    }

    [Fact]
    public void MultipleMode_RemovingRow_DoesNotLeaveStaleValueInReusedRow()
    {
        using var ctx = CreateContext();
        IReadOnlyList<string> captured = ["a", "b"];
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, captured)
            .Add(x => x.ValuesChanged, v => captured = v));

        cut.FindAll("button")[1].Click();

        captured.ShouldBe(["a"]);
        cut.FindAll("input").Count.ShouldBe(2);
        cut.Markup.ShouldNotContain("value=\"b\"");
    }

    [Fact]
    public void MultipleMode_TypingWithoutBlur_AddsNewEmptyRowImmediately()
    {
        using var ctx = CreateContext();
        IReadOnlyList<string> captured = ["a"];
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, captured)
            .Add(x => x.ValuesChanged, v => captured = v));

        cut.FindAll("input")[1].Input("b");

        cut.FindAll("input").Count.ShouldBe(3);
    }

    [Fact]
    public void MultipleMode_RemoveButton_RemovesRowFromMiddle()
    {
        using var ctx = CreateContext();
        IReadOnlyList<string> captured = ["a", "b", "c"];
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, captured)
            .Add(x => x.ValuesChanged, v => captured = v));

        cut.FindAll("button")[0].Click();

        captured.ShouldBe(["b", "c"]);
        cut.FindAll("input").Count.ShouldBe(3);
        cut.FindAll("button").Count.ShouldBe(2);
    }

    /// <summary>
    /// Строки редактора идут по индексу: после удаления на место убранной строки встаёт следующая
    /// со своей кнопкой «Удалить ссылку». Её тоже должно быть можно нажать сразу.
    /// </summary>
    [Fact]
    public void MultipleMode_RemoveButton_WorksAgainForRowInSamePosition()
    {
        using var ctx = CreateContext();
        IReadOnlyList<string> captured = ["a", "b", "c"];
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, captured)
            .Add(x => x.ValuesChanged, v => captured = v));

        cut.FindAll("button")[0].Click();
        cut.FindAll("button")[0].Click();

        captured.ShouldBe(["c"]);
    }

    /// <summary>
    /// Без <c>Name</c> скрытого инпута нет: компонент живёт и внутри Blazor-форм, где значение
    /// уезжает через биндинг, а лишний именованный инпут только мешал бы.
    /// </summary>
    [Fact]
    public void WithoutName_NoHiddenInput()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Values, ["123"]));

        cut.FindAll("input[type=hidden]").Count.ShouldBe(0);
    }

    /// <summary>
    /// Главное требование встраивания в MVC-форму: id уезжает скрытым инпутом с именем поля.
    /// </summary>
    [Fact]
    public void WithName_HiddenInputCarriesResolvedId()
    {
        using var ctx = CreateContext(new FakeUserLinkResolveClient { Users = { ["vk.com/id456"] = (456, "Вася Пупкин") } });
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Values, ["vk.com/id456"])
            .Add(x => x.Name, "field_1"));

        var hidden = cut.Find("input[type=hidden]");
        hidden.GetAttribute("name").ShouldBe("field_1");
        hidden.GetAttribute("value").ShouldBe("456");
    }

    /// <summary>
    /// Неразрезолвленное значение в форму не уезжает — иначе в базу попал бы мусор вместо id.
    /// </summary>
    [Fact]
    public void UnresolvedValue_DoesNotGoToHiddenInput_AndShowsError()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Values, ["кто-то"])
            .Add(x => x.Name, "field_1"));

        cut.Find("input[type=hidden]").GetAttribute("value").ShouldBe("");
        cut.Markup.ShouldContain("не найден");
    }

    /// <summary>
    /// Причина отказа сервера (неверный формат, пользователь не найден) показывается как есть.
    /// </summary>
    [Fact]
    public void ServerRefusal_ShowsServerText()
    {
        using var ctx = CreateContext(new FakeUserLinkResolveClient { Failure = new ServerProblemException("Неверный формат ссылки на пользователя") });
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Values, ["vk.com/"]));

        cut.Find(".join-user-link-editor__status").TextContent.Trim().ShouldBe("Неверный формат ссылки на пользователя");
    }

    /// <summary>
    /// При пререндере работает серверная реализация клиента — она отказывает через FormatException.
    /// </summary>
    [Fact]
    public void ServerSideImplementationRefusal_ShowsItsText()
    {
        using var ctx = CreateContext(new FakeUserLinkResolveClient { Failure = new FormatException("Пользователь 123 не найден.") });
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Values, ["123"]));

        cut.Markup.ShouldContain("Пользователь 123 не найден.");
    }

    /// <summary>
    /// Сбой (5xx, обрыв сети) — не «пользователь не найден»: показываем общий текст, а не английское
    /// сообщение исключения.
    /// </summary>
    [Fact]
    public void UnexpectedFailure_ShowsGenericText_NotExceptionMessage()
    {
        using var ctx = CreateContext(new FakeUserLinkResolveClient
        {
            Failure = new HttpRequestException("Response status code does not indicate success: 502 (Bad Gateway)."),
        });
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Values, ["123"])
            .Add(x => x.Name, "field_1"));

        cut.Markup.ShouldContain("Не удалось проверить пользователя");
        cut.Markup.ShouldNotContain("Bad Gateway");
        cut.Markup.ShouldNotContain("не найден");
        cut.Find("input[type=hidden]").GetAttribute("value").ShouldBe("");
    }

    /// <summary>
    /// Сбой не запоминается: после повторного ввода той же строки её проверяют снова.
    /// </summary>
    [Fact]
    public void TransientFailure_IsRetriedOnNextInput()
    {
        var client = new FakeUserLinkResolveClient
        {
            Users = { ["123"] = (123, "Вася Пупкин") },
            Failure = new HttpRequestException("Response status code does not indicate success: 502 (Bad Gateway)."),
            FailOnce = true,
        };
        using var ctx = CreateContext(client);
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Values, [])
            .Add(x => x.Name, "field_1"));

        cut.Find("input[type=text]").Change("123");
        cut.Markup.ShouldContain("Не удалось проверить пользователя");

        cut.Find("input[type=text]").Change("123");

        cut.Markup.ShouldContain("Вася Пупкин");
        cut.Find("input[type=hidden]").GetAttribute("value").ShouldBe("123");
        client.CallCount.ShouldBe(2);
    }

    /// <summary>
    /// Отказ, в отличие от сбоя, запоминается: та же строка повторно не проверяется.
    /// </summary>
    [Fact]
    public void Refusal_IsNotRequestedAgain()
    {
        var client = new FakeUserLinkResolveClient();
        using var ctx = CreateContext(client);
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Values, []));

        cut.Find("input[type=text]").Change("кто-то");
        cut.Find("input[type=text]").Change("кто-то");

        client.CallCount.ShouldBe(1);
    }

    /// <summary>
    /// Наследники FormatException (UriFormatException и т. п.) несут английский текст — это сбой, а не отказ.
    /// </summary>
    [Fact]
    public void FormatExceptionSubclass_ShowsGenericText()
    {
        using var ctx = CreateContext(new FakeUserLinkResolveClient { Failure = new UriFormatException("Invalid URI: The format of the URI could not be determined.") });
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Values, ["123"]));

        cut.Markup.ShouldContain("Не удалось проверить пользователя");
        cut.Markup.ShouldNotContain("Invalid URI");
    }

    /// <summary>
    /// После ввода строки мастер видит, кого он вписал, а не голый id.
    /// </summary>
    [Fact]
    public void TypingLink_ShowsResolvedUserName()
    {
        using var ctx = CreateContext(new FakeUserLinkResolveClient { Users = { ["123"] = (123, "Вася Пупкин") } });
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Values, [])
            .Add(x => x.Name, "field_1"));

        cut.Find("input[type=text]").Change("123");

        cut.Markup.ShouldContain("Вася Пупкин");
        cut.Find("input[type=hidden]").GetAttribute("value").ShouldBe("123");
    }

    /// <summary>
    /// Сохранённое значение — это id; при загрузке страницы он должен показываться именем.
    /// Имя приходит готовым из модели страницы, лишнего запроса за ним нет.
    /// </summary>
    [Fact]
    public void InitialUsers_ShownWithoutResolveCall()
    {
        var client = new FakeUserLinkResolveClient();
        using var ctx = CreateContext(client);
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Values, ["123"])
            .Add(x => x.Name, "field_1")
            .Add(x => x.InitialUsers, [new UserLinkViewModel(new UserIdentification(123), "Вася Пупкин", ViewMode.Show)]));

        cut.Markup.ShouldContain("Вася Пупкин");
        cut.Find("input[type=hidden]").GetAttribute("value").ShouldBe("123");
        client.CallCount.ShouldBe(0);
    }

    /// <summary>
    /// Контракт компонента: без зарегистрированного клиента резолва он остаётся обычным вводом
    /// строк и ничего не роняет — так его использует форма приглашения игрока.
    /// </summary>
    [Fact]
    public void WithoutResolveClient_WorksAsPlainInput()
    {
        using var ctx = CreateContextWithoutResolveClient();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Values, ["123"]));

        cut.FindAll("input[type=text]")[0].Change("456");

        cut.FindAll("input[type=text]").Count.ShouldBe(1);
        cut.Markup.ShouldNotContain("join-user-link-editor__status");
    }

    public static TheoryData<string> Edits => ["add", "edit", "clear-last", "remove"];

    /// <summary>
    /// Переданный список компонент не трогает (стандарт 13, #6537): иначе родитель видит правку
    /// ещё до колбэка и не может сравнить «было» и «стало» — так InvitePlayer не замечал второго игрока.
    /// </summary>
    [Theory]
    [MemberData(nameof(Edits))]
    public void Editing_DoesNotMutatePassedList(string edit)
    {
        using var ctx = CreateContext();
        var passed = new List<string> { "a", "b" };
        IReadOnlyList<string>? received = null;
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, passed)
            .Add(x => x.ValuesChanged, v => received = v));

        IReadOnlyList<string> expected;
        switch (edit)
        {
            case "add":
                cut.FindAll("input[type=text]")[2].Input("c");
                expected = ["a", "b", "c"];
                break;
            case "edit":
                cut.FindAll("input[type=text]")[0].Input("x");
                expected = ["x", "b"];
                break;
            case "clear-last":
                cut.FindAll("input[type=text]")[1].Input("");
                expected = ["a"];
                break;
            default:
                cut.FindAll("button")[0].Click();
                expected = ["b"];
                break;
        }

        passed.ShouldBe(["a", "b"]);
        _ = received.ShouldNotBeNull();
        received.ShouldNotBeSameAs(passed);
        received.ShouldBe(expected);
    }

    /// <summary>
    /// Островом в MVC-форме компонент рендерят без ValuesChanged: правки он держит у себя, иначе
    /// введённая строка пропала бы, а новая пустая строка не появилась.
    /// </summary>
    [Fact]
    public void WithoutValuesChanged_KeepsEditsItself()
    {
        using var ctx = CreateContext(new FakeUserLinkResolveClient { Users = { ["456"] = (456, "Вася Пупкин") } });
        var passed = new List<string> { "a" };
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, passed)
            .Add(x => x.Name, "field_1"));

        cut.FindAll("input[type=text]")[1].Input("456");
        // Родитель перерисовался и передал тот же список — правки не затираются
        cut.Render(p => p.Add(x => x.Values, passed));

        cut.FindAll("input[type=text]").Count.ShouldBe(3);
        cut.FindAll("input[type=text]")[1].GetAttribute("value").ShouldBe("456");
        cut.Find("input[type=hidden]").GetAttribute("value").ShouldBe("456");
        passed.ShouldBe(["a"]);
    }

    /// <summary>Значение, поменянное снаружи, отражается в строках (стандарт 12).</summary>
    [Fact]
    public void ValuesChangedOutside_AreShown()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Values, ["a"]));

        cut.Render(p => p.Add(x => x.Values, ["b"]));

        cut.Find("input[type=text]").GetAttribute("value").ShouldBe("b");
    }

    private sealed class ScopeModel
    {
        public IReadOnlyList<string> Links { get; set; } = [];
    }

    /// <summary>Без Name скрытый инпут получает имя из ValuesExpression с префиксом формы (стандарт 14).</summary>
    [Fact]
    public void HiddenInputName_FromValuesExpression_WithNameScope()
    {
        using var ctx = CreateContext();
        var model = new ScopeModel();
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "Merge")
            .Add(x => x.EditContext, new EditContext(model))
            .AddChildContent<JoinUserLinkEditor>(f => f
                .Add(x => x.Values, model.Links)
                .Add(x => x.ValuesChanged, _ => { })
                .Add(x => x.ValuesExpression, () => model.Links)));

        cut.Find("input[type=hidden]").GetAttribute("name").ShouldBe("Merge.Links");
    }

    /// <summary>Явный Name побеждает над именем из выражения.</summary>
    [Fact]
    public void HiddenInputName_ExplicitNameWins()
    {
        using var ctx = CreateContext();
        var model = new ScopeModel();
        var cut = ctx.Render<JoinEditForm>(p => p
            .Add(x => x.FormName, "Merge")
            .Add(x => x.EditContext, new EditContext(model))
            .AddChildContent<JoinUserLinkEditor>(f => f
                .Add(x => x.Values, model.Links)
                .Add(x => x.ValuesChanged, _ => { })
                .Add(x => x.ValuesExpression, () => model.Links)
                .Add(x => x.Name, "field_1")));

        cut.Find("input[type=hidden]").GetAttribute("name").ShouldBe("field_1");
    }

    /// <summary>Disabled блокирует строки и кнопки удаления; скрытый инпут, как нативный disabled, не постится.</summary>
    [Fact]
    public void Disabled_BlocksRowsAndHiddenInput()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, ["123"])
            .Add(x => x.Name, "field_1")
            .Add(x => x.Disabled, true));

        cut.Find("fieldset").HasAttribute("disabled").ShouldBeTrue();
        cut.FindAll("button").Count.ShouldBe(1);
        cut.Find("fieldset").Contains(cut.Find("button")).ShouldBeTrue();
        cut.Find("input[type=hidden]").HasAttribute("disabled").ShouldBeTrue();
    }

    /// <summary>ReadOnly: строки только для чтения, ни пустой строки для новой ссылки, ни кнопок удаления; значение постится.</summary>
    [Fact]
    public void ReadOnly_RowsAreReadOnly_NoAddOrRemove()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, ["123", "456"])
            .Add(x => x.Name, "field_1")
            .Add(x => x.ReadOnly, true));

        var rows = cut.FindAll("input[type=text]");
        rows.Count.ShouldBe(2);
        rows.ShouldAllBe(r => r.HasAttribute("readonly"));
        cut.FindAll("button").Count.ShouldBe(0);
        cut.Find("fieldset").HasAttribute("disabled").ShouldBeFalse();
        cut.Find("input[type=hidden]").HasAttribute("disabled").ShouldBeFalse();
    }

    /// <summary>
    /// До загрузки WebAssembly строки неактивны (стандарт 19): введённое в пререндеренное поле
    /// потерялось бы при перерисовке острова. Сохранённое значение при этом уходит с формой.
    /// </summary>
    [Fact]
    public void NotInteractive_RowsDisabled_HiddenInputStillPosted()
    {
        using var ctx = CreateContextWithoutResolveClient();
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: false));
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, ["123"])
            .Add(x => x.Name, "field_1")
            .Add(x => x.InitialUsers, [new UserLinkViewModel(new UserIdentification(123), "Вася Пупкин", ViewMode.Show)]));

        cut.Find("fieldset").HasAttribute("disabled").ShouldBeTrue();
        cut.FindAll("input[type=text]").ShouldAllBe(i => cut.Find("fieldset").Contains(i));
        var hidden = cut.Find("input[type=hidden]");
        hidden.HasAttribute("disabled").ShouldBeFalse();
        hidden.GetAttribute("value").ShouldBe("123");
    }

    /// <summary>Кнопка удаления из одной иконки читается диктором (стандарт 22).</summary>
    [Fact]
    public void RemoveButton_HasAriaLabel()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, ["123"]));

        cut.Find("button").GetAttribute("aria-label").ShouldBe("Удалить ссылку");
    }

    /// <summary>Результат проверки объявляется диктором: найденный — статус, отказ — ошибка (стандарт 22).</summary>
    [Fact]
    public void ResolveResult_HasLiveRole()
    {
        using var ctx = CreateContext(new FakeUserLinkResolveClient { Users = { ["123"] = (123, "Вася Пупкин") } });
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Multiple, true)
            .Add(x => x.Values, ["123", "кто-то"]));

        var statuses = cut.FindAll(".join-user-link-editor__status");
        statuses.Count.ShouldBe(2);
        statuses[0].GetAttribute("role").ShouldBe("status");
        statuses[1].GetAttribute("role").ShouldBe("alert");
    }

    /// <summary>Плейсхолдер переопределяется (стандарт 23).</summary>
    [Fact]
    public void Placeholder_CanBeOverridden()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Values, [])
            .Add(x => x.Placeholder, "Ссылка на игрока"));

        cut.Find("input[type=text]").GetAttribute("placeholder").ShouldBe("Ссылка на игрока");
    }

    /// <summary>Прочие атрибуты — на корень, переданный class дописывается к собственному (стандарт 7).</summary>
    [Fact]
    public void AdditionalAttributes_GoToRoot_ClassIsMerged()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<JoinUserLinkEditor>(p => p
            .Add(x => x.Values, [])
            .AddUnmatched("class", "extra")
            .AddUnmatched("data-test", "1"));

        var root = cut.Find("div[data-test='1']");
        root.ClassList.ShouldContain("join-user-link-editor");
        root.ClassList.ShouldContain("extra");
    }

    private sealed class FakeUserLinkResolveClient : IUserLinkResolveClient
    {
        public Dictionary<string, (int UserId, string Name)> Users { get; } = [];

        public int CallCount { get; private set; }

        public Exception? Failure { get; init; }

        /// <summary>Бросить <see cref="Failure"/> только на первом вызове.</summary>
        public bool FailOnce { get; init; }

        /// <summary>Ответ клиента задерживается до завершения этой задачи.</summary>
        public Task Gate { get; init; } = Task.CompletedTask;

        /// <summary>Задержка каждого ответа.</summary>
        public TimeSpan Delay { get; init; }

        public int MaxConcurrentCalls { get; private set; }

        private int concurrentCalls;

        public async Task<UserLinkViewModel> ResolveUserLink(string userLink)
        {
            CallCount++;
            MaxConcurrentCalls = Math.Max(MaxConcurrentCalls, ++concurrentCalls);
            try
            {
                await Gate;
                if (Delay > TimeSpan.Zero)
                {
                    await Task.Delay(Delay);
                }
            }
            finally
            {
                concurrentCalls--;
            }
            if (Failure is not null && !(FailOnce && CallCount > 1))
            {
                throw Failure;
            }
            return Users.TryGetValue(userLink, out var user)
                ? new UserLinkViewModel(new UserIdentification(user.UserId), user.Name, ViewMode.Show)
                : throw new ServerProblemException($"Пользователь «{userLink}» не найден.");
        }
    }

    private sealed class FakeUserLinkLocator : IUriLocator<UserLinkViewModel>
    {
        public Uri GetUri(UserLinkViewModel target) => new($"https://example.com/user/{target.UserId?.Value}");
    }
}
