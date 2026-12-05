namespace JoinRpg.Common.WebInfrastructure.Job;

/// <summary>
/// «Бесконечная» фоновая джоба: крутится всё время жизни хоста (очередь, опрос, публикация метрик).
/// Хост (<c>AddContinuousJobs</c> из JoinRpg.Common.WebInfrastructure) запускает её после старта приложения
/// на каждой реплике, без журнала запусков и без имперсонации; scope'ы джоба создаёт сама.
/// Экземпляр — синглтон, поэтому состояние между итерациями можно держать в полях.
/// </summary>
public interface IContinuousJob
{
    /// <summary>
    /// Тело джобы. Должно работать до отмены <paramref name="stoppingToken"/>; штатный return —
    /// допустимый способ завершиться раньше (например, функция выключена конфигом).
    /// Исключение не роняет хост: хост джоб его логирует, и джоба больше не запускается.
    /// </summary>
    /// <param name="stoppingToken">Отмена при остановке хоста.</param>
    Task ExecuteAsync(CancellationToken stoppingToken);
}
