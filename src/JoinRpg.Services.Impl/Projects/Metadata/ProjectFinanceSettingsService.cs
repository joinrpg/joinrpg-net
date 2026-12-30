using System.Data;
using JoinRpg.DataModel;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.ProjectMetadata.Payments;
using JoinRpg.Services.Interfaces.Projects;

namespace JoinRpg.Services.Impl.Projects.Metadata;

/// <summary>
/// Настройки финансов проекта — всё, что попадает в
/// <see cref="ProjectInfo.ProjectFinanceSettings"/>: типы оплаты, расписание взносов и общие
/// финансовые флаги. Операции по конкретным заявкам (приём взноса, переводы) живут отдельно,
/// в <see cref="FinanceOperationsImpl"/>.
/// </summary>
internal class ProjectFinanceSettingsService(
    IProjectPropsService projectPropsService,
    IVirtualUsersService vpu) : IProjectFinanceSettingsService
{
    /// <inheritdoc />
    public Task CreatePaymentType(CreatePaymentTypeRequest request)
        => projectPropsService.ChangeProjectProperties(
            request.ProjectId,
            Permission.CanManageMoney,
            ProjectActiveRequirement.AllowBlocked, // настройки проекта разрешены и на время восстановления (ADR023)
            request,
            ctx =>
            {
                var paymentTypes = ctx.ProjectInfo.ProjectFinanceSettings.PaymentTypes;

                // Preparing master Id and checking if the same payment type already created
                int masterId;
                if (!ctx.Request.TypeKind.IsOnline())
                {
                    _ = ctx.ProjectInfo.RequestMasterAccess(ctx.Request.TargetMasterId);

                    // Cash payment could be only one
                    if (ctx.Request.TypeKind == PaymentTypeKind.Cash
                        && FindCashPaymentType(ctx.ProjectInfo, ctx.Request.TargetMasterId!) is not null)
                    {
                        throw new JoinRpgInvalidUserException($@"Payment of type ${ctx.Request.TypeKind.GetDisplayName()} is already created for the user ${ctx.Request.TargetMasterId}");
                    }

                    masterId = ctx.Request.TargetMasterId!.Value;
                }
                else
                {
                    if (paymentTypes.Any(pt => pt.TypeKind == ctx.Request.TypeKind))
                    {
                        throw new DataException($"Can't create more than one {ctx.Request.TypeKind} payment type");
                    }

                    masterId = vpu.PaymentsUser.UserId;
                }

                // Creating payment type
                var result = new PaymentType(ctx.Request.TypeKind, ctx.Request.ProjectId.Value, masterId);

                // Configuring payment type
                if (result.TypeKind == PaymentTypeKind.Custom)
                {
                    ArgumentException.ThrowIfNullOrWhiteSpace(ctx.Request.Name);
                    // Checking custom payment type name
                    result.Name = ctx.Request.Name.Trim();
                }

                // Те же правила, что у EditPaymentType: вид проверяется первым — онлайн-оплату настраивает платёжная система
                if (result.TypeKind.IsOnline()
                    && (!string.IsNullOrWhiteSpace(ctx.Request.PaymentLink) || !string.IsNullOrWhiteSpace(ctx.Request.Description)))
                {
                    throw new OnlinePaymentTypeIsNotEditableException();
                }
                result.PaymentLink = NormalizePaymentLink(ctx.Request.PaymentLink);
                result.Description = NormalizeOptionalText(ctx.Request.Description);

                ctx.Project.PaymentTypes.Add(result);
            });

    /// <inheritdoc />
    /// <remarks>
    /// Вид — только Cash: у него нет имени, которое пришлось бы выдумывать, а «один наличный тип на
    /// мастера» — то же правило, что у <see cref="CreatePaymentType"/>. В отличие от него, существующий
    /// тип (в том числе выключенный) возвращается, а не даёт ошибку: инструменту восстановления нужен
    /// тип, на который записать операцию, а не отказ.
    /// </remarks>
    public async Task<PaymentTypeIdentification> CreateRestoredCashPaymentType(ProjectIdentification projectId, UserIdentification owner)
    {
        var paymentType = await projectPropsService.ChangeProjectProperties(
            projectId,
            Permission.CanManageMoney,
            ProjectActiveRequirement.AllowBlocked,
            owner,
            ctx =>
            {
                if (ctx.ProjectInfo.ProjectStatus != ProjectLifecycleStatus.Blocked)
                {
                    // TODO[Localize]
                    throw new JoinValidationException("Восстановление из уведомлений доступно только в заблокированном проекте.");
                }
                _ = ctx.ProjectInfo.RequestMasterAccess(ctx.Request);

                if (FindCashPaymentType(ctx.ProjectInfo, ctx.Request) is { } existing)
                {
                    return ctx.Project.PaymentTypes.Single(pt => pt.PaymentTypeId == existing.PaymentTypeId.PaymentTypeId);
                }

                var created = new PaymentType(PaymentTypeKind.Cash, ctx.ProjectInfo.ProjectId.Value, ctx.Request.Value);
                ctx.Project.PaymentTypes.Add(created);
                return created;
            });

        // Id нового типа выдаёт база при сохранении.
        return new PaymentTypeIdentification(projectId, paymentType.PaymentTypeId);
    }

    /// <summary>
    /// Наличный тип оплаты мастера, в том числе выключенный. Не <c>GetCashPaymentType</c>: тот падает,
    /// если таких типов несколько, а в старых данных это бывает; тогда предпочитается включённый.
    /// </summary>
    private static PaymentTypeInfo? FindCashPaymentType(ProjectInfo projectInfo, UserIdentification masterId)
        => projectInfo.ProjectFinanceSettings.PaymentTypes
            .Where(pt => pt.User.UserId == masterId && pt.TypeKind == PaymentTypeKind.Cash)
            .OrderByDescending(pt => pt.Enabled)
            .FirstOrDefault();

    /// <inheritdoc />
    public Task TogglePaymentActiveness(PaymentTypeIdentification paymentTypeId)
        // Право проверяется внутри мутации: оно зависит от вида платежа и от того, включаем мы его
        // или выключаем (включить онлайн-оплату может только админ).
        => projectPropsService.ChangeProjectProperties(
            paymentTypeId.ProjectId,
            Permission.None,
            ProjectActiveRequirement.AllowBlocked, // настройки проекта разрешены и на время восстановления (ADR023)
            paymentTypeId,
            ctx =>
            {
                var paymentType = ctx.GetPaymentTypeForChange(ctx.Request);

                switch (paymentType.TypeKind)
                {
                    case PaymentTypeKind.Custom:
                    case PaymentTypeKind.Cash:
                        ctx.RequireManageMoney();
                        break;
                    case PaymentTypeKind.Online:
                    case PaymentTypeKind.OnlineSubscription:
                        if (!ctx.CurrentUser.IsAdmin)
                        {
                            // Regular master with finance management permissions can disable online payments
                            if (paymentType.IsActive)
                            {
                                ctx.RequireManageMoney();
                            }
                            // ...but to enable them back he must have admin permissions
                            else
                            {
                                throw new MustBeAdminException();
                            }
                        }
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(paymentType.TypeKind), paymentType.TypeKind, null);
                }

                if (paymentType.IsActive)
                {
                    _ = ctx.SmartDelete(paymentType);
                }
                else
                {
                    paymentType.IsActive = true;
                }
            });

    /// <inheritdoc />
    public Task EditPaymentType(EditPaymentTypeRequest request)
        => projectPropsService.ChangeProjectProperties(
            request.PaymentTypeId.ProjectId,
            Permission.CanManageMoney,
            ProjectActiveRequirement.AllowBlocked, // настройки проекта разрешены и на время восстановления (ADR023)
            request,
            ctx =>
            {
                var paymentType = ctx.GetPaymentTypeForChange(ctx.Request.PaymentTypeId);

                // Онлайн-оплату не редактирует никто: её настройки задаёт платёжная система
                if (paymentType.TypeKind.IsOnline())
                {
                    throw new OnlinePaymentTypeIsNotEditableException();
                }

                paymentType.IsActive = true;

                // Название и «по умолчанию» — только у произвольного метода: у остальных
                // название задаётся видом, а умолчание не имеет смысла.
                if (paymentType.TypeKind == PaymentTypeKind.Custom)
                {
                    paymentType.Name = ServiceValidation.Required(ctx.Request.Name);

                    if (ctx.Request.IsDefault && !paymentType.IsDefault)
                    {
                        foreach (var oldDefault in ctx.Project.PaymentTypes.Where(pt => pt.IsDefault))
                        {
                            oldDefault.IsDefault = false;
                        }
                    }

                    paymentType.IsDefault = ctx.Request.IsDefault;
                }

                paymentType.PaymentLink = NormalizePaymentLink(ctx.Request.PaymentLink);
                paymentType.Description = NormalizeOptionalText(ctx.Request.Description);
            });

    /// <summary>
    /// Ссылка оплаты: пустая — <c>null</c> (ссылки нет), иначе абсолютный http(s)-адрес.
    /// Это же защита от <c>javascript:</c>-адресов, добравшихся бы до <c>href</c> в UI.
    /// </summary>
    private static string? NormalizePaymentLink(string? paymentLink)
    {
        var trimmed = paymentLink?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
        {
            return trimmed;
        }

        throw new InvalidPaymentLinkException();
    }

    private static string? NormalizeOptionalText(string? text)
    {
        var trimmed = text?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    /// <inheritdoc />
    public Task CreateFeeSetting(CreateFeeSettingRequest request)
        => projectPropsService.ChangeProjectProperties(
            request.ProjectId,
            Permission.CanManageMoney,
            ProjectActiveRequirement.AllowBlocked, // настройки проекта разрешены и на время восстановления (ADR023)
            request,
            ctx =>
            {
                if (ctx.Request.StartDate < ctx.Now.UtcDateTime.Date.AddDays(-1))
                {
                    throw new CannotPerformOperationInPastException();
                }

                if (!ctx.ProjectInfo.ProjectFinanceSettings.PreferentialFeeEnabled && ctx.Request.PreferentialFee != null)
                {
                    throw new PreferentialFeeNotEnabledException();
                }

                ctx.Project.ProjectFeeSettings.Add(new ProjectFeeSetting()
                {
                    Fee = ctx.Request.Fee,
                    StartDate = ctx.Request.StartDate,
                    ProjectId = ctx.Request.ProjectId.Value,
                    PreferentialFee = ctx.Request.PreferentialFee,
                });

                // Самая ранняя строка расписания всегда действует с момента создания проекта —
                // иначе до её начала взнос был бы не определён.
                // Если на самую раннюю дату заведено несколько строк, назад переносим созданную
                // раньше: на саму дату всё равно действует последняя (см. GetFeeSettingForDate).
                // У только что добавленной строки Id ещё нулевой, поэтому она считается самой новой.
                var firstFee = ctx.Project.ProjectFeeSettings
                    .OrderBy(s => s.StartDate)
                    .ThenBy(s => s.ProjectFeeSettingId == 0 ? int.MaxValue : s.ProjectFeeSettingId)
                    .First();
                firstFee.StartDate = ctx.Project.CreatedDate;
            });

    /// <inheritdoc />
    public Task DeleteFeeSetting(ProjectIdentification projectId, int projectFeeSettingId)
        => projectPropsService.ChangeProjectProperties(
            projectId,
            Permission.CanManageMoney,
            ProjectActiveRequirement.AllowBlocked, // настройки проекта разрешены и на время восстановления (ADR023)
            projectFeeSettingId,
            ctx =>
            {
                var feeSetting =
                    ctx.Project.ProjectFeeSettings.SingleOrDefault(pt =>
                        pt.ProjectFeeSettingId == ctx.Request)
                    ?? throw new JoinRpgEntityNotFoundException(ctx.Request, nameof(ProjectFeeSetting));

                if (feeSetting.StartDate < ctx.Now.UtcDateTime)
                {
                    throw new CannotPerformOperationInPastException();
                }

                ctx.RemovePermanently(feeSetting);
            });

    /// <inheritdoc />
    public Task SaveGlobalSettings(SetFinanceSettingsRequest request)
        => projectPropsService.ChangeProjectProperties(
            request.ProjectId,
            Permission.CanManageMoney,
            ProjectActiveRequirement.AllowBlocked, // настройки проекта разрешены и на время восстановления (ADR023)
            request,
            ctx =>
            {
                ctx.Project.Details.FinanceWarnOnOverPayment = ctx.Request.WarnOnOverPayment;
                ctx.Project.Details.PreferentialFeeEnabled = ctx.Request.PreferentialFeeEnabled;
                ctx.Project.Details.PreferentialFeeConditions =
                    new MarkdownDbValue(ctx.Request.PreferentialFeeConditions);
            });
}
