namespace JoinRpg.Common.WebComponents.Test;

public class JoinPasswordInputTest
{
    /// <summary>После ошибки валидации форма рендерится заново — введённый пароль не должен попасть в HTML.</summary>
    [Fact]
    public void Value_IsNotRenderedToMarkup()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinPasswordInput>(p => p.Add(x => x.Value, "secret"));

        var input = cut.Find("input");
        input.GetAttribute("type").ShouldBe("password");
        input.HasAttribute("value").ShouldBeFalse();
        cut.Markup.ShouldNotContain("secret");
    }

    [Fact]
    public void Change_KeepsSpaces()
    {
        using var ctx = new BunitContext();
        string? captured = null;
        var cut = ctx.Render<JoinPasswordInput>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.ValueChanged, v => captured = v));

        cut.Find("input").Change("  пароль  ");

        captured.ShouldBe("  пароль  ");
        cut.Find("input").HasAttribute("value").ShouldBeFalse();
    }

    private class LoginModel
    {
        [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Введите {0}")]
        [System.ComponentModel.DataAnnotations.Display(Name = "пароль")]
        public string Password { get; set; } = "";

        public string ConfirmPassword { get; set; } = "";
    }

    /// <summary>[Required] на свойстве — обязательность для диктора и клиентской валидации, как у JoinTextInput.</summary>
    [Fact]
    public void RequiredAttributeOnModel_ActsAsRequired()
    {
        using var ctx = new BunitContext();
        var model = new LoginModel();
        var cut = ctx.Render<JoinPasswordInput>(p => p
            .Add(x => x.Value, model.Password)
            .Add(x => x.ValueChanged, _ => { })
            .Add(x => x.ValueExpression, () => model.Password));

        var input = cut.Find("input");
        input.GetAttribute("name").ShouldBe("Password");
        input.GetAttribute("aria-required").ShouldBe("true");
        input.GetAttribute("data-val").ShouldBe("true");
        input.GetAttribute("data-val-required").ShouldBe("Введите пароль");
        cut.Find("span.field-validation-valid").GetAttribute("data-valmsg-for").ShouldBe("Password");
    }

    [Fact]
    public void NotRequired_NoValidationAttributes()
    {
        using var ctx = new BunitContext();
        var model = new LoginModel();
        var cut = ctx.Render<JoinPasswordInput>(p => p
            .Add(x => x.Value, model.ConfirmPassword)
            .Add(x => x.ValueChanged, _ => { })
            .Add(x => x.ValueExpression, () => model.ConfirmPassword));

        var input = cut.Find("input");
        input.HasAttribute("aria-required").ShouldBeFalse();
        input.HasAttribute("data-val").ShouldBeFalse();
        cut.FindAll("span.field-validation-valid").ShouldBeEmpty();
    }

    /// <summary>Под обычным EditForm (без области имён) имя для [SupplyParameterFromForm] задаётся явно.</summary>
    [Fact]
    public void ExplicitNameAndId_AreUsed()
    {
        using var ctx = new BunitContext();
        var model = new LoginModel();
        var cut = ctx.Render<JoinPasswordInput>(p => p
            .Add(x => x.Value, model.Password)
            .Add(x => x.ValueChanged, _ => { })
            .Add(x => x.ValueExpression, () => model.Password)
            .Add(x => x.Name, "Input.Password")
            .AddUnmatched("id", "Input.Password"));

        var input = cut.Find("input");
        input.GetAttribute("name").ShouldBe("Input.Password");
        input.Id.ShouldBe("Input.Password");
    }

    /// <summary>По назначению браузер решает, подставить сохранённый пароль или предложить новый.</summary>
    [Theory]
    [InlineData(PasswordPurpose.Current, "current-password")]
    [InlineData(PasswordPurpose.New, "new-password")]
    public void Purpose_SetsAutocomplete(PasswordPurpose purpose, string expected)
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinPasswordInput>(p => p
            .Add(x => x.Value, "")
            .Add(x => x.Purpose, purpose)
            .AddUnmatched("autocomplete", "off"));

        cut.Find("input").GetAttribute("autocomplete").ShouldBe(expected);
    }
}
