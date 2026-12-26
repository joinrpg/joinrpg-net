namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>Ссылка на аватарку пользователя с рекомендуемым размером для показа.</summary>
/// <param name="Uri">Абсолютная ссылка на изображение аватарки.</param>
/// <param name="Size">Рекомендуемый размер аватарки в пикселях, по умолчанию 64.</param>
public record AvatarInfo(Uri Uri, int Size = 64)
{
    /// <summary>Создаёт аватарку из строки ссылки; возвращает <c>null</c>, если ссылки нет (<paramref name="uri"/> равен <c>null</c>).</summary>
    /// <exception cref="UriFormatException">Строка не является корректным URI.</exception>
    public static AvatarInfo? FromOptional(string? uri, int size = 64) => uri is null ? null : new AvatarInfo(new Uri(uri), size);
}
