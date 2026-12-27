using System.Reflection;
using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace JoinRpg.Common.PrimitiveTypes.SourceGenerator.Test;

/// <summary>
/// Строгий разбор: в отличие от <c>TryParse</c>, принимается только каноническая строка своего типа.
/// </summary>
public class TypedEntityIdExactParsingTests
{
    private const string Source = """
        using JoinRpg.Common.PrimitiveTypes;

        namespace TestNs;

        [TypedEntityId(ShortName = "Project")]
        public partial record ProjectIdentification(int Value);

        [TypedEntityId(AllowNonPositive = true)]
        public partial record ChatIdentification(long Value);

        [TypedEntityId]
        public partial record PostIdentification(long Value);

        [TypedEntityId]
        public partial record ClaimIdentification(ProjectIdentification ProjectId, int ClaimId);

        [TypedEntityId]
        public partial record CharacterIdentification(ProjectIdentification ProjectId, int CharacterId);

        [TypedEntityId]
        public partial record CommentIdentification(ClaimIdentification ClaimId, int CommentId);

        [TypedEntityId]
        public partial record VersionIdentification(CommentIdentification CommentId, int Version);

        /// <summary>Вызов через интерфейс — так им пользуется обобщённый код.</summary>
        public static class Exact
        {
            public static string? Parse<T>(string value) where T : class, ITypedEntityId<T>
                => T.TryParseExact(value, out var result) ? result.ToString() : null;

            public static string Pattern<T>() where T : class, ITypedEntityId<T> => T.ExactPattern;
        }
        """;

    private static readonly Assembly Generated = Generate();

    private static Assembly Generate()
    {
        var result = GeneratorTestHelper.RunGenerator(Source);
        result.Errors.ShouldBeEmpty();
        return GeneratorTestHelper.EmitAndLoad(result.OutputCompilation);
    }

    private static object? Invoke(string method, string type, params object[] args)
        => Generated.GetType("TestNs.Exact")!
            .GetMethod(method)!
            .MakeGenericMethod(Generated.GetType($"TestNs.{type}Identification")!)
            .Invoke(null, args);

    [Theory]
    [InlineData("Project", "Project(1)")]
    [InlineData("Post", "PostId(5000000000)")]
    [InlineData("Chat", "ChatId(-100)")]
    [InlineData("Chat", "ChatId(0)")]
    [InlineData("Claim", "ClaimId(1-2)")]
    [InlineData("Comment", "CommentId(1-2-3)")]
    // Последнее число составного id бывает нулём (версии) и отрицательным (группы проживающих).
    [InlineData("Version", "VersionId(1-2-3-0)")]
    [InlineData("Claim", "ClaimId(1--2)")]
    public void CanonicalString_IsAcceptedAndMatchesPattern(string type, string value)
    {
        Invoke("Parse", type, value).ShouldBe(value);
        Regex.IsMatch(value, (string)Invoke("Pattern", type)!).ShouldBeTrue();
    }

    [Theory]
    [InlineData("Claim", "1-2")]
    [InlineData("Claim", "2")]
    [InlineData("Claim", "(1-2)")]
    [InlineData("Claim", "Claim(1-2)")]
    [InlineData("Claim", "ClaimIdentification(1-2)")]
    [InlineData("Claim", "claimid(1-2)")]
    [InlineData("Claim", "ClaimId(1,2)")]
    [InlineData("Claim", "ClaimId(1 - 2)")]
    [InlineData("Claim", " ClaimId(1-2)")]
    [InlineData("Claim", "ClaimId(1-2) ")]
    [InlineData("Claim", "ClaimId(1-2")]
    [InlineData("Claim", "ClaimId(1-2-3)")]
    [InlineData("Claim", "CharacterId(1-2)")]
    [InlineData("Character", "ClaimId(1-2)")]
    [InlineData("Claim", "")]
    [InlineData("Project", "1")]
    [InlineData("Project", "ProjectIdentification(1)")]
    [InlineData("Project", "Project(0)")]
    [InlineData("Project", "Project(-1)")]
    [InlineData("Post", "PostId(0)")]
    public void OtherString_IsRejectedByParserAndPattern(string type, string value)
    {
        Invoke("Parse", type, value).ShouldBeNull();
        Regex.IsMatch(value, (string)Invoke("Pattern", type)!).ShouldBeFalse();
    }

    /// <summary>Под шаблон такие строки подходят, поэтому он не заменяет разбор.</summary>
    [Theory]
    [InlineData("ClaimId(1-02)")]
    [InlineData("ClaimId(1-99999999999)")]
    public void NonCanonicalNumber_IsRejectedByParserOnly(string value)
    {
        Invoke("Parse", "Claim", value).ShouldBeNull();
        Regex.IsMatch(value, (string)Invoke("Pattern", "Claim")!).ShouldBeTrue();
    }

    [Fact]
    public void LooseParsing_IsNotAffected()
    {
        var type = Generated.GetType("TestNs.ClaimIdentification")!;
        var parse = type.GetMethod("Parse", [typeof(string), typeof(IFormatProvider)])!;

        parse.Invoke(null, ["1-2", null])!.ToString().ShouldBe("ClaimId(1-2)");
        parse.Invoke(null, ["Claim(1-2)", null])!.ToString().ShouldBe("ClaimId(1-2)");
    }
}
