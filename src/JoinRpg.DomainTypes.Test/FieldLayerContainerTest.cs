using System.Text.Json;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.ProjectMetadata;
using static JoinRpg.DomainTypes.Test.ProjectInfoFixture;

namespace JoinRpg.DomainTypes.Test;

public class FieldLayerContainerTest
{
    /// <summary>
    /// Контейнер уезжает в логи как аргумент операций props-сервисов, поэтому его строковое
    /// представление — это контракт: только изменяемые поля, без метаданных проекта.
    /// </summary>
    [Fact]
    public void ToStringShowsOnlyChangedFields()
    {
        var projectInfo = MakeProject(MakeField(1), MakeField(2));
        var container = new FieldLayerContainer(
            projectInfo,
            new Dictionary<int, string?> { { 1, "alpha" } });

        container.ToString().ShouldBe("FieldLayer(Field1=alpha)");
    }

    /// <summary>
    /// Главное, ради чего этот ToString и появился: в логе не должно оказаться ни списка полей
    /// проекта, ни групп, ни почты мастеров.
    /// </summary>
    [Fact]
    public void ToStringDoesNotLeakProjectInfo()
    {
        var projectInfo = MakeProject(MakeField(1), MakeField(2));
        var container = new FieldLayerContainer(
            projectInfo,
            new Dictionary<int, string?> { { 1, "alpha" } });

        var text = container.ToString();

        text.ShouldNotContain("Field2");
        text.ShouldNotContain("@example.com");
        text.Length.ShouldBeLessThan(100);
    }

    [Fact]
    public void ToStringOfEmptyLayerIsEmpty()
        => FieldLayerContainer.Empty(MakeProject(MakeField(1))).ToString().ShouldBe("FieldLayer()");

    [Fact]
    public void ShouldCreateLayerDataWithSingleField()
    {
        var projectInfo = MakeProject(MakeField(1));
        var layerData = new Dictionary<int, string?> { { 1, "value1" } };

        var container = new FieldLayerContainer(projectInfo, layerData);

        container.LayerData.ShouldHaveSingleItem();
        container.LayerData[new ProjectFieldIdentification(1, 1)].Value.ShouldBe("value1");
    }

    [Fact]
    public void ShouldCreateLayerDataWithMultipleFields()
    {
        var projectInfo = MakeProject(MakeField(1), MakeField(2));
        var layerData = new Dictionary<int, string?>
        {
            { 1, "alpha" },
            { 2, "beta" },
        };

        var container = new FieldLayerContainer(projectInfo, layerData);

        container.LayerData.Count.ShouldBe(2);
        container.LayerData[new ProjectFieldIdentification(1, 1)].Value.ShouldBe("alpha");
        container.LayerData[new ProjectFieldIdentification(1, 2)].Value.ShouldBe("beta");
    }

    [Fact]
    public void ShouldSkipMissingValues()
    {
        var projectInfo = MakeProject(MakeField(1), MakeField(2));
        var layerData = new Dictionary<int, string?> { { 1, "only me" } };

        var container = new FieldLayerContainer(projectInfo, layerData);

        container.LayerData.Count.ShouldBe(1);
        container.LayerData.ShouldContainKey(new ProjectFieldIdentification(1, 1));
        container.LayerData.ShouldNotContainKey(new ProjectFieldIdentification(1, 2));
    }

    [Fact]
    public void ShouldThrowForUnknownFieldId()
    {
        var projectInfo = MakeProject(MakeField(1));
        var layerData = new Dictionary<int, string?> { { 999, "ghost" } };

        var ex = Should.Throw<JoinRpgEntityNotFoundException>(() =>
            _ = new FieldLayerContainer(projectInfo, layerData));

        ex.Message.ShouldContain("999");
    }

    [Fact]
    public void ShouldHandleCheckboxValue()
    {
        var projectInfo = MakeProject(MakeField(1, ProjectFieldType.Checkbox));
        var layerData = new Dictionary<int, string?> { { 1, "on" } };

        var container = new FieldLayerContainer(projectInfo, layerData);

        var fwv = container.LayerData[new ProjectFieldIdentification(1, 1)];
        fwv.Value.ShouldBe("on");
        fwv.DisplayString.ShouldBe("☑️");
    }

    [Fact]
    public void ShouldPopulateFieldMetadata()
    {
        var projectInfo = MakeProject(MakeField(42, ProjectFieldType.String));
        var layerData = new Dictionary<int, string?> { { 42, "hello" } };

        var container = new FieldLayerContainer(projectInfo, layerData);

        var fwv = container.LayerData[new ProjectFieldIdentification(1, 42)];
        fwv.Field.Name.ShouldBe("Field42");
        fwv.Field.Type.ShouldBe(ProjectFieldType.String);
    }

