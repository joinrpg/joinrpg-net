using System.ComponentModel.DataAnnotations;
using JoinRpg.DomainTypes.ProjectMetadata.Payments;

namespace JoinRpg.Web.ProjectMasterTools.Finance;

public class FinanceGeneralSettingsViewModel
{
    public required ProjectIdentification ProjectId { get; set; }
    public required ProjectLifecycleStatus ProjectStatus { get; init; }
    /// <summary>Есть право менять эти настройки; без него панель только для просмотра.</summary>
    public required bool HasEditAccess { get; init; }

    [Display(
        Name = "Предупреждать о переплате в заявках",
        Description =
            "Показывать предупреждение, если в заявке заплачено больше установленного взноса. Выключите, если вы собираете пожертвования и готовы принять любую сумму.")]
    public required bool WarnOnOverPayment { get; set; }

    [Display(Name = "Включить льготный взнос",
        Description = "Включить возможность настройки пониженного взноса для некоторых категорий игроков. Мы рекомендуем предоставлять скидку студентам дневных отделений и школьникам.")]
    public required bool PreferentialFeeEnabled { get; set; }

    [Display(Name = "Условия льготного взноса",
         Description = "Будет показываться игрокам, претендующим на льготный взнос.")]
    public required string PreferentialFeeConditions { get; set; }
}

public class FinanceFeeSettingsViewModel
{
    public required ProjectIdentification ProjectId { get; init; }
    public required ProjectLifecycleStatus ProjectStatus { get; init; }
    /// <summary>Есть право менять расписание взносов; без него панель только для просмотра.</summary>
    public required bool HasEditAccess { get; init; }
    public required bool PreferentialFeeEnabled { get; init; }
    /// <summary>Расписание взносов по возрастанию даты начала.</summary>
    public required IReadOnlyList<FinanceFeeSettingItemViewModel> Fees { get; init; }
}

/// <param name="CanDelete">Удалить можно только взнос, который ещё не вступил в силу.</param>
public record FinanceFeeSettingItemViewModel(
    int ProjectFeeSettingId,
    int Fee,
    int? PreferentialFee,
    DateOnly StartDate,
    bool CanDelete);

public class FinancePaymentTypesViewModel
{
    public required ProjectIdentification ProjectId { get; init; }
    public required ProjectLifecycleStatus ProjectStatus { get; init; }
    /// <summary>Есть право менять методы оплаты; без него панель только для просмотра.</summary>
    public required bool HasEditAccess { get; init; }
    /// <summary>В проекте настроен взнос — тогда без активного метода оплаты игроки не могут сдать деньги.</summary>
    public required bool HasFeeSettings { get; init; }
    /// <summary>Активные выше выключенных, основной первым, затем по виду и названию.</summary>
    public required IReadOnlyList<FinancePaymentTypeItemViewModel> PaymentTypes { get; init; }
}

/// <param name="PaymentTypeId"><c>null</c> — метода ещё нет в проекте (наличные мастера или онлайн-оплата): «Включить» создаёт его.</param>
/// <param name="Master">Ответственный мастер; у онлайн-оплаты — служебный пользователь платёжной системы.</param>
/// <param name="CanToggle">Текущий пользователь может включить или выключить метод: онлайн-оплату включает только админ сайта.</param>
/// <param name="PaymentLink">Ссылка на страницу оплаты для игрока; <c>null</c> — ссылки нет.</param>
/// <param name="Description">Описание способа оплаты для игрока; <c>null</c> — описания нет.</param>
public record FinancePaymentTypeItemViewModel(
    PaymentTypeIdentification? PaymentTypeId,
    PaymentTypeKind Kind,
    string Name,
    bool IsActive,
    bool IsDefault,
    UserLinkViewModel Master,
    bool CanToggle,
    string? PaymentLink = null,
    string? Description = null)
{
    public bool IsOnline => Kind is PaymentTypeKind.Online or PaymentTypeKind.OnlineSubscription;
}

