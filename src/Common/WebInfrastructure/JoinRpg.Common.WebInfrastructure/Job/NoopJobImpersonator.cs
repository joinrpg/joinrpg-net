namespace JoinRpg.Common.WebInfrastructure.Job;

/// <summary>
/// Имперсонация по умолчанию — ничего не делает: джобы выполняются без пользователя.
/// Хост, которому нужна имперсонация (Portal — робот-администратор), регистрирует свою реализацию
/// <see cref="IJobImpersonator"/>, и она перекрывает эту.
/// </summary>
internal class NoopJobImpersonator : IJobImpersonator
{
    public void StartAsRobot() { }

    public void Stop() { }
}
