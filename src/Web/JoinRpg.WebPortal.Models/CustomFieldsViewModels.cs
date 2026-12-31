using System.Text.Encodings.Web;
using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Common.WebComponents;
using JoinRpg.DataModel;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.Markdown;
using JoinRpg.Web.ProjectMasterTools.Fields;
using Microsoft.AspNetCore.Components;

namespace JoinRpg.Web.Models;

public class FieldPossibleValueViewModel(ProjectFieldVariant value, bool hasPrice, bool selected = false)
{
    public int? SpecialGroupId { get; } = value.CharacterGroupId?.CharacterGroupId;

    public int ProjectFieldDropdownValueId { get; } = value.Id.ProjectFieldVariantId;

    public string Label { get; } = value.Label;
    public JoinHtmlString DescriptionHtml { get; } = value.Description.ToHtmlString();
    public JoinHtmlString MasterDescriptionHtml { get; } = value.MasterDescription.ToHtmlString();

    /// <summary>
    /// Value's price as specified in value's definition
    /// </summary>
    public int Price { get; } = value.Price;

    /// <summary>
    /// True if owner has a price
    /// </summary>
    public bool HasPrice { get; } = hasPrice;

    public bool Selected { get; } = selected;
}

public class FieldValueViewModel
{
    public int ProjectFieldId { get; }

    public List<FieldSpecialLabelView> Labels { get; } = [];

    public ProjectFieldViewType FieldViewType { get; }
    public bool CanView { get; }
    public bool CanEdit { get; }

    public bool IsPlayerVisible { get; }

    public bool HasMasterAccess { get; }

    public string? Value { get; }

    public bool HasValue { get; }

    public JoinHtmlString DisplayString { get; }
    public string FieldName { get; }

    public bool IsDeleted { get; }

    public JoinHtmlString Description { get; }

    public JoinHtmlString MasterDescription { get; }

    /// <summary>
    /// Field's price as specified in field's definition
    /// </summary>
    public int Price { get; }

    /// <summary>
    /// Returns true if a field supports price and has it
    /// </summary>
    public bool HasPrice { get; }

    /// <summary>
    /// true if price information should be visible
    /// </summary>
    public bool ShowPrice { get; }

    /// <summary>
    /// Actual fee has to be paid by the player
    /// </summary>
    public int Fee { get; }

    public string FieldClientId => $"{HtmlIdPrefix}{ProjectFieldId}";
    public IReadOnlyList<FieldPossibleValueViewModel> ValueList { get; }
    public IReadOnlyList<FieldPossibleValueViewModel> PossibleValueList { get; }

    /// <summary>
    /// Ссылки на пользователей для полей типа <see cref="ProjectFieldViewType.UserLink"/> (ADR017).
    /// У остальных типов полей пуст.
    /// </summary>
    public IReadOnlyList<UserLinkViewModel> UserLinks { get; }

    /// <param name="model">Форма, в которую входит поле.</param>
    /// <param name="saved">Поле с сохранённым значением: по нему решается, видно ли поле и можно ли его править.</param>
    /// <param name="ch">Поле с показываемым значением — сохранённым или присланным.</param>
    /// <param name="users">Пользователи, на которых ссылаются поля.</param>
    public FieldValueViewModel(
        CustomFieldsViewModel model,
        FieldWithValue saved,
        FieldWithValue ch,
        IReadOnlyDictionary<UserIdentification, UserInfoHeader> users)
    {
        ArgumentNullException.ThrowIfNull(ch);

        Value = ch.Value;

        // Директивы вида %персонаж123/%контакты123/%список45 в значениях полей НЕ разворачиваются:
        // рендерер тут не передаётся, и markdown рендерится с DoNothingLinkRenderer. Это работает
        // только во вводных — см. docs/plot/special.rst в joinrpg-docs.
        DisplayString = ch.Field.SupportsMarkdown
            ? new MarkdownString(ch.DisplayString).ToHtmlString()
            : new MarkupString(HtmlEncoder.Default.Encode(ch.DisplayString));
        FieldViewType = (ProjectFieldViewType)ch.Field.Type;
        FieldName = ch.Field.Name;

        HasMasterAccess = model.AccessArguments.MasterAccess;
        Description = ch.Field.Description.ToHtmlString();

        MasterDescription = HasMasterAccess ? ch.Field.MasterDescription.ToHtmlString() : new MarkupString();

        IsPlayerVisible = ch.Field.CanPlayerView;
        IsDeleted = !ch.Field.IsActive;

        HasValue = ch.HasViewableValue;
        IsCheckboxSet = ch.IsCheckboxOn;

        CanView = saved.CanView(model.AccessArguments, model.Target);
        CanEdit = saved.CanEdit(model.AccessArguments, model.Target);

        // Detecting if field (or its values) has a price or not
        HasPrice = ch.Field.HasPrice;

        //if not "HasValues" types, will be empty
        ValueList = ch.GetDropdownValues()
            .Select(v => new FieldPossibleValueViewModel(v, HasPrice, true)).ToList();
        PossibleValueList = ch.GetPossibleVariantsWithSelection(model.AccessArguments)
            .Select(pair => new FieldPossibleValueViewModel(pair.variant, HasPrice, pair.selected))
            .ToArray();

        if (HasPrice)
        {
            if (ch.Field.SupportsPricingOnField)
            {
                Price = ch.Field.Price;
            }

            Fee = ch.GetCurrentFee();
        }

        ShowPrice = HasPrice && model.AccessArguments.AnyAccessToClaim;

        ProjectFieldId = ch.Field.Id.ProjectFieldId;

        FieldBound = (FieldBoundToViewModel)ch.Field.BoundTo;
        MandatoryStatus = (MandatoryStatusViewType)ch.Field.EffectiveMandatoryStatus;

        ProjectId = ch.Field.Id.ProjectId;

        UserLinks = users.GetUserLinks(ch);

        SetFieldLabels(ch);

    }

