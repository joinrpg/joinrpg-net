using System.Text.Json.Serialization;
using JoinRpg.DomainTypes.Interfaces;

namespace JoinRpg.DomainTypes.Finances;

[method: JsonConstructor]
[TypedEntityId]
public partial record BudgetCategoryIdentification(
    ProjectIdentification ProjectId,
    int BudgetCategoryId) : IProjectEntityId
{
}
