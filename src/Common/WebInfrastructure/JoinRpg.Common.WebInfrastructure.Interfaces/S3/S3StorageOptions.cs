namespace JoinRpg.Common.WebInfrastructure.S3;

/// <summary>
/// Настройки S3-совместимого хранилища.
/// </summary>
public class S3StorageOptions
{
    /// <summary>
    /// Адрес S3-совместимого API (передаётся клиенту как <c>ServiceURL</c>).
    /// </summary>
    public string? Endpoint { get; set; }

    /// <summary>
    /// Ключ доступа к бакету.
    /// </summary>
    public string? AccessKey { get; set; }

    /// <summary>
    /// Секретный ключ доступа к бакету.
    /// </summary>
    public string? SecretKey { get; set; }

    /// <summary>
    /// Имя бакета.
    /// </summary>
    public string? BucketName { get; set; }

    /// <summary>
    /// Публичный адрес объектов бакета (например, https://avatars.joinrpg.ru).
    /// Если не задан, адрес строится как {Endpoint}/{BucketName}.
    /// </summary>
    public string? PublicBaseUrl { get; set; }

    /// <summary>
    /// Рубильник: <c>false</c> делает <see cref="Configured"/> ложным, хранилище считается не настроенным.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Заполнены адрес, ключи и имя бакета, и хранилище <see cref="Enabled"/>. Проверяется health check S3.
    /// </summary>
    public bool Configured => !string.IsNullOrEmpty(Endpoint) && !string.IsNullOrEmpty(AccessKey) && !string.IsNullOrEmpty(SecretKey)
        && !string.IsNullOrWhiteSpace(BucketName) && Enabled;
}
