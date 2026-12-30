using JoinRpg.Helpers;

namespace JoinRpg.DomainTypes.ProjectMetadata.Payments;

/// <summary>
/// Льготный взнос в проекте выключен.
/// </summary>
public class PreferentialFeeNotEnabledException() : JoinRpgBaseException("Preferential fee not enabled");
