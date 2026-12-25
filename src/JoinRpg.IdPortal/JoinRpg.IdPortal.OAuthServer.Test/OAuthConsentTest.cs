using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace JoinRpg.IdPortal.OAuthServer.Test;

public class OAuthConsentTest
{
    // Отмеченная галочка JoinCheckbox постит true и следом скрытое false, снятая — только false.
    [Theory]
    [InlineData(new[] { "true", "false" }, true)]
    [InlineData(new[] { "false" }, false)]
    [InlineData(new string[0], false)]
    public void IsProjectSelected_ReadsCheckboxPair(string[] postedValues, bool expected)
    {
        var form = new FormCollection(new Dictionary<string, StringValues>
        {
            [OAuthConsent.GetProjectFieldName(123)] = postedValues,
        });

        OAuthConsent.IsProjectSelected(form, 123).ShouldBe(expected);
        OAuthConsent.IsProjectSelected(form, 12).ShouldBeFalse();
    }
}
