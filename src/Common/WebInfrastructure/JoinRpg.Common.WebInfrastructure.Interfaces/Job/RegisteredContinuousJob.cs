namespace JoinRpg.Common.WebInfrastructure.Job;

/// <summary>
/// Маркер зарегистрированной бесконечной джобы — чтобы хост знал полный список джоб.
/// </summary>
public record class RegisteredContinuousJob(Type JobType);
