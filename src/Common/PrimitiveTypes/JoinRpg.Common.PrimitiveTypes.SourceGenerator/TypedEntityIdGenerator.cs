using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace JoinRpg.Common.PrimitiveTypes.SourceGenerator;

[Generator]
public class TypedEntityIdGenerator : IIncrementalGenerator
{
    private const string AttributeFullName = "JoinRpg.Common.PrimitiveTypes.TypedEntityIdAttribute";


    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var records = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                AttributeFullName,
                predicate: static (node, _) =>
                    node is RecordDeclarationSyntax r && r.ParameterList != null,
                transform: static (ctx, _) => GetTypeInfo(ctx))
            .Where(static t => t is not null)
            .Select(static (t, _) => t!);

        context.RegisterSourceOutput(records, static (ctx, info) =>
            ctx.AddSource($"{info.FullTypeName}.TypedEntityId.g.cs", GenerateCode(info)));
    }

    private static TypeGenerationInfo? GetTypeInfo(GeneratorAttributeSyntaxContext ctx)
    {
        if (ctx.TargetNode is not RecordDeclarationSyntax recordDecl ||
            ctx.TargetSymbol is not INamedTypeSymbol typeSymbol)
        {
            return null;
        }


        var attrData = ctx.Attributes.FirstOrDefault();
        if (attrData == null)
        {
            return null;
        }

        // Извлекаем свойства атрибута
        string? shortName = null;
        var additionalPrefixes = new List<string>();
        bool allowNonPositive = false;

        foreach (var namedArg in attrData.NamedArguments)
        {
            if (namedArg.Key == "ShortName" && namedArg.Value.Value is string sn)
            {
                shortName = sn;
            }
            else if (namedArg.Key == "AdditionalPrefixes" && !namedArg.Value.IsNull)
            {
                foreach (var v in namedArg.Value.Values)
                {
                    if (v.Value is string s)
                    {
                        additionalPrefixes.Add(s);
                    }
                }
            }
            else if (namedArg.Key == "AllowNonPositive" && namedArg.Value.Value is bool anp)
            {
                allowNonPositive = anp;
            }
        }

        // ShortName по умолчанию: TypeName минус суффикс "Identification" плюс суффикс "Id"
        const string identSuffix = "Identification";
        shortName ??= typeSymbol.Name.EndsWith(identSuffix)
            ? typeSymbol.Name.Substring(0, typeSymbol.Name.Length - identSuffix.Length) + "Id"
            : typeSymbol.Name;

        // Авто-добавляем ShortName без суффикса "Id" как дополнительный префикс
        const string idSuffix = "Id";
        if (shortName.EndsWith(idSuffix) && shortName.Length > idSuffix.Length)
        {
            var autoPrefix = shortName.Substring(0, shortName.Length - idSuffix.Length);
            if (!additionalPrefixes.Contains(autoPrefix))
            {
                additionalPrefixes.Insert(0, autoPrefix);
            }
        }

        // Получаем параметры основного конструктора из синтаксиса
        if (recordDecl.ParameterList == null)
        {
            return null;
        }

        var paramList = recordDecl.ParameterList.Parameters;

        if (paramList.Count == 0)
        {
            return null;
        }

        // Определяем типы параметров через семантическую модель
        var parameters = new List<ParameterInfo>();
        foreach (var param in paramList)
        {
            if (param.Type == null)
            {
                continue;
            }

            var typeInfo = ctx.SemanticModel.GetTypeInfo(param.Type);
            var paramTypeSymbol = typeInfo.Type as INamedTypeSymbol;
            if (paramTypeSymbol == null)
            {
                continue;
            }

            var paramKind = ClassifyParamType(paramTypeSymbol, ctx.SemanticModel.Compilation);
            if (paramKind == ParamKind.Unknown)
            {
                // Неизвестный тип — не можем сгенерировать код
                return null;
            }
            parameters.Add(new ParameterInfo(param.Identifier.Text, paramTypeSymbol, paramKind));
        }

        if (parameters.Count == 0)
        {
            return null;
        }

        // Вычисляем плоские листовые выражения (leaf int expressions)
        var flatLeaves = ComputeFlatLeaves(parameters, ctx.SemanticModel.Compilation);
        if (flatLeaves == null)
        {
            return null;
        }

        // Определяем пространство имён
        var ns = typeSymbol.ContainingNamespace.IsGlobalNamespace
            ? null
            : typeSymbol.ContainingNamespace.ToDisplayString();

        // long поддерживается только для простого случая: единственный параметр без вложенности.
        // Комбинации long с несколькими leaf-ами не поддерживаем — IdentificationParseHelper.SplitIdentifier
        // делит и по '-', что для отрицательного long-листа среди нескольких частей даёт неверный результат.
        if (parameters.Any(p => p.Kind == ParamKind.Long) && parameters.Count != 1)
        {
            return null;
        }

        // Последний числовой (int/long) параметр (для IComparable и Id)
        string? lastNumericParamName = null;
        string numericTypeKeyword = "int";
        for (int i = parameters.Count - 1; i >= 0; i--)
        {
            if (parameters[i].Kind == ParamKind.Int || parameters[i].Kind == ParamKind.Long)
            {
                lastNumericParamName = parameters[i].Name;
                numericTypeKeyword = parameters[i].Kind == ParamKind.Long ? "long" : "int";
                break;
            }
        }
        if (lastNumericParamName == null)
        {
            return null;
        }

        // Информация о параметрах конструктора с количеством листьев для каждого
        var primaryParams = BuildPrimaryParamInfos(parameters, ctx.SemanticModel.Compilation);

        // Вычисляем вложенные свойства через раскручивание цепочки первых параметров NestedEntityId
        var nestedProperties = ComputeNestedProperties(typeSymbol, parameters, ctx.SemanticModel.Compilation);

        // Позиционные параметры, закрывающие абстрактное get-only свойство базового record. Компилятор сам
        // такое свойство не переопределит (синтезирует его с init, а у базового init нет — CS0546),
        // поэтому объявляем его явно, с инициализацией из параметра основного конструктора. С init
        // (или set) в базе компилятор справляется сам — тогда не вмешиваемся, иначе init останется
        // нереализованным (CS0534).
        var positionalOverrides = parameters
            .Where(p => FindBaseProperty(typeSymbol, p.Name) is { IsAbstract: true, SetMethod: null }
                && !HasHandWrittenProperty(typeSymbol, p.Name))
            .Select(p => new PositionalOverrideInfo(
                p.Name,
                p.TypeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)))
            .ToList();

        return new TypeGenerationInfo(
            FullTypeName: $"{(ns != null ? ns + "." : "")}{typeSymbol.Name}",
            Namespace: ns,
            TypeName: typeSymbol.Name,
            ShortName: shortName,
            AdditionalPrefixes: additionalPrefixes.ToArray(),
            SkipComparable: HasHandWrittenCompareTo(typeSymbol),
            FlatLeafExpressions: flatLeaves,
            LastIntParamName: lastNumericParamName,
            NumericTypeKeyword: numericTypeKeyword,
            AllowNonPositive: allowNonPositive,
            PrimaryParams: primaryParams,
            NestedProperties: nestedProperties,
            IdIsOverride: IsOverridable(FindBaseProperty(typeSymbol, "Id")),
            PositionalOverrides: positionalOverrides
        );
    }

    /// <summary>
    /// Ищет свойство <paramref name="name"/> вверх по цепочке базовых типов — ближайшее объявление.
    /// </summary>
    private static IPropertySymbol? FindBaseProperty(INamedTypeSymbol type, string name)
    {
        for (var baseType = type.BaseType; baseType != null; baseType = baseType.BaseType)
        {
            var property = baseType.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault();
            if (property != null)
            {
                return property;
            }
        }
        return null;
    }

    /// <summary>
    /// Генерируемое свойство с этим именем должно его переопределить: иначе оно скроет базовое,
    /// а абстрактное останется нереализованным (CS0534).
    /// </summary>
    private static bool IsOverridable(IPropertySymbol? baseProperty)
        => baseProperty is { IsSealed: false } && (baseProperty.IsAbstract || baseProperty.IsVirtual || baseProperty.IsOverride);

    /// <summary>
    /// Объявлено ли свойство в исходнике типа вручную. По синтаксису, а не по символу: позиционное
    /// свойство, которое компилятор не смог синтезировать, в символах тоже есть.
    /// </summary>
    private static bool HasHandWrittenProperty(INamedTypeSymbol type, string name)
        => type.GetMembers(name).OfType<IPropertySymbol>()
            .Any(p => p.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is PropertyDeclarationSyntax));

    /// <summary>
    /// Раскручивает цепочку первых параметров NestedEntityId и собирает свойства для генерации.
    /// Например, для ForumCommentIdentification(ForumThreadIdentification ThreadId, ...) генерирует
    /// ProjectId => ThreadId.ProjectId, следуя по цепочке первых параметров.
    /// Свойства, уже объявленные вручную в типе, пропускаются (но цепочка продолжается).
    /// </summary>
    private static List<NestedPropertyInfo> ComputeNestedProperties(
        INamedTypeSymbol currentType,
        List<ParameterInfo> parameters,
        Compilation compilation)
    {
        var result = new List<NestedPropertyInfo>();

        if (parameters.Count == 0 || parameters[0].Kind != ParamKind.NestedEntityId)
        {
            return result;
        }

        var currentTypeSym = parameters[0].TypeSymbol;
        var accessor = parameters[0].Name;

        while (true)
        {
            var ctor = FindPrimaryConstructor(currentTypeSym);
            if (ctor == null || ctor.Parameters.Length == 0)
            {
                break;
            }

            var firstInner = ctor.Parameters[0];
            if (firstInner.Type is not INamedTypeSymbol firstInnerType)
            {
                break;
            }

            var firstInnerKind = ClassifyParamType(firstInnerType, compilation);
            if (firstInnerKind != ParamKind.NestedEntityId)
            {
                break;
            }

            var propName = firstInner.Name;
            var innerAccessor = $"{accessor}.{propName}";

            // Генерируем свойство только если оно не объявлено вручную
            if (!currentType.GetMembers(propName).OfType<IPropertySymbol>()
                .Any(p => !p.IsImplicitlyDeclared))
            {
                result.Add(new NestedPropertyInfo(propName, firstInnerType.Name, innerAccessor,
                    IsOverride: IsOverridable(FindBaseProperty(currentType, propName))));
            }

            // Продолжаем цепочку вне зависимости от того, сгенерировали ли свойство
            currentTypeSym = firstInnerType;
            accessor = innerAccessor;
        }

        return result;
    }

    private static IReadOnlyList<PrimaryParamInfo> BuildPrimaryParamInfos(
        List<ParameterInfo> parameters, Compilation compilation)
    {
        var result = new List<PrimaryParamInfo>();
        foreach (var param in parameters)
        {
            var leaves = GetLeafExpressions(param.Name, param.TypeSymbol, param.Kind, compilation);
            int leafCount = leaves?.Count ?? 1;
            result.Add(new PrimaryParamInfo(
                Name: param.Name,
                TypeName: param.TypeSymbol.Name,
                Kind: param.Kind,
                LeafCount: leafCount));
        }
        return result;
    }

    private static List<string>? ComputeFlatLeaves(
        List<ParameterInfo> parameters, Compilation compilation)
    {
        var result = new List<string>();
        foreach (var param in parameters)
        {
            var leaves = GetLeafExpressions(param.Name, param.TypeSymbol, param.Kind, compilation);
            if (leaves == null)
            {
                return null;
            }

            result.AddRange(leaves);
        }
        return result;
    }

    private static List<string>? GetLeafExpressions(
        string accessor, INamedTypeSymbol type, ParamKind kind, Compilation compilation)
    {
        switch (kind)
        {
            case ParamKind.Int:
            case ParamKind.Long:
                return new List<string> { accessor };
            case ParamKind.NestedEntityId:
                return ExpandNestedType(accessor, type, compilation);
            default:
                return null;
        }
    }

    private static List<string>? ExpandNestedType(
        string accessor, INamedTypeSymbol type, Compilation compilation)
    {
        // Ищем основной конструктор вложенного типа по [JsonConstructor]
        var primaryCtor = FindPrimaryConstructor(type);
        if (primaryCtor == null)
        {
            return null;
        }

        var result = new List<string>();
        foreach (var param in primaryCtor.Parameters)
        {
            var paramType = param.Type as INamedTypeSymbol;
            if (paramType == null)
            {
                return null;
            }

            var paramKind = ClassifyParamType(paramType, compilation);
            if (paramKind == ParamKind.Unknown)
            {
                return null;
            }

            var fullAccessor = $"{accessor}.{param.Name}";

            var leaves = GetLeafExpressions(fullAccessor, paramType, paramKind, compilation);
            if (leaves == null)
            {
                return null;
            }

            result.AddRange(leaves);
        }
        return result;
    }

    /// <summary>
    /// Находит основной (позиционный) конструктор record-типа — тот, что объявлен в списке параметров
    /// record-декларации (record Foo(T1 P1, T2 P2)). Определяется по синтаксису, а не по атрибуту:
    /// список имён параметров основного конструктора всегда совпадает с именами параметров record-декларации
    /// (PascalCase, т.к. это имена генерируемых свойств), тогда как доп. конструктор с плоскими int-параметрами,
    /// который генерирует сам этот генератор, использует lowerCamelCase-имена — совпадения не будет.
    /// </summary>
    private static IMethodSymbol? FindPrimaryConstructor(INamedTypeSymbol type)
    {
        var recordDecl = type.DeclaringSyntaxReferences
            .Select(r => r.GetSyntax())
            .OfType<RecordDeclarationSyntax>()
            .FirstOrDefault(r => r.ParameterList != null);

        if (recordDecl?.ParameterList == null)
        {
            return null;
        }

        var paramNames = recordDecl.ParameterList.Parameters.Select(p => p.Identifier.Text).ToArray();

        return type.InstanceConstructors.FirstOrDefault(c =>
            c.Parameters.Length == paramNames.Length &&
            c.Parameters.Select(p => p.Name).SequenceEqual(paramNames));
    }

    /// <summary>Проверяет, есть ли в типе hand-written реализация CompareTo (включая explicit interface implementations).</summary>
    private static bool HasHandWrittenCompareTo(INamedTypeSymbol typeSymbol)
    {
        return typeSymbol.GetMembers()
            .OfType<IMethodSymbol>()
            .Where(m => !m.IsImplicitlyDeclared)
            .Any(m =>
                (m.Name == "CompareTo" && m.Parameters.Length == 1) ||
                m.ExplicitInterfaceImplementations.Any(ei => ei.Name == "CompareTo"));
    }

    private static ParamKind ClassifyParamType(INamedTypeSymbol type, Compilation compilation)
    {
        if (type.SpecialType == SpecialType.System_Int32)
        {
            return ParamKind.Int;
        }

        if (type.SpecialType == SpecialType.System_Int64)
        {
            return ParamKind.Long;
        }

        // Тип помечен [TypedEntityId] — это вложенный типизированный Id
        if (type.GetAttributes().Any(a => a.AttributeClass?.Name == "TypedEntityIdAttribute"))
        {
            return ParamKind.NestedEntityId;
        }

        // Проверяем реализацию IProjectEntityId в уже скомпилированном коде
        var iProjectEntityIdType = compilation.GetTypeByMetadataName("JoinRpg.PrimitiveTypes.IProjectEntityId");
        if (iProjectEntityIdType != null &&
            type.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, iProjectEntityIdType)))
        {
            return ParamKind.NestedEntityId;
        }

        return ParamKind.Unknown;
    }

    /// <summary>Преобразует leaf-выражение в имя параметра конструктора.</summary>
    private static string LeafToParamName(string leafExpr)
    {
        // Берём последний компонент пути (после последней точки)
        int dotIdx = leafExpr.LastIndexOf('.');
        string lastComp = dotIdx >= 0 ? leafExpr.Substring(dotIdx + 1) : leafExpr;
        // Делаем первую букву строчной
        return char.ToLower(lastComp[0]) + lastComp.Substring(1);
    }

    /// <summary>
    /// Строит выражение для реконструкции параметра из листовых int-значений.
    /// </summary>
    private static string BuildReconstructExpression(PrimaryParamInfo param, string[] leafParamNames)
    {
        return param.Kind switch
        {
            ParamKind.Int => leafParamNames[0],
            ParamKind.Long => leafParamNames[0],
            // Для NestedEntityId: new NT(leaf1, leaf2, ...) — C# выбирает нужный конструктор по типу leaf1
            ParamKind.NestedEntityId => $"new {param.TypeName}({string.Join(", ", leafParamNames)})",
            _ => "/* Ошибка: неизвестный тип параметра */"
        };
    }

    private static string GenerateCode(TypeGenerationInfo info)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("using System;");
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine("using System.Diagnostics.CodeAnalysis;");
        sb.AppendLine("using System.Linq;");
        sb.AppendLine("using JoinRpg.Common.PrimitiveTypes;");
        sb.AppendLine();

        if (info.Namespace != null)
        {
            sb.AppendLine($"namespace {info.Namespace};");
            sb.AppendLine();
        }

        // Генерируемые интерфейсы
        var interfaces = new List<string>
        {
            $"ISpanParsable<{info.TypeName}>",
            $"ITypedEntityId<{info.TypeName}>",
        };
        if (!info.SkipComparable)
        {
            interfaces.Add($"IComparable<{info.TypeName}>");
        }
        // Не составные id (единственный числовой параметр) можно обобщённо смаппить на колонку БД —
        // см. IEntityId<TSelf,TValue> в JoinRpg.Common.PrimitiveTypes и generic ValueConverter в
        // JoinRpg.Common.EntityFrameworkCore.
        if (info.PrimaryParams.Count == 1)
        {
            interfaces.Add($"IEntityId<{info.TypeName}, {info.NumericTypeKeyword}>");
        }

        sb.AppendLine($"[global::System.Text.Json.Serialization.JsonConverter(typeof(global::JoinRpg.Common.PrimitiveTypes.TypedEntityIdJsonConverter<{info.TypeName}>))]");
        sb.AppendLine($"[global::System.ComponentModel.TypeConverter(typeof(global::JoinRpg.Common.PrimitiveTypes.TypedEntityIdTypeConverter<{info.TypeName}>))]");
        sb.AppendLine($"public partial record {info.TypeName} : {string.Join(", ", interfaces)}");
        sb.AppendLine("{");

        // Свойство Id — генерируется безусловно для всех TypedEntityId
        sb.AppendLine($"    /// <summary>Номер сущности, то же, что <see cref=\"{info.LastIntParamName}\"/>.</summary>");
        sb.AppendLine($"    public {Override(info.IdIsOverride)}{info.NumericTypeKeyword} Id => {info.LastIntParamName};");
        sb.AppendLine();

        foreach (var positional in info.PositionalOverrides)
        {
            sb.AppendLine($"    /// <summary>То же, что параметр <c>{positional.Name}</c> основного конструктора.</summary>");
            sb.AppendLine($"    public override {positional.TypeName} {positional.Name} {{ get; }} = {positional.Name};");
            sb.AppendLine();
        }

        // Неявное преобразование к числовому типу — только для не составных id (ровно одно свойство)
        if (info.PrimaryParams.Count == 1)
        {
            sb.AppendLine("    /// <summary>Неявно приводит идентификатор к его номеру <see cref=\"Id\"/>.</summary>");
            sb.AppendLine($"    public static implicit operator {info.NumericTypeKeyword}({info.TypeName} self) => self.{info.LastIntParamName};");
            sb.AppendLine();
        }

        // Вложенные свойства, полученные раскручиванием цепочки первых параметров NestedEntityId
        foreach (var nestedProp in info.NestedProperties)
        {
            sb.AppendLine($"    /// <summary>Идентификатор внешней сущности, то же, что <c>{nestedProp.Accessor}</c>.</summary>");
            sb.AppendLine($"    public {Override(nestedProp.IsOverride)}{nestedProp.PropTypeName} {nestedProp.PropName} => {nestedProp.Accessor};");
            sb.AppendLine();
        }

        // ToString
        var toStringBody = string.Join("-", info.FlatLeafExpressions.Select(e => $"{{{e}}}"));
        sb.AppendLine($"    /// <summary>Строка вида <c>{info.ShortName}(…)</c>; её разбирает <see cref=\"Parse(string, System.IFormatProvider)\"/>.</summary>");
        sb.AppendLine($"    public override string ToString() => $\"{info.ShortName}({toStringBody})\";");
        sb.AppendLine();

        // IComparable<T>
        if (!info.SkipComparable)
        {
            sb.AppendLine("    /// <inheritdoc/>");
            sb.AppendLine($"    public int CompareTo({info.TypeName}? other)");
            sb.AppendLine($"        => Comparer<{info.NumericTypeKeyword}>.Default.Compare({info.LastIntParamName}, other?.{info.LastIntParamName} ?? -1);");
            sb.AppendLine();
        }

        // Листовые имена параметров для конструкторов
        var leafParamNames = info.FlatLeafExpressions.Select(LeafToParamName).ToList();
        int leafCount = leafParamNames.Count;

        // Конструктор с плоскими int-параметрами (для всех типов с 2+ листьями)
        if (leafCount >= 2)
        {
            var intParams = string.Join(", ", leafParamNames.Select(n => $"int {n}"));
            var ctorArgs = BuildConstructorArgs(info.PrimaryParams, leafParamNames);
            sb.AppendLine("    /// <summary>Создаёт идентификатор из номеров всех уровней вложенности, от внешнего к своему.</summary>");
            sb.AppendLine($"    public {info.TypeName}({intParams})");
            sb.AppendLine($"        : this({ctorArgs}) {{ }}");
            sb.AppendLine();
        }

        // Метод FromOptional — все параметры nullable
        GenerateFromOptional(sb, info);

        // Метод FromOptional(firstLeaf, int?) — для (NestedEntityId с 1 листом, int) типов
        if (info.PrimaryParams.Count == 2 &&
            info.PrimaryParams[0].Kind == ParamKind.NestedEntityId &&
            info.PrimaryParams[0].LeafCount == 1 &&
            info.PrimaryParams[1].Kind == ParamKind.Int)
        {
            var entityParam = info.PrimaryParams[1].Name;
            var entityParamLower = char.ToLower(entityParam[0]) + entityParam.Substring(1);
            var firstLeafParamName = leafParamNames[0];
            sb.AppendLine($"    /// <summary>Создаёт идентификатор; если <paramref name=\"{entityParamLower}\"/> равен null или -1, возвращает null.</summary>");
            sb.AppendLine($"    public static {info.TypeName}? FromOptional(int {firstLeafParamName}, int? {entityParamLower})");
            sb.AppendLine($"        => {entityParamLower} is not null && {entityParamLower} != -1 ? new {info.TypeName}({firstLeafParamName}, {entityParamLower}.Value) : null;");
            sb.AppendLine();
        }

        // Метод FromList — для типов с 2 параметрами, где последний int
        if (info.PrimaryParams.Count == 2 &&
            info.PrimaryParams[1].Kind == ParamKind.Int)
        {
            var firstParamTypeName = info.PrimaryParams[0].TypeName;
            var firstParamVarName = char.ToLower(info.PrimaryParams[0].Name[0]) + info.PrimaryParams[0].Name.Substring(1);
            sb.AppendLine($"    /// <summary>Создаёт идентификаторы с номерами из <paramref name=\"list\"/> внутри <paramref name=\"{firstParamVarName}\"/>.</summary>");
            sb.AppendLine($"    public static IEnumerable<{info.TypeName}> FromList(IEnumerable<int> list, {firstParamTypeName} {firstParamVarName})");
            sb.AppendLine($"        => list.Select(id => new {info.TypeName}({firstParamVarName}, id));");
            sb.AppendLine();
        }

        // Реализация ISpanParsable<T>
        GenerateISpanParsable(sb, info, leafParamNames);

        // Реализация ITypedEntityId<T>
        GenerateExactParsing(sb, info, leafCount);

        sb.AppendLine("}");
        return sb.ToString();
    }

    private static string Override(bool isOverride) => isOverride ? "override " : "";

    private static string BuildConstructorArgs(
        IReadOnlyList<PrimaryParamInfo> primaryParams, List<string> leafParamNames)
    {
        var args = new List<string>();
        int leafIdx = 0;
        foreach (var param in primaryParams)
        {
            var paramLeaves = leafParamNames.Skip(leafIdx).Take(param.LeafCount).ToArray();
            leafIdx += param.LeafCount;
            args.Add(BuildReconstructExpression(param, paramLeaves));
        }
        return string.Join(", ", args);
    }

    private static void GenerateFromOptional(StringBuilder sb, TypeGenerationInfo info)
    {
        // Строим параметры: int → int?, остальные reference types → T?
        var optParams = new List<string>();
        var nullChecks = new List<string>();
        var ctorArgs = new List<string>();

        foreach (var param in info.PrimaryParams)
        {
            var paramNameLower = char.ToLower(param.Name[0]) + param.Name.Substring(1);
            if (param.Kind == ParamKind.Int)
            {
                optParams.Add($"int? {paramNameLower}");
                nullChecks.Add($"{paramNameLower} is not null");
                ctorArgs.Add($"{paramNameLower}.Value");
            }
            else if (param.Kind == ParamKind.Long)
            {
                optParams.Add($"long? {paramNameLower}");
                nullChecks.Add($"{paramNameLower} is not null");
                ctorArgs.Add($"{paramNameLower}.Value");
            }
            else
            {
                // NestedEntityId — reference type, nullable через ?
                optParams.Add($"{param.TypeName}? {paramNameLower}");
                nullChecks.Add($"{paramNameLower} is not null");
                ctorArgs.Add(paramNameLower);
            }
        }

        var paramsStr = string.Join(", ", optParams);
        var checksStr = string.Join(" && ", nullChecks);
        var argsStr = string.Join(", ", ctorArgs);

        // Единственный параметр — это ровно сигнатура IEntityId<TSelf,TValue>.FromOptional(TValue?):
        // null на входе даёт null на выходе, не-null даёт не-null. Для составных id (несколько параметров)
        // атрибут не ставим — там nullability результата это AND нескольких параметров, одним именем не выразить.
        if (info.PrimaryParams.Count == 1)
        {
            var soleParamName = char.ToLower(info.PrimaryParams[0].Name[0]) + info.PrimaryParams[0].Name.Substring(1);
            sb.AppendLine($"    /// <summary>Создаёт идентификатор; если <paramref name=\"{soleParamName}\"/> равен null, возвращает null.</summary>");
            sb.AppendLine($"    [return: NotNullIfNotNull(nameof({soleParamName}))]");
        }
        else
        {
            sb.AppendLine("    /// <summary>Создаёт идентификатор; если хотя бы один параметр null, возвращает null.</summary>");
        }
        sb.AppendLine($"    public static {info.TypeName}? FromOptional({paramsStr})");
        sb.AppendLine($"        => {checksStr} ? new {info.TypeName}({argsStr}) : null;");
        sb.AppendLine();
    }

    private static void GenerateISpanParsable(
        StringBuilder sb, TypeGenerationInfo info, List<string> leafParamNames)
    {
        int leafCount = leafParamNames.Count;

        // Строим массив префиксов
        var prefixes = new List<string> { $"\"{info.ShortName}\"", $"nameof({info.TypeName})" };
        foreach (var ap in info.AdditionalPrefixes)
        {
            prefixes.Add($"\"{ap}\"");
        }

        var prefixesStr = string.Join(", ", prefixes);

        // Выбираем нужный TryParseN и аргументы для конструктора
        string tryParseCall;
        string constructorArgs;

        if (leafCount == 1 && info.NumericTypeKeyword == "long")
        {
            tryParseCall = $"IdentificationParseHelper.TryParse1Long(value, provider, {(info.AllowNonPositive ? "true" : "false")}, [{prefixesStr}])";
            constructorArgs = "parsed.Value";
        }
        else if (leafCount == 1)
        {
            tryParseCall = $"IdentificationParseHelper.TryParse1(value, provider, [{prefixesStr}])";
            constructorArgs = "parsed.Value";
        }
        else if (leafCount == 2)
        {
            tryParseCall = $"IdentificationParseHelper.TryParse2(value, provider, [{prefixesStr}])";
            constructorArgs = "parsed.Value.i1, parsed.Value.i2";
        }
        else if (leafCount == 3)
        {
            tryParseCall = $"IdentificationParseHelper.TryParse3(value, provider, [{prefixesStr}])";
            constructorArgs = "parsed.Value.i1, parsed.Value.i2, parsed.Value.i3";
        }
        else if (leafCount == 4)
        {
            tryParseCall = $"IdentificationParseHelper.TryParse4(value, provider, [{prefixesStr}])";
            constructorArgs = "parsed.Value.i1, parsed.Value.i2, parsed.Value.i3, parsed.Value.i4";
        }
        else
        {
            // Не поддерживается — выдаём ошибку компиляции
            sb.AppendLine($"    // ОШИБКА: не поддерживается количество листьев {leafCount}");
            return;
        }

        sb.AppendLine("    /// <inheritdoc/>");
        sb.AppendLine($"    public static {info.TypeName} Parse(ReadOnlySpan<char> value, IFormatProvider? provider)");
        sb.AppendLine($"        => TryParse(value, provider, out var result) ? result : throw new ArgumentException(\"Could not parse supplied value.\", nameof(value));");
        sb.AppendLine();
        sb.AppendLine("    /// <inheritdoc/>");
        sb.AppendLine($"    public static {info.TypeName} Parse(string value, IFormatProvider? provider)");
        sb.AppendLine($"        => TryParse(value.AsSpan(), provider, out var result) ? result : throw new ArgumentException(\"Could not parse supplied value.\", nameof(value));");
        sb.AppendLine();
        sb.AppendLine($"    static bool IParsable<{info.TypeName}>.TryParse([NotNullWhen(true)] string? value, IFormatProvider? provider, [MaybeNullWhen(false)] out {info.TypeName} result)");
        sb.AppendLine($"        => TryParse(value.AsSpan(), provider, out result);");
        sb.AppendLine();
        sb.AppendLine("    /// <inheritdoc/>");
        sb.AppendLine($"    public static bool TryParse(ReadOnlySpan<char> value, IFormatProvider? provider, [MaybeNullWhen(false)] out {info.TypeName} result)");
        sb.AppendLine("    {");
        sb.AppendLine($"        var parsed = {tryParseCall};");
        sb.AppendLine("        if (parsed != null)");
        sb.AppendLine("        {");
        sb.AppendLine($"            result = new {info.TypeName}({constructorArgs});");
        sb.AppendLine("            return true;");
        sb.AppendLine("        }");
        sb.AppendLine("        result = null;");
        sb.AppendLine("        return false;");
        sb.AppendLine("    }");
    }

    private static void GenerateExactParsing(StringBuilder sb, TypeGenerationInfo info, int leafCount)
    {
        sb.AppendLine();
        sb.AppendLine("    /// <inheritdoc/>");
        sb.AppendLine($"    public static string ExactPattern => @\"{BuildExactPattern(info, leafCount)}\";");
        sb.AppendLine();
        sb.AppendLine("    /// <inheritdoc/>");
        sb.AppendLine($"    public static bool TryParseExact(ReadOnlySpan<char> value, [MaybeNullWhen(false)] out {info.TypeName} result)");
        sb.AppendLine("    {");
        sb.AppendLine("        if (TryParse(value, null, out result) && value.SequenceEqual(result.ToString()))");
        sb.AppendLine("        {");
        sb.AppendLine("            return true;");
        sb.AppendLine("        }");
        sb.AppendLine("        result = null;");
        sb.AppendLine("        return false;");
        sb.AppendLine("    }");
    }

    /// <summary>
    /// Знаки чисел — как в TryParse: у id из одного числа отсекается всё, что не больше нуля (кроме
    /// AllowNonPositive), у составного минус возможен только у последнего числа — остальные он ломает,
    /// потому что совпадает с разделителем.
    /// </summary>
    private static string BuildExactPattern(TypeGenerationInfo info, int leafCount)
    {
        const string signed = "-?[0-9]+";

        var numbers = leafCount == 1
            ? (info.AllowNonPositive ? signed : "[1-9][0-9]*")
            : string.Join("-", Enumerable.Repeat("[0-9]+", leafCount - 1)) + "-" + signed;

        return $@"^{info.ShortName}\({numbers}\)$";
    }

    private enum ParamKind { Int, Long, NestedEntityId, Unknown }

    private sealed record ParameterInfo(string Name, INamedTypeSymbol TypeSymbol, ParamKind Kind);

    private sealed record PrimaryParamInfo(
        string Name,      // Имя параметра, например "ClaimId"
        string TypeName,  // Имя типа, например "ClaimIdentification" или "int"
        ParamKind Kind,   // Вид параметра
        int LeafCount     // Количество листовых int-значений
    );

    private sealed record NestedPropertyInfo(
        string PropName,      // Имя свойства, например "ProjectId"
        string PropTypeName,  // Имя типа свойства, например "ProjectIdentification"
        string Accessor,      // Выражение для получения значения, например "ThreadId.ProjectId"
        bool IsOverride       // Переопределяет свойство базового record
    );

    private sealed record PositionalOverrideInfo(
        string Name,      // Имя параметра основного конструктора, например "ProjectId"
        string TypeName   // Полное имя типа, например "global::JoinRpg.DomainTypes.ProjectIdentification"
    );

    private sealed record TypeGenerationInfo(
        string FullTypeName,
        string? Namespace,
        string TypeName,
        string ShortName,
        string[] AdditionalPrefixes,
        bool SkipComparable,
        List<string> FlatLeafExpressions,
        string LastIntParamName,
        string NumericTypeKeyword,
        bool AllowNonPositive,
        IReadOnlyList<PrimaryParamInfo> PrimaryParams,
        IReadOnlyList<NestedPropertyInfo> NestedProperties,
        bool IdIsOverride,
        IReadOnlyList<PositionalOverrideInfo> PositionalOverrides
    );
}