/// <summary>Подписи полей ссылки и описания — общие у формы добавления и формы изменения метода оплаты.</summary>
internal static class PaymentTypePlayerInfoTexts
{
    public const string PaymentLinkName = "Ссылка для оплаты";
    public const string PaymentLinkDescription = "Полный адрес страницы оплаты (начинается с http:// или https://). "
            + "Можно вставить {claimId} — вместо него подставится идентификатор заявки игрока вида ClaimId(1-23), "
            + "например https://pay.example.com/?order={claimId}. Оставьте пустым, если ссылки нет.";
    public const string DescriptionName = "Описание для игроков";
    public const string DescriptionDescription = "Как перевести деньги этим способом. Показывается игроку в заявке вместе со ссылкой.";
}

public class AddPaymentTypeViewModel
{
    [Display(Name = "Название")]
    [Required(ErrorMessage = "Укажите название метода оплаты")]
    public string Name { get; set; } = "";

    [Display(Name = "Ответственный", Description = "Мастер, который принимает деньги этим методом")]
    [Required(ErrorMessage = "Выберите ответственного мастера")]
    public UserIdentification? MasterId { get; set; }

    [Display(Name = PaymentTypePlayerInfoTexts.PaymentLinkName, Description = PaymentTypePlayerInfoTexts.PaymentLinkDescription)]
    public string PaymentLink { get; set; } = "";

    [Display(Name = PaymentTypePlayerInfoTexts.DescriptionName, Description = PaymentTypePlayerInfoTexts.DescriptionDescription)]
    public string Description { get; set; } = "";
}

/// <summary>Редактирование метода оплаты: название и умолчание — только у произвольного.</summary>
public class EditPaymentTypeViewModel
{
    [Display(Name = "Название")]
    [Required(ErrorMessage = "Укажите название метода оплаты")]
    public string Name { get; set; } = "";

    [Display(Name = "Предлагать по умолчанию", Description = "Этот метод подставляется в формах оплаты по умолчанию")]
    public bool IsDefault { get; set; }

    [Display(Name = PaymentTypePlayerInfoTexts.PaymentLinkName, Description = PaymentTypePlayerInfoTexts.PaymentLinkDescription)]
    public string PaymentLink { get; set; } = "";

    [Display(Name = PaymentTypePlayerInfoTexts.DescriptionName, Description = PaymentTypePlayerInfoTexts.DescriptionDescription)]
    public string Description { get; set; } = "";
}

/// <summary>Включить метод, которого ещё нет в проекте: наличные мастера, онлайн-оплату или произвольный метод.</summary>
/// <param name="MasterId">Ответственный мастер; у онлайн-оплаты не нужен.</param>
/// <param name="Name">Название; нужно только произвольному методу.</param>
/// <param name="PaymentLink">Ссылка на страницу оплаты для игрока; <c>null</c> или пустая — ссылки нет.</param>
/// <param name="Description">Описание способа оплаты для игрока; <c>null</c> или пустое — описания нет.</param>
public record NewPaymentTypeViewModel(
    PaymentTypeKind Kind,
    UserIdentification? MasterId,
    string? Name,
    string? PaymentLink = null,
    string? Description = null);

/// <param name="ExportUri">Полная ссылка с личным токеном текущего мастера.</param>
public record FinanceGoogleDocsExportViewModel(Uri ExportUri);

public class CreateFeeSettingViewModel
{
    [Display(Name = "Размер взноса")]
    [Range(0, int.MaxValue, ErrorMessage = "Размер взноса не может быть отрицательным")]
    public int Fee { get; set; }

    [Display(Name = "Размер льготного взноса")]
    [Range(0, int.MaxValue, ErrorMessage = "Размер льготного взноса не может быть отрицательным")]
    public int? PreferentialFee { get; set; }

    [Display(Name = "Действует с")]
    [Required(ErrorMessage = "Укажите, с какого числа действует взнос")]
    public DateOnly? StartDate { get; set; }
}