    private void SetFieldLabels(FieldWithValue ch)
    {
        void AddLabelIf(FieldSpecialLabelView label, bool predicate)
        {
            if (predicate)
            {
                Labels.Add(label);
            }
        }

        AddLabelIf(FieldSpecialLabelView.ForClaim, ch.Field.BoundTo == FieldBoundTo.Claim);

        AddLabelIf(FieldSpecialLabelView.Name, ch.Field.IsName);
        AddLabelIf(FieldSpecialLabelView.Description, ch.Field.IsDescription);
        AddLabelIf(FieldSpecialLabelView.ScheduleTime, ch.Field.IsTimeSlot);
        AddLabelIf(FieldSpecialLabelView.SchedulePlace, ch.Field.IsRoomSlot);
        AddLabelIf(FieldSpecialLabelView.ScheduleAuthor, ch.Field.IsScheduleAuthor);
        AddLabelIf(FieldSpecialLabelView.Public, ch.Field.IsPublic);
    }

    public MandatoryStatusViewType MandatoryStatus { get; }

    public FieldBoundToViewModel FieldBound { get; }
    public int ProjectId { get; }

    public const string HtmlIdPrefix = "field_";

    /// <summary>
    /// Отмечен ли чекбокс. У полей других типов всегда <c>false</c>.
    /// </summary>
    public bool IsCheckboxSet { get; }
}

public class CustomFieldsViewModel
{
    public AccessArguments AccessArguments { get; }

    /// <summary>
    /// Персонаж, по которому считается доступность полей. Интерфейс, а не EF-сущность: та же
    /// вьюмодель обслуживает и доменный агрегат <see cref="CharacterInfo"/> (ADR013).
    /// </summary>
    [Editable(false)]
    public IFieldAvailabilityTarget Target { get; }

    /// <summary>
    /// Нужен, чтобы доступность поля считалась по метаданным проекта, а не обходом ленивых
    /// EF-навигаций <see cref="Character"/>.
    /// </summary>
    [Editable(false)]
    public ProjectInfo ProjectInfo { get; }

    [Editable(false)]
    public IReadOnlyCollection<FieldValueViewModel> Fields { get; }

    /// <summary>
    /// Returns true if fields subtotal row should be shown
    /// </summary>
    public bool ShowFieldsSubtotal { get; }

    /// <summary>
    /// Returns sum of fees of all fields
    /// </summary>
    public int FieldsTotalFee { get; }

    /// <summary>
    /// Поля персонажа поверх доменного агрегата (ADR013) — страница подачи заявки. Непубличные значения
    /// персонажа в неё не попадают: сохранение заявки их тоже не видит, и форма обязана совпадать с ним.
    /// </summary>
    public static CustomFieldsViewModel ForAddClaim(
        CharacterInfo character,
        AccessArguments accessArguments,
        IReadOnlyDictionary<UserIdentification, UserInfoHeader> users,
        Dictionary<int, string?>? overrideValues = null)
        => new(accessArguments,
            character,
            CharacterFieldLayers.ForUnapprovedClaim(claimLayer: null, character.CharacterFields, accessArguments).GetMergedLayer(),
            overrideValues,
            users);

