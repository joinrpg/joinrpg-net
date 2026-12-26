using System.Text.Json.Serialization;

namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>ФИО пользователя; все части необязательны.</summary>
/// <param name="PrefferedName">Предпочтительное имя (ник).</param>
/// <param name="BornName">Имя.</param>
/// <param name="SurName">Фамилия.</param>
/// <param name="FatherName">Отчество.</param>
[method: JsonConstructor]
public record UserFullName(PrefferedName? PrefferedName, BornName? BornName, SurName? SurName, FatherName? FatherName)
{
    /// <summary>Полное ФИО в порядке «Имя Отчество Фамилия» из заданных частей; <c>null</c>, если имя, фамилия и отчество не заданы. Предпочтительное имя не учитывается.</summary>
    public string? FullName
    {
        get
        {
            if (BornName is null && SurName is null && FatherName is null)
            {
                return null;
            }
            return string.Join(" ",
                new string?[] { BornName?.Value, FatherName?.Value, SurName?.Value }
                .Where(x => x != null));
        }
    }
}

/// <summary>Имя пользователя.</summary>
/// <param name="Value">Значение имени.</param>
[TypedStringValue]
public partial record BornName(string Value);

/// <summary>Фамилия пользователя.</summary>
/// <param name="Value">Значение фамилии.</param>
[TypedStringValue]
public partial record SurName(string Value);

/// <summary>Отчество пользователя.</summary>
/// <param name="Value">Значение отчества.</param>
[TypedStringValue]
public partial record FatherName(string Value);

/// <summary>Предпочтительное имя (ник) пользователя.</summary>
/// <param name="Value">Значение ника.</param>
[TypedStringValue]
public partial record PrefferedName(string Value);
