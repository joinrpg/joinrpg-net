namespace JoinRpg.Web.Models;

public class FinanceOperationsRowViewModel
{
    public required string HtmlId { get; set; }

    public bool Visible { get; set; }

    public bool Disabled { get; set; }

    public required string Title { get; set; }

    public int? Fee { get; set; }

    public string? Date { get; set; }

    public string? FeeHtmlId { get; set; }

    public int? Payment { get; set; }

    public object? AdminFunctions { get; set; }
}
