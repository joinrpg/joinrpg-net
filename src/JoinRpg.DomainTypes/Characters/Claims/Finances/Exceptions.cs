using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.DomainTypes.Characters.Claims.Finances;

/// <summary>
/// Операцию с деньгами по заявке выполнить нельзя.
/// </summary>
public class PaymentException(ProjectIdentification projectId, string message) : JoinRpgProjectException(projectId, message);

public class OnlinePaymentsNotAvailableException(ProjectIdentification projectId, ProjectName projectName)
    : PaymentException(projectId, $"Online payments are not available for project {projectName.Value}");

public class PaymentMethodNotAllowedForRecurrentPaymentsException(ProjectIdentification projectId, ProjectName projectName, object paymentMethod)
    : PaymentException(projectId, $"It is not possible to use payment method {paymentMethod} to start recurrent payments for project {projectName.Value}");
