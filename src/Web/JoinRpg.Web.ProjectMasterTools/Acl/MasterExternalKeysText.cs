using System.ComponentModel.DataAnnotations;

namespace JoinRpg.Web.ProjectMasterTools.Acl;

/// <summary>
/// Ключи мастера для внешних приложений в формах — текст, по ключу на строку.
/// </summary>
public static class MasterExternalKeysText
{
    internal const string DisplayName = "Ключи для внешних приложений";

    internal const string Description = "Если у вас на игре есть ИТ система, можете использовать это поле, "
        + "чтобы указывать здесь дополнительные права мастеров в вашей системе. Если ИТ системы нет, игнорируйте это поле. "
        + "На права в JoinRpg оно не влияет. По одному на строке, например can_change_player_spells";

    public static string Format(IEnumerable<MasterExternalKey> keys) => string.Join("\n", keys.Select(key => key.Value));

    /// <summary>Разбирает текст, уже прошедший <see cref="Validate"/>; на недопустимом ключе бросает <see cref="ArgumentException"/>.</summary>
    public static IReadOnlyCollection<MasterExternalKey> Parse(string? text)
        => [.. MasterExternalKey.SplitText(text).Select(key => (MasterExternalKey)key)];

    internal static IEnumerable<ValidationResult> Validate(string? text, string memberName)
    {
        var keys = MasterExternalKey.SplitText(text);
        if (keys.Count > MasterExternalKey.MaxKeysPerMaster)
        {
            yield return new ValidationResult(
                $"Слишком много ключей: {keys.Count}, можно не больше {MasterExternalKey.MaxKeysPerMaster}", [memberName]);
        }
        foreach (var key in keys.Where(key => !MasterExternalKey.IsWellFormed(key)))
        {
            yield return new ValidationResult(
                $"Недопустимый ключ «{key}»: разрешены латинские буквы, цифры и символы _ - . : — не больше {MasterExternalKey.MaxLength} символов",
                [memberName]);
        }
    }
}