    /// <summary>
    /// Для игрока без доступа к персонажу <c>VisibleFor</c> обязан давать ровно то же, что
    /// <c>PublicOnly</c>: на этом держится замена одного другим на пути сохранения полей.
    /// </summary>
    [Theory]
    [InlineData(ProjectFieldVisibility.Public, true)]
    [InlineData(ProjectFieldVisibility.PlayerAndMaster, false)]
    [InlineData(ProjectFieldVisibility.MasterOnly, false)]
    public void VisibleForPlayerWithoutCharacterAccessShouldMatchPublicOnly(
        ProjectFieldVisibility visibility, bool expectedVisible)
    {
        var projectInfo = MakeProject(MakeField(1, visibility: visibility));
        var layer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "значение" } });

        var accessOfPlayerWithoutCharacter = new AccessArguments(
            MasterAccess: false,
            PlayerAccessToCharacter: false,
            PlayerAccesToClaim: true,
            EditAllowed: true,
            GamePlotPublishedToAll: false,
            CharacterPublic: false,
            IsCapitan: false,
            CanManageClaim: false);

        var visible = layer.VisibleFor(accessOfPlayerWithoutCharacter);

        visible.LayerData.Count.ShouldBe(expectedVisible ? 1 : 0);
        visible.LayerData.Count.ShouldBe(layer.PublicOnly().LayerData.Count);
    }

    [Fact]
    public void VisibleForMasterShouldKeepNonPublicFields()
    {
        // Отличие от PublicOnly: мастер видит и непубличные поля персонажа.
        var projectInfo = MakeProject(
            MakeField(1, visibility: ProjectFieldVisibility.Public),
            MakeField(2, visibility: ProjectFieldVisibility.PlayerAndMaster),
            MakeField(3, visibility: ProjectFieldVisibility.MasterOnly));
        var layer = new FieldLayerContainer(
            projectInfo,
            new Dictionary<int, string?> { { 1, "pub" }, { 2, "restricted" }, { 3, "secret" } });

        var visible = layer.VisibleFor(AccessArgumentsMaster);

        visible.LayerData.Count.ShouldBe(3);
        visible.ShouldBeSameAs(layer);
        layer.PublicOnly().LayerData.Count.ShouldBe(1);
    }

    [Fact]
    public void VisibleForApprovedPlayerShouldKeepPlayerVisibleFields()
    {
        var projectInfo = MakeProject(
            MakeField(1, visibility: ProjectFieldVisibility.PlayerAndMaster),
            MakeField(2, visibility: ProjectFieldVisibility.MasterOnly));
        var layer = new FieldLayerContainer(
            projectInfo,
            new Dictionary<int, string?> { { 1, "мне видно" }, { 2, "мастерское" } });

        var visible = layer.VisibleFor(AccessArgumentsPlayer);

        visible.LayerData.ShouldContainKey(new ProjectFieldIdentification(1, 1));
        visible.LayerData.ShouldNotContainKey(new ProjectFieldIdentification(1, 2));
    }

    [Fact]
    public void PublicOnlyShouldExcludeNonPublicFields()
    {
        var projectInfo = MakeProject(
            MakeField(1, visibility: ProjectFieldVisibility.Public),
            MakeField(2, visibility: ProjectFieldVisibility.MasterOnly));
        var layerData = new Dictionary<int, string?> { { 1, "public" }, { 2, "secret" } };

        var result = new FieldLayerContainer(projectInfo, layerData).PublicOnly();

        result.LayerData.Count.ShouldBe(1);
        result.LayerData.ShouldContainKey(new ProjectFieldIdentification(1, 1));
        result.LayerData.ShouldNotContainKey(new ProjectFieldIdentification(1, 2));
    }

    [Fact]
    public void PublicOnlyShouldExcludePlayerAndMasterFields()
    {
        var projectInfo = MakeProject(
            MakeField(1, visibility: ProjectFieldVisibility.Public),
            MakeField(2, visibility: ProjectFieldVisibility.PlayerAndMaster));
        var layerData = new Dictionary<int, string?> { { 1, "pub" }, { 2, "restricted" } };

        var result = new FieldLayerContainer(projectInfo, layerData).PublicOnly();

        result.LayerData.Count.ShouldBe(1);
        result.LayerData.ShouldContainKey(new ProjectFieldIdentification(1, 1));
    }

    [Fact]
    public void PublicOnlyShouldReturnEmptyWhenNoPublicFields()
    {
        var projectInfo = MakeProject(
            MakeField(1, visibility: ProjectFieldVisibility.MasterOnly));
        var layerData = new Dictionary<int, string?> { { 1, "secret" } };

        var result = new FieldLayerContainer(projectInfo, layerData).PublicOnly();

        result.LayerData.ShouldBeEmpty();
    }

    [Fact]
    public void PublicOnlyShouldPreserveValues()
    {
        var projectInfo = MakeProject(MakeField(1, visibility: ProjectFieldVisibility.Public));
        var layerData = new Dictionary<int, string?> { { 1, "hello" } };

        var result = new FieldLayerContainer(projectInfo, layerData).PublicOnly();

        result.LayerData[new ProjectFieldIdentification(1, 1)].Value.ShouldBe("hello");
    }

    [Fact]
    public void ShouldReturnNewInstanceWhenFiltering()
    {
        var projectInfo = MakeProject(
            MakeField(1, visibility: ProjectFieldVisibility.Public),
            MakeField(2, visibility: ProjectFieldVisibility.MasterOnly));
        var original = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "x" }, { 2, "y" } });

        var result = original.PublicOnly();

        result.ShouldNotBeSameAs(original);
    }

    [Fact]
    public void FilterByPredicate_KeepsOnlyMatchingFields()
    {
        var projectInfo = MakeProject(MakeField(1), MakeField(2));
        var original = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "x" }, { 2, null } });

        var result = original.FilterByPredicate(field => field.HasEditableValue);

        result.LayerData.Keys.ShouldBe([new ProjectFieldIdentification(1, 1)]);
        original.LayerData.Count.ShouldBe(2);
    }

    [Fact]
    public void FilterByPredicate_AllMatch_ReturnsSameInstance()
    {
        var original = new FieldLayerContainer(MakeProject(MakeField(1)), new Dictionary<int, string?> { { 1, "x" } });

        original.FilterByPredicate(_ => true).ShouldBeSameAs(original);
    }

    [Fact]
    public void WithValues_ReplacesAndAddsFields_WithoutChangingOriginal()
    {
        ProjectFieldInfo kept = MakeField(1), replaced = MakeField(2), added = MakeField(3);
        var projectInfo = MakeProject(kept, replaced, added);
        var original = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "x" }, { 2, "y" } });

        var result = original.WithValues([new FieldWithValue(replaced, "new"), new FieldWithValue(added, "z")]);

        result.LayerData.Values.Select(f => f.Value).ShouldBe(["x", "new", "z"]);
        original.LayerData.Values.Select(f => f.Value).ShouldBe(["x", "y"]);
    }

    [Fact]
    public void Except_KeepsFieldsWithDifferentValue()
    {
        var projectInfo = MakeProject(
            MakeField(1), MakeField(2), MakeField(3), MakeField(4), MakeField(5), MakeField(6), MakeField(7));
        var layer = new FieldLayerContainer(
            projectInfo,
            new Dictionary<int, string?> { { 1, "same" }, { 2, "new" }, { 3, null }, { 4, "added" }, { 5, null }, { 7, "" } });
        var other = new FieldLayerContainer(
            projectInfo,
            new Dictionary<int, string?> { { 1, "same" }, { 2, "old" }, { 3, "cleared" }, { 6, "only in other" } });

        var result = layer.Except(other);

        result.LayerData.Values.Select(f => (f.Field.Id.ProjectFieldId, f.Value))
            .ShouldBe([(2, "new"), (3, null), (4, "added"), (7, "")]);
    }

    [Theory]
    [InlineData(FieldBoundTo.Character, 1)]
    [InlineData(FieldBoundTo.Claim, 2)]
    public void BoundTo_KeepsOnlyFieldsOfThatKind(FieldBoundTo boundTo, int expectedFieldId)
    {
        var projectInfo = MakeProject(
            MakeField(1, boundTo: FieldBoundTo.Character),
            MakeField(2, boundTo: FieldBoundTo.Claim));
        var layer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "a" }, { 2, "b" } });

        layer.BoundTo(boundTo).LayerData.Keys.ShouldBe([new ProjectFieldIdentification(ProjectId, expectedFieldId)]);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("  ", null)]
    [InlineData("Мерлин", "Мерлин")]
    public void GetCharacterName_ReturnsFilledNameField(string? value, string? expected)
    {
        var nameField = MakeField(1);
        var projectInfo = Build(fields: [nameField, MakeField(2)], nameField: nameField.Id);
        var layer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, value }, { 2, "не имя" } });

        layer.GetCharacterName().ShouldBe(expected);
    }

    [Fact]
    public void GetCharacterName_NameFieldNotInLayer_ReturnsNull()
    {
        var nameField = MakeField(1);
        var projectInfo = Build(fields: [nameField], nameField: nameField.Id);

        FieldLayerContainer.Empty(projectInfo).GetCharacterName().ShouldBeNull();
    }

    [Fact]
    public void GetCharacterName_NameFieldNotConfigured_ReturnsNull()
        => new FieldLayerContainer(MakeProject(MakeField(1)), new Dictionary<int, string?> { { 1, "не имя" } })
            .GetCharacterName().ShouldBeNull();

    /// <summary>Пустое описание — не <c>null</c>: иначе очищенное поле не стёрло бы описание персонажа.</summary>
    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("**Маг**", "**Маг**")]
    public void GetCharacterDescription_ReturnsDescriptionField(string? value, string expected)
    {
        var descriptionField = MakeField(1, ProjectFieldType.Text);
        var projectInfo = Build(fields: [descriptionField, MakeField(2)], descriptionField: descriptionField.Id);
        var layer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, value }, { 2, "не описание" } });

        layer.GetCharacterDescription().ShouldNotBeNull().Value.ShouldBe(expected);
    }

    [Fact]
    public void GetCharacterDescription_DescriptionFieldNotInLayer_ReturnsEmptyString()
    {
        var descriptionField = MakeField(1, ProjectFieldType.Text);
        var projectInfo = Build(fields: [descriptionField], descriptionField: descriptionField.Id);

        FieldLayerContainer.Empty(projectInfo).GetCharacterDescription().ShouldNotBeNull().Value.ShouldBe("");
    }

    [Fact]
    public void GetCharacterDescription_DescriptionFieldNotConfigured_ReturnsNull()
        => new FieldLayerContainer(MakeProject(MakeField(1)), new Dictionary<int, string?> { { 1, "не описание" } })
            .GetCharacterDescription().ShouldBeNull();

    /// <summary>Группы вариантов: 11 → 101, 12 → 102, 13 — без группы; у мультивыбора 21 → 201, 22 → 202, 23 → 203.</summary>
    [Theory]
    [InlineData(null, null, new int[0])]
    [InlineData("11", null, new[] { 101 })]
    [InlineData("13", null, new int[0])]
    [InlineData(null, "21,23", new[] { 201, 203 })]
    [InlineData("12", "22", new[] { 102, 202 })]
    public void GetSpecialGroupsToApply_ReturnsGroupsOfSelectedVariants(string? dropdown, string? multiSelect, int[] expectedGroupIds)
    {
        var projectInfo = MakeProject(
            MakeField(1, ProjectFieldType.Dropdown, variants: [MakeVariant(1, 11, 101), MakeVariant(1, 12, 102), MakeVariant(1, 13, groupId: null)]),
            MakeField(2, ProjectFieldType.MultiSelect, variants: [MakeVariant(2, 21, 201), MakeVariant(2, 22, 202), MakeVariant(2, 23, 203)]));
        var layer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, dropdown }, { 2, multiSelect } });

        layer.GetSpecialGroupsToApply().ShouldBe(expectedGroupIds.Select(GroupId), ignoreOrder: true);
    }

    private static ProjectFieldVariant MakeVariant(int fieldId, int variantId, int? groupId)
        => new(
            new ProjectFieldVariantIdentification(ProjectId, fieldId, variantId),
            $"Variant{variantId}",
            Price: 0,
            IsPlayerSelectable: true,
            IsActive: true,
            groupId is int id ? GroupId(id) : null,
            Description: null,
            MasterDescription: null,
            ProgrammaticValue: null,
            WasEverUsed: false,
            $"Field{fieldId}");

    [Fact]
    public void ShouldKeepSameProjectInfo()
    {
        var projectInfo = MakeProject(MakeField(1, visibility: ProjectFieldVisibility.Public));
        var original = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "x" } });

        var result = original.PublicOnly();

        result.ProjectInfo.ShouldBeSameAs(projectInfo);
    }

    /// <summary>
    /// В этом формате значения лежат в базе, поэтому JSON записан буквально: проверка «записали и прочитали» не заметит,
    /// если запись и чтение изменятся одинаково.
    /// </summary>
    [Fact]
    public void ShouldSerializeToStoredFormat()
    {
        var projectInfo = MakeProject(MakeField(1), MakeField(2), MakeField(3), MakeField(4), MakeField(5));
        var container = new FieldLayerContainer(
            projectInfo,
            new Dictionary<int, string?> { { 1, "alpha" }, { 2, null }, { 3, "" }, { 4, " " }, { 5, "Да" } });

        container.SerializeFieldLayer().ShouldBe("""{"1":"alpha","5":"\u0414\u0430"}""");
    }

    /// <summary>Пара к <see cref="ShouldSerializeToStoredFormat"/>: в старых записях кириллица бывает и без экранирования.</summary>
    [Theory]
    [InlineData("""{"1":"\u0414\u0430"}""")]
    [InlineData("""{"1":"Да"}""")]
    public void ShouldDeserializeCyrillic(string json)
        => FieldLayerContainer.DeserializeFieldLayer(MakeProject(MakeField(1)), json)
            .LayerData.Values.ShouldHaveSingleItem().Value.ShouldBe("Да");

    [Fact]
    public void ShouldDeserializeValidJson()
    {
        var projectInfo = MakeProject(MakeField(1), MakeField(2));
        var json = """{"1":"alpha","2":"beta"}""";

        var container = FieldLayerContainer.DeserializeFieldLayer(projectInfo, json);

        container.LayerData.Count.ShouldBe(2);
        container.LayerData[new ProjectFieldIdentification(1, 1)].Value.ShouldBe("alpha");
        container.LayerData[new ProjectFieldIdentification(1, 2)].Value.ShouldBe("beta");
    }

    [Fact]
    public void ShouldDeserializeNullToEmpty()
    {
        var projectInfo = MakeProject(MakeField(1));

        var container = FieldLayerContainer.DeserializeFieldLayer(projectInfo, null);

        container.LayerData.ShouldBeEmpty();
    }

    [Fact]
    public void ShouldDeserializeEmptyStringToEmpty()
    {
        var projectInfo = MakeProject(MakeField(1));

        var container = FieldLayerContainer.DeserializeFieldLayer(projectInfo, "");

        container.LayerData.ShouldBeEmpty();
    }

    [Fact]
    public void ShouldThrowForUnknownFieldIdInDeserializedJson()
    {
        var projectInfo = MakeProject(MakeField(1));
        var json = """{"999":"ghost"}""";

        // Данные из БД: порча, а не «не найдено» — 500 в логе, а не тихий 404 (#6504).
        var ex = Should.Throw<InvalidOperationException>(() =>
            FieldLayerContainer.DeserializeFieldLayer(projectInfo, json));

        ex.InnerException.ShouldBeOfType<JoinRpgEntityNotFoundException>().Message.ShouldContain("999");
    }

    [Fact]
    public void ShouldDeserializeWithCheckboxValue()
    {
        var projectInfo = MakeProject(MakeField(1, ProjectFieldType.Checkbox));
        var json = """{"1":"on"}""";

        var container = FieldLayerContainer.DeserializeFieldLayer(projectInfo, json);

        var fwv = container.LayerData[new ProjectFieldIdentification(1, 1)];
        fwv.Value.ShouldBe("on");
        fwv.DisplayString.ShouldBe("☑️");
    }

    [Fact]
    public void ShouldThrowJsonExceptionForWhitespaceString()
    {
        var projectInfo = MakeProject(MakeField(1));

        Should.Throw<JsonException>(() =>
            FieldLayerContainer.DeserializeFieldLayer(projectInfo, "   "));
    }

    [Fact]
    public void ShouldDeserializeWithSingleField()
    {
        var projectInfo = MakeProject(MakeField(42, ProjectFieldType.String));
        var json = """{"42":"hello"}""";

        var container = FieldLayerContainer.DeserializeFieldLayer(projectInfo, json);

        container.LayerData.ShouldHaveSingleItem();
        container.LayerData[new ProjectFieldIdentification(1, 42)].Value.ShouldBe("hello");
    }

    [Fact]
    public void ShouldDeserializeAndPopulateFieldMetadata()
    {
        var projectInfo = MakeProject(MakeField(42, ProjectFieldType.String));
        var json = """{"42":"hello"}""";

        var container = FieldLayerContainer.DeserializeFieldLayer(projectInfo, json);

        var fwv = container.LayerData[new ProjectFieldIdentification(1, 42)];
        fwv.Field.Name.ShouldBe("Field42");
        fwv.Field.Type.ShouldBe(ProjectFieldType.String);
    }

    [Fact]
    public void GetSortedFieldsForViewShouldRespectCustomOrdering()
    {
        var projectInfo = MakeProject(
            "2,1",
            MakeField(1),
            MakeField(2));
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "a" }, { 2, "b" } });
        var layers = new CharacterFieldLayers(null, characterLayer, AccessArgumentsNone);

        var result = layers.GetSortedFieldsForView().ToList();

        result[0].Field.Id.ProjectFieldId.ShouldBe(2);
        result[1].Field.Id.ProjectFieldId.ShouldBe(1);
    }

    [Fact]
    public void GetSortedFieldsForViewShouldReturnAllFieldsWithValues()
    {
        var projectInfo = MakeProject(MakeField(1), MakeField(2));
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "a" }, { 2, "b" } });
        var layers = new CharacterFieldLayers(null, characterLayer, AccessArgumentsNone);

        var result = layers.GetSortedFieldsForView().ToList();

        result.Count.ShouldBe(2);
        result[0].Value.ShouldBe("a");
        result[1].Value.ShouldBe("b");
    }

    [Fact]
    public void GetSortedFieldsForViewShouldExcludeMasterOnlyForPlayer()
    {
        var projectInfo = MakeProject(
            MakeField(1, visibility: ProjectFieldVisibility.Public),
            MakeField(2, visibility: ProjectFieldVisibility.MasterOnly));
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "pub" }, { 2, "secret" } });
        var layers = new CharacterFieldLayers(null, characterLayer, AccessArgumentsPlayer);

        var result = layers.GetSortedFieldsForView().ToList();

        result.ShouldHaveSingleItem();
        result[0].Field.Id.ProjectFieldId.ShouldBe(1);
    }

    [Fact]
    public void GetSortedFieldsForViewShouldIncludeMasterOnlyForMaster()
    {
        var projectInfo = MakeProject(
            MakeField(1, visibility: ProjectFieldVisibility.Public),
            MakeField(2, visibility: ProjectFieldVisibility.MasterOnly));
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "pub" }, { 2, "secret" } });
        var layers = new CharacterFieldLayers(null, characterLayer, AccessArgumentsMaster);

        var result = layers.GetSortedFieldsForView().ToList();

        result.Count.ShouldBe(2);
    }

    [Fact]
    public void GetSortedFieldsForViewShouldIncludePlayerAndMasterFieldsForMaster()
    {
        var projectInfo = MakeProject(
            MakeField(1, visibility: ProjectFieldVisibility.PlayerAndMaster));
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "restricted" } });
        var layers = new CharacterFieldLayers(null, characterLayer, AccessArgumentsMaster);

        var result = layers.GetSortedFieldsForView().ToList();

        result.ShouldHaveSingleItem();
    }

    [Fact]
    public void GetSortedFieldsForViewShouldExcludeEmptyValueFields()
    {
        var projectInfo = MakeProject(MakeField(1));
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?>());
        var layers = new CharacterFieldLayers(null, characterLayer, AccessArgumentsNone);

        var result = layers.GetSortedFieldsForView().ToList();

        result.ShouldBeEmpty();
    }

    [Fact]
    public void GetSortedFieldsForViewShouldIncludeHeaderFields()
    {
        var projectInfo = MakeProject(MakeField(1, ProjectFieldType.Header));
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { });
        var layers = new CharacterFieldLayers(null, characterLayer, AccessArgumentsNone);

        var result = layers.GetSortedFieldsForView().ToList();

        result.ShouldHaveSingleItem();
    }

    [Fact]
    public void GetSortedFieldsForViewShouldReturnFieldsSortedById()
    {
        var projectInfo = MakeProject(MakeField(2), MakeField(1));
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "x" }, { 2, "y" } });
        var layers = new CharacterFieldLayers(null, characterLayer, AccessArgumentsNone);

        var result = layers.GetSortedFieldsForView().ToList();

        result[0].Field.Id.ProjectFieldId.ShouldBe(1);
        result[1].Field.Id.ProjectFieldId.ShouldBe(2);
    }

    [Fact]
    public void GetSortedFieldsForViewShouldPreferClaimLayerValue()
    {
        var projectInfo = MakeProject(MakeField(1));
        var claimLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "from-claim" } });
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "from-character" } });
        var layers = new CharacterFieldLayers(claimLayer, characterLayer, AccessArgumentsNone);

        var result = layers.GetSortedFieldsForView().ToList();

        result.ShouldHaveSingleItem();
        result[0].Value.ShouldBe("from-claim");
    }

    [Fact]
    public void GetSortedFieldsForViewShouldReturnEmptyWhenNoViewableFields()
    {
        var projectInfo = MakeProject(MakeField(1, visibility: ProjectFieldVisibility.MasterOnly));
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "secret" } });
        var layers = new CharacterFieldLayers(null, characterLayer, AccessArgumentsPlayer);

        var result = layers.GetSortedFieldsForView().ToList();

        result.ShouldBeEmpty();
    }

    [Fact]
    public void GetSortedFieldsForViewShouldWorkWithNullClaimLayer()
    {
        var projectInfo = MakeProject(MakeField(1));
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "val" } });
        var layers = new CharacterFieldLayers(null, characterLayer, AccessArgumentsNone);

        var result = layers.GetSortedFieldsForView().ToList();

        result.ShouldHaveSingleItem();
    }

    [Fact]
    public void GetSortedFieldsForViewShouldIncludeFieldBoundToClaimFromClaimLayer()
    {
        var projectInfo = MakeProject(MakeField(1, boundTo: FieldBoundTo.Claim));
        var claimLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "claim-val" } });
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?>());
        var layers = new CharacterFieldLayers(claimLayer, characterLayer, AccessArgumentsNone);

        var result = layers.GetSortedFieldsForView().ToList();

        result.ShouldHaveSingleItem();
        result[0].Value.ShouldBe("claim-val");
    }

    [Fact]
    public void GetSortedFieldsForViewShouldExcludeFieldBoundToClaimWhenClaimLayerNull()
    {
        var projectInfo = MakeProject(MakeField(1, boundTo: FieldBoundTo.Claim));
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?>());
        var layers = new CharacterFieldLayers(null, characterLayer, AccessArgumentsNone);

        var result = layers.GetSortedFieldsForView().ToList();

        result.ShouldBeEmpty();
    }

    [Fact]
    public void GetFromLayerShouldReturnValueForPublicFieldWithAnyAccess()
    {
        var projectInfo = MakeProject(MakeField(1, visibility: ProjectFieldVisibility.Public));
        var container = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "val" } });

        var result = container.GetFromLayer(new ProjectFieldIdentification(1, 1), AccessArgumentsNone);

        result.ShouldNotBeNull();
        result!.Value.ShouldBe("val");
    }

    [Fact]
    public void GetFromLayerShouldReturnNullForMasterOnlyFieldWithPlayerAccess()
    {
        var projectInfo = MakeProject(MakeField(1, visibility: ProjectFieldVisibility.MasterOnly));
        var container = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "secret" } });

        var result = container.GetFromLayer(new ProjectFieldIdentification(1, 1), AccessArgumentsPlayer);

        result.ShouldBeNull();
    }

    [Fact]
    public void GetFromLayerShouldReturnValueForMasterOnlyFieldWithMasterAccess()
    {
        var projectInfo = MakeProject(MakeField(1, visibility: ProjectFieldVisibility.MasterOnly));
        var container = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "secret" } });

        var result = container.GetFromLayer(new ProjectFieldIdentification(1, 1), AccessArgumentsMaster);

        result.ShouldNotBeNull();
        result!.Value.ShouldBe("secret");
    }

    [Fact]
    public void GetFromLayerShouldReturnNullForMissingField()
    {
        var projectInfo = MakeProject(MakeField(1));
        var container = new FieldLayerContainer(projectInfo, new Dictionary<int, string?>());

        var result = container.GetFromLayer(new ProjectFieldIdentification(1, 1), AccessArgumentsMaster);

        result.ShouldBeNull();
    }

    [Fact]
    public void GetFromLayerShouldReturnNullForPlayerAndMasterFieldWithNoAccess()
    {
        var projectInfo = MakeProject(MakeField(1, visibility: ProjectFieldVisibility.PlayerAndMaster));
        var container = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "restricted" } });

        var result = container.GetFromLayer(new ProjectFieldIdentification(1, 1), AccessArgumentsNone);

        result.ShouldBeNull();
    }

    [Fact]
    public void GetFromLayerShouldReturnValueForPlayerAndMasterFieldWithMasterAccess()
    {
        var projectInfo = MakeProject(MakeField(1, visibility: ProjectFieldVisibility.PlayerAndMaster));
        var container = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "restricted" } });

        var result = container.GetFromLayer(new ProjectFieldIdentification(1, 1), AccessArgumentsMaster);

        result.ShouldNotBeNull();
    }

    [Fact]
    public void GetFromLayerShouldReturnHeaderFieldWithNullValueWhenNotInLayer()
    {
        var projectInfo = MakeProject(MakeField(1, ProjectFieldType.Header));
        var container = new FieldLayerContainer(projectInfo, new Dictionary<int, string?>());

        var result = container.GetFromLayer(new ProjectFieldIdentification(1, 1), AccessArgumentsNone);

        result.ShouldNotBeNull();
        result!.Value.ShouldBeNull();
        result.Field.Type.ShouldBe(ProjectFieldType.Header);
    }

    [Fact]
    public void GetFromLayerShouldReturnNullForHeaderWithoutAccess()
    {
        var projectInfo = MakeProject(MakeField(1, ProjectFieldType.Header, visibility: ProjectFieldVisibility.MasterOnly));
        var container = new FieldLayerContainer(projectInfo, new Dictionary<int, string?>());

        var result = container.GetFromLayer(new ProjectFieldIdentification(1, 1), AccessArgumentsPlayer);

        result.ShouldBeNull();
    }

    /// <summary>
    /// Поля 1–4 — персонажа, 5 и 6 — заявки. Порядок полей проекта обратный: слой, собранный в порядке id или в порядке
    /// исходных слоёв, проверку не пройдёт.
    /// </summary>
    [Fact]
    public void GetMergedLayer_HasEveryFieldInProjectOrder_ClaimOverridesCharacter()
    {
        var layers = MakeLayersToMerge(new Dictionary<int, string?> { { 1, "claim" }, { 3, "claim" }, { 5, "claim" } });

        MergedValues(layers).ShouldBe([(6, null), (5, "claim"), (4, null), (3, "claim"), (2, "character"), (1, "claim")]);
    }

    [Fact]
    public void GetMergedLayer_WithoutClaim_LeavesClaimFieldsEmpty()
        => MergedValues(MakeLayersToMerge(claimData: null))
            .ShouldBe([(6, null), (5, null), (4, null), (3, null), (2, "character"), (1, "character")]);

    /// <summary>В слое персонажа есть и значение поля заявки (6) — в результат оно попадать не должно.</summary>
    private static CharacterFieldLayers MakeLayersToMerge(Dictionary<int, string?>? claimData)
    {
        var projectInfo = MakeProject(
            "6,5,4,3,2,1",
            MakeField(1), MakeField(2), MakeField(3), MakeField(4),
            MakeField(5, boundTo: FieldBoundTo.Claim), MakeField(6, boundTo: FieldBoundTo.Claim));

        return new CharacterFieldLayers(
            claimData is null ? null : new FieldLayerContainer(projectInfo, claimData),
            new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "character" }, { 2, "character" }, { 6, "character" } }),
            AccessArgumentsNone);
    }

    private static IEnumerable<(int FieldId, string? Value)> MergedValues(CharacterFieldLayers layers)
        => layers.GetMergedLayer().LayerData.Values.Select(f => (f.Field.Id.ProjectFieldId, f.Value));

    [Fact]
    public void GetAllFieldsForEditShouldReturnEntryForEveryField()
    {
        var projectInfo = MakeProject(MakeField(1), MakeField(2), MakeField(3));
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "a" } });
        var layers = new CharacterFieldLayers(null, characterLayer, AccessArgumentsNone);

        var result = layers.GetAllFieldsForEdit().ToList();

        result.Count.ShouldBe(3);
        result.Single(f => f.Field.Id.ProjectFieldId == 1).Value.ShouldBe("a");
        result.Single(f => f.Field.Id.ProjectFieldId == 2).Value.ShouldBeNull();
        result.Single(f => f.Field.Id.ProjectFieldId == 3).Value.ShouldBeNull();
    }

    [Fact]
    public void GetAllFieldsForEditShouldIncludeHeaderFields()
    {
        var projectInfo = MakeProject(MakeField(1, ProjectFieldType.Header));
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?>());
        var layers = new CharacterFieldLayers(null, characterLayer, AccessArgumentsNone);

        var result = layers.GetAllFieldsForEdit().ToList();

        result.ShouldHaveSingleItem();
        result[0].Field.Type.ShouldBe(ProjectFieldType.Header);
    }

    [Fact]
    public void GetAllFieldsForEditShouldPreferClaimLayerForCharacterBoundField()
    {
        var projectInfo = MakeProject(MakeField(1));
        var claimLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "from-claim" } });
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "from-character" } });
        var layers = new CharacterFieldLayers(claimLayer, characterLayer, AccessArgumentsNone);

        var result = layers.GetAllFieldsForEdit().ToList();

        result.ShouldHaveSingleItem();
        result[0].Value.ShouldBe("from-claim");
    }

    [Fact]
    public void GetAllFieldsForEditShouldFallBackToCharacterLayerForCharacterBoundField()
    {
        var projectInfo = MakeProject(MakeField(1));
        var claimLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?>());
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "from-character" } });
        var layers = new CharacterFieldLayers(claimLayer, characterLayer, AccessArgumentsNone);

        var result = layers.GetAllFieldsForEdit().ToList();

        result.ShouldHaveSingleItem();
        result[0].Value.ShouldBe("from-character");
    }

    [Fact]
    public void GetAllFieldsForEditShouldReadClaimBoundFieldOnlyFromClaimLayer()
    {
        var projectInfo = MakeProject(MakeField(1, boundTo: FieldBoundTo.Claim));
        var claimLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "claim-val" } });
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?>());
        var layers = new CharacterFieldLayers(claimLayer, characterLayer, AccessArgumentsNone);

        var result = layers.GetAllFieldsForEdit().ToList();

        result.ShouldHaveSingleItem();
        result[0].Value.ShouldBe("claim-val");
    }

    [Fact]
    public void GetAllFieldsForEditShouldReturnEmptyValueForClaimBoundFieldWhenNoClaimLayer()
    {
        var projectInfo = MakeProject(MakeField(1, boundTo: FieldBoundTo.Claim));
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?>());
        var layers = new CharacterFieldLayers(null, characterLayer, AccessArgumentsNone);

        var result = layers.GetAllFieldsForEdit().ToList();

        result.ShouldHaveSingleItem();
        result[0].Value.ShouldBeNull();
    }

    [Fact]
    public void GetAllFieldsForEditShouldNotFilterByViewAccess()
    {
        var projectInfo = MakeProject(MakeField(1, visibility: ProjectFieldVisibility.MasterOnly));
        var characterLayer = new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { { 1, "secret" } });
        var layers = new CharacterFieldLayers(null, characterLayer, AccessArgumentsPlayer);

        var result = layers.GetAllFieldsForEdit().ToList();

        result.ShouldHaveSingleItem();
        result[0].Value.ShouldBe("secret");
    }
}
