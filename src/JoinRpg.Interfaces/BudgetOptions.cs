using System.ComponentModel.DataAnnotations;
using JoinRpg.DomainTypes;

namespace JoinRpg.Interfaces;

public record class BudgetOptions
{
    /// <summary>Проект, в котором ведётся бюджет. Проверяется при старте хоста: <c>required</c> биндер не проверяет.</summary>
    [Required]
    public required ProjectIdentification Project { get; set; }
}
