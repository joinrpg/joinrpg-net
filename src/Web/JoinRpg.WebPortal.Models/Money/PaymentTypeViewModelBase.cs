namespace JoinRpg.Web.Models;

public abstract class PaymentTypeViewModelBase(string name)
{
    public int ProjectId { get; set; }
    [Display(Name = "Название метода оплаты"), Required]
    public string Name { get; set; } = name;
}
