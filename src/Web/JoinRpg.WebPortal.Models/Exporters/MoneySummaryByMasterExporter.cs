using JoinRpg.Services.Interfaces;

namespace JoinRpg.Web.Models.Exporters;

public class MoneySummaryByMasterExporter(IUriService uriService) : CustomExporter<MasterBalanceViewModel>(uriService)
{
    public override IEnumerable<ITableColumn> ParseColumns()
    {
        // Порядок полей тут важен, так как гуглдоки у людей опираются скорее всего на порядок колонок
        yield return ShortUserColumn(x => x.Master, "Мастер");
        yield return ComplexElementMemberColumn(x => x.Master, x => x.Email);
        yield return ComplexElementMemberColumn(x => x.Master, x => x.PhoneNumber, "Телефон");
        yield return ComplexElementMemberColumn(x => x.Master, x => x.Social,
            s => s.Telegram == null ? null : s.Telegram.ToString(), "Telegram");
        // Выше должно быть ровно 4 поля с какими-то данными профиля мастера
        yield return DecimalColumn(x => x.Total);
        yield return IntColumn(x => x.ReceiveBalance);
        yield return IntColumn(x => x.SendBalance);
        yield return IntColumn(x => x.FeeBalance);
        yield return IntColumn(x => x.ModerationBalance);
        yield return DecimalColumn(x => x.ExpensesBalance);
        yield return DecimalColumn(x => x.PlannedExpenses);
        // выше должно быть 7 полей с цифирками ровно в таком порядке
        // Новые колонки — только в конец, чтобы не сдвинуть существующие
        yield return DecimalColumn(x => x.IncomesBalance);
    }
}
