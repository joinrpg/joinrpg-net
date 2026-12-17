using Shouldly;
using Xunit;

namespace JoinRpg.Common.PrimitiveTypes.SourceGenerator.Test;

/// <summary>
/// Id наследуется от record с абстрактными <c>ProjectId</c> и <c>Id</c> (закрытая иерархия Id проекта):
/// генерируемые свойства должны их переопределять, а позиционный <c>ProjectId</c> — объявляться явно,
/// потому что сам компилятор абстрактное get-only свойство позиционным не переопределит (CS0546).
/// </summary>
public class BaseRecordOverrideTests
{
    private const string Source = """
        using JoinRpg.Common.PrimitiveTypes;

        namespace TestNs;

        public abstract record ProjectEntityId
        {
            public abstract ProjectIdentification ProjectId { get; }
            public abstract int Id { get; }
        }

        [TypedEntityId(ShortName = "Project")]
        public partial record ProjectIdentification(int Value) : ProjectEntityId
        {
            public override ProjectIdentification ProjectId => this;
        }

        [TypedEntityId]
        public partial record FolderIdentification(ProjectIdentification ProjectId, int FolderId) : ProjectEntityId;

        [TypedEntityId]
        public partial record ElementIdentification(FolderIdentification FolderId, int ElementId) : ProjectEntityId;
        """;

    [Fact]
    public void Generated_members_override_abstract_base_properties()
    {
        var result = GeneratorTestHelper.RunGenerator(Source);

        result.Errors.ShouldBeEmpty();

        var assembly = GeneratorTestHelper.EmitAndLoad(result.OutputCompilation);
        var baseType = assembly.GetType("TestNs.ProjectEntityId")!;
        var projectType = assembly.GetType("TestNs.ProjectIdentification")!;
        var folderType = assembly.GetType("TestNs.FolderIdentification")!;
        var elementType = assembly.GetType("TestNs.ElementIdentification")!;

        var project = Activator.CreateInstance(projectType, 1)!;
        var folder = Activator.CreateInstance(folderType, project, 2)!;
        var element = Activator.CreateInstance(elementType, folder, 3)!;

        // Читаем через базовые свойства — так видно, что это переопределения, а не скрытие
        var baseProjectId = baseType.GetProperty("ProjectId")!;
        var baseId = baseType.GetProperty("Id")!;

        baseProjectId.GetValue(project).ShouldBe(project);
        baseProjectId.GetValue(folder).ShouldBe(project);
        baseProjectId.GetValue(element).ShouldBe(project);

        baseId.GetValue(project).ShouldBe(1);
        baseId.GetValue(folder).ShouldBe(2);
        baseId.GetValue(element).ShouldBe(3);

        element.ToString().ShouldBe("ElementId(1-2-3)");
    }

    [Fact]
    public void Closed_base_record_is_overridden_too()
    {
        var result = GeneratorTestHelper.RunGenerator(
            Source.Replace("public abstract record ProjectEntityId", "public closed record ProjectEntityId"));

        result.Errors.ShouldBeEmpty();
    }

    [Fact]
    public void Abstract_init_property_is_left_to_compiler()
    {
        // С init в базе позиционное свойство переопределяет сам компилятор; объяви его генератор
        // get-only — init остался бы нереализованным (CS0534)
        var result = GeneratorTestHelper.RunGenerator("""
            using JoinRpg.Common.PrimitiveTypes;

            namespace TestNs;

            public abstract record ProjectEntityId
            {
                public abstract ProjectIdentification ProjectId { get; init; }
            }

            [TypedEntityId(ShortName = "Project")]
            public partial record ProjectIdentification(int Value);

            [TypedEntityId]
            public partial record FolderIdentification(ProjectIdentification ProjectId, int FolderId) : ProjectEntityId;
            """);

        result.Errors.ShouldBeEmpty();
    }

    [Fact]
    public void Virtual_base_id_is_overridden()
    {
        var result = GeneratorTestHelper.RunGenerator("""
            using JoinRpg.Common.PrimitiveTypes;

            namespace TestNs;

            public abstract record EntityIdBase
            {
                public virtual int Id => -1;
            }

            public abstract record IntermediateBase : EntityIdBase;

            [TypedEntityId]
            public partial record GameIdentification(int GameId) : IntermediateBase;
            """);

        result.Errors.ShouldBeEmpty();

        var assembly = GeneratorTestHelper.EmitAndLoad(result.OutputCompilation);
        var game = Activator.CreateInstance(assembly.GetType("TestNs.GameIdentification")!, 5)!;
        assembly.GetType("TestNs.EntityIdBase")!.GetProperty("Id")!.GetValue(game).ShouldBe(5);
    }

    [Fact]
    public void Hand_written_positional_override_is_not_generated_again()
    {
        // Сгенерируй генератор свойство ещё раз — было бы CS0102 (повторное объявление)
        var result = GeneratorTestHelper.RunGenerator(Source + """

            [TypedEntityId]
            public partial record ManualIdentification(ProjectIdentification ProjectId, int ManualId) : ProjectEntityId
            {
                public override ProjectIdentification ProjectId { get; } = ProjectId;
            }
            """);

        result.Errors.ShouldBeEmpty();
    }

    [Fact]
    public void Without_base_record_nothing_is_overridden()
    {
        var result = GeneratorTestHelper.RunGenerator("""
            using JoinRpg.Common.PrimitiveTypes;

            namespace TestNs;

            [TypedEntityId(ShortName = "Project")]
            public partial record ProjectIdentification(int Value);

            [TypedEntityId]
            public partial record FolderIdentification(ProjectIdentification ProjectId, int FolderId);

            [TypedEntityId]
            public partial record ElementIdentification(FolderIdentification FolderId, int ElementId);
            """);

        result.Errors.ShouldBeEmpty();
        result.OutputCompilation.SyntaxTrees
            .Select(t => t.ToString())
            .Where(t => t.StartsWith("// <auto-generated/>"))
            .ShouldAllBe(t => !t.Contains("public override int Id") && !t.Contains("override ProjectIdentification"));
    }
}
