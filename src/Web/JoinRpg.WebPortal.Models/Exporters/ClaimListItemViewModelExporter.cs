using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Models.ClaimList;

namespace JoinRpg.Web.Models.Exporters;

/// <param name="includePersonalData">
/// Выгружать ли персональные данные игроков из профиля: ФИО, контакты, паспорт, адрес, дату рождения.
/// Без них от игрока остаётся одна колонка с отображаемым именем. Из архивного проекта они не
/// выгружаются никогда — выгрузка получается та же.
/// </param>
public class ClaimListItemViewModelExporter(IUriService uriService, ProjectInfo projectInfo, bool includePersonalData = true)
    : CustomExporter<ClaimListItemForExportViewModel>(uriService)
{
    private bool IncludePersonalData => includePersonalData && !projectInfo.IsArchived;

    public override IEnumerable<ITableColumn> ParseColumns()
    {
        yield return StringColumn(x => x.Name);
        yield return UriColumn(x => x);
        yield return EnumColumn(x => x.ClaimFullStatusView.ClaimStatus);
        yield return EnumColumn(x => x.ClaimFullStatusView.ClaimDenialStatus);
        yield return DateTimeColumn(x => x.UpdateDate);
        yield return DateTimeColumn(x => x.CreateDate);
        yield return DateTimeColumn(x => x.CheckInDate);
        yield return IntColumn(x => x.TotalFee);
        yield return IntColumn(x => x.FeeDue);
        yield return IntColumn(x => x.FeePaid);
        if (projectInfo.ProjectFinanceSettings.PreferentialFeeEnabled)
        {
            yield return BoolColumn(x => x.PreferentialFeeUser);
        }
        if (projectInfo.AccommodationSettings.Enabled)
        {
            yield return StringColumn(x => x.AccomodationType);
            yield return StringColumn(x => x.RoomName);
        }

        yield return ShortUserColumn(x => x.LastModifiedBy);
        yield return ShortUserColumn(x => x.Responsible);
        foreach (var c in UserColumn(x => x.FullPlayer, IncludePersonalData))
        {
            yield return c;
        }

        var requirements = projectInfo.ProfileRequirementSettings;
        // Паспорт и адрес — парой: так их узнаёт парсер выгрузки DRP (MasterExportColumns.PassportBlock).
        if ((requirements.PassportRequested || requirements.RegistrationAddressRequested) && IncludePersonalData)
        {
            yield return StringColumn(x => x.PassportData);
            yield return StringColumn(x => x.RegistrationAddress);
        }
        if (requirements.BirthDateRequested && IncludePersonalData)
        {
            yield return DateOnlyColumn(x => x.BirthDate);
        }

        // Поля проекта выгружаются все: что в них лежит, решает мастер, а не профиль игрока.
        foreach (var projectField in projectInfo.SortedFields.Where(f => f.CanHaveValue))
        {
            yield return FieldColumn(projectField, x => x.FieldValues);
        }
    }
}
