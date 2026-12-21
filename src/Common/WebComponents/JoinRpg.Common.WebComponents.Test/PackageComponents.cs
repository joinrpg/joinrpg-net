using System.Reflection;
using Microsoft.AspNetCore.Components;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Публичные компоненты пакета <c>JoinRpg.Common.WebComponents</c> — для тестов, которые проверяют
/// стандарты сразу у всех компонентов.
/// </summary>
internal static class PackageComponents
{
    /// <summary>
    /// Публичные не абстрактные <see cref="IComponent"/> из сборки пакета, кроме <c>_Imports</c>.
    /// Обобщённые компоненты — открытыми определениями (<c>JoinMoveControl`1</c>).
    /// </summary>
    internal static IReadOnlyList<Type> All { get; } =
        [.. typeof(JoinAlert).Assembly
            .GetExportedTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .Where(type => typeof(IComponent).IsAssignableFrom(type))
            .Where(type => type.Name != "_Imports")
            .OrderBy(type => type.FullName, StringComparer.Ordinal)];

    /// <summary>
    /// Имя компонента, как его пишут в разметке и тестах: без суффикса арности (<c>JoinMoveControl</c>).
    /// </summary>
    internal static string NameOf(Type type)
    {
        var tick = type.Name.IndexOf('`');
        return tick < 0 ? type.Name : type.Name[..tick];
    }

    /// <summary>
    /// Категория, объявленная на самом классе. Атрибут базового класса не считается — наследник объявляет свою.
    /// </summary>
    internal static RenderCategory? DeclaredRenderCategory(Type type)
        => type.GetCustomAttribute<RenderCategoryAttribute>(inherit: false)?.Category;

    /// <summary>Публичные свойства компонента с <see cref="ParameterAttribute"/>, включая унаследованные.</summary>
    internal static IEnumerable<PropertyInfo> ParametersOf(Type type) =>
        type
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.GetCustomAttribute<ParameterAttribute>() is not null);

    /// <summary>Ключ исключения: <c>Компонент</c> или <c>Компонент.Параметр</c>.</summary>
    internal static string KeyOf(PropertyInfo property) => $"{NameOf(property.ReflectedType!)}.{property.Name}";
}
