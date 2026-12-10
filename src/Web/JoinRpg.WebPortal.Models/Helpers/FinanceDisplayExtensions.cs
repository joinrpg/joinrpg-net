using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.DataModel;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.ProjectMetadata.Payments;
using JoinRpg.Helpers;

namespace JoinRpg.Web.Models;

public static class FinanceDisplayExtensions
{
    /// <summary>
    /// Название по виду способа оплаты. Не публичное: у произвольного способа название своё, и вызов
    /// по одному виду показал бы «Custom» — название берётся только вместе со способом оплаты.
    /// </summary>
    private static string FormatName(PaymentTypeKind kind, UserInfoHeader? user, string name)
    {
        var viewKind = (PaymentTypeKindViewModel)kind;
        return viewKind switch
        {
            PaymentTypeKindViewModel.Custom => name,
            PaymentTypeKindViewModel.Cash => user != null ? $@"{viewKind.GetDisplayName()} — {user.DisplayName.DisplayName}" : viewKind.GetDisplayName(),
            PaymentTypeKindViewModel.Online => viewKind.GetDisplayName(),
            PaymentTypeKindViewModel.OnlineSubscription => viewKind.GetDisplayName(),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    /// <summary>
    /// Returns display name for the payment type
    /// </summary>
    public static string GetDisplayName(this PaymentType paymentType)
    {
        ArgumentNullException.ThrowIfNull(paymentType);

        return FormatName(paymentType.TypeKind, paymentType.User.ToUserInfoHeader(), paymentType.Name);
    }

    /// <summary>
    /// Название способа оплаты из метаданных проекта: «Наличными — мастер», своё имя у произвольного способа.
    /// </summary>
    public static string GetDisplayName(this PaymentTypeInfo paymentType)
    {
        ArgumentNullException.ThrowIfNull(paymentType);

        return FormatName(paymentType.TypeKind, paymentType.User, paymentType.Name);
    }

    /// <summary>
    /// Название способа оплаты без мастера — когда мастер и так виден рядом: «Наличными», своё имя у произвольного способа.
    /// </summary>
    public static string GetDisplayNameWithoutMaster(this PaymentTypeInfo paymentType)
    {
        ArgumentNullException.ThrowIfNull(paymentType);

        return FormatName(paymentType.TypeKind, user: null, paymentType.Name);
    }

}