    /// <summary>
    /// Поля существующей заявки поверх доменного агрегата (ADR021) — страница заявки. У утверждённой заявки
    /// видны все поля персонажа, у неутверждённой — только публичные: её игрок к персонажу доступа не имеет.
    /// </summary>
    public static CustomFieldsViewModel ForClaim(
        ClaimInCharacter claim,
        AccessArguments accessArguments,
        IReadOnlyDictionary<UserIdentification, UserInfoHeader> users)
        => new(accessArguments,
            claim.Character,
            claim.GetAllFields(),
            overrideValues: null,
            users);

    /// <summary>
    /// Поля персонажа для печати поверх доменного агрегата (ADR013): только character-bound и только
    /// те, что помечены «включать в распечатку».
    /// </summary>
    public static CustomFieldsViewModel ForPrint(
        CharacterInfo character,
        AccessArguments accessArguments,
        IReadOnlyDictionary<UserIdentification, UserInfoHeader> users)
        => new(accessArguments,
            character,
            character.GetAllFields().BoundTo(FieldBoundTo.Character).FilterByPredicate(f => f.Field.IncludeInPrint),
            overrideValues: null,
            users);

    /// <summary>
    /// Поля самого персонажа поверх доменного агрегата (ADR013): только character-bound, но все, включая
    /// непубличные. Значение из утверждённой заявки перекрывает значение персонажа.
    /// </summary>
    public static CustomFieldsViewModel ForCharacter(
        CharacterInfo character,
        AccessArguments accessArguments,
        IReadOnlyDictionary<UserIdentification, UserInfoHeader> users)
        => new(accessArguments,
            character,
            character.GetAllFields().BoundTo(FieldBoundTo.Character),
            overrideValues: null,
            users);

    /// <summary>
    /// Поля ещё не созданного персонажа — форма создания (<see cref="Characters.AddCharacterViewModel"/>).
    /// </summary>
    /// <param name="character">Character to show</param>
    /// <param name="projectInfo"></param>
    /// <param name="accessArguments"></param>
    public CustomFieldsViewModel(
      Character character,
      ProjectInfo projectInfo,
      AccessArguments accessArguments,
      IReadOnlyDictionary<UserIdentification, UserInfoHeader> users)
        : this(
              accessArguments,
              AvailabilityTarget(character, projectInfo),
              character.GetFields(projectInfo).BoundTo(FieldBoundTo.Character),
              overrideValues: null,
              users)
    {
    }

    private static CharacterItem AvailabilityTarget(Character character, ProjectInfo projectInfo)
        => new(character, [.. character.GetParentGroupIdsToTop(projectInfo)]);

    /// <summary>
    /// Common constructor
    /// </summary>
    private CustomFieldsViewModel(
        AccessArguments accessArguments,
        IFieldAvailabilityTarget target,
        FieldLayerContainer fields,
        Dictionary<int, string?>? overrideValues,
        IReadOnlyDictionary<UserIdentification, UserInfoHeader> users
        )
    {
        AccessArguments = accessArguments;
        Target = target;
        ProjectInfo = fields.ProjectInfo;

        // Показываем и считаем присланные значения, а права решает сохранённое.
        var shown = overrideValues is null ? fields : WithPostedValues(overrideValues);
        Fields = fields.SortedFields
            .Select(saved => new FieldValueViewModel(this, saved, shown[saved.Field.Id], users))
            .ToList();

        var feeSubtotal = shown.GetFeeSubtotal();
        FieldsTotalFee = feeSubtotal.Fee;
        ShowFieldsSubtotal = feeSubtotal.FieldsWithFeeCount > 0 && accessArguments.AnyAccessToCharacter;

        FieldLayerContainer WithPostedValues(Dictionary<int, string?> postedValues)
            => fields.WithValues(fields.LayerData.Values.Select(saved =>
                postedValues.GetValueOrDefault(saved.Field.Id.ProjectFieldId) is string posted
                    ? saved.WithPostedValue(posted, accessArguments)
                    : saved));
    }

    public bool AnythingAccessible => Fields.Any(f => f.CanEdit || f.CanView);

    public FieldValueViewModel? Field(ProjectFieldInfo field) => Fields.SingleOrDefault(f => f.ProjectFieldId == field.Id.ProjectFieldId);
}
