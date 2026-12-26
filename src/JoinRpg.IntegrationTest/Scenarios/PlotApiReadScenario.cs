using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Interfaces;
using JoinRpg.Services.Interfaces.Characters;
using JoinRpg.Services.Interfaces.Projects;
using JoinRpg.WebPortal.Managers.Plots;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// Чтение сюжетов для MCP (ADR035) на настоящей базе: отбор вводных и версий делает SQL,
/// юнит-тест с подменным репозиторием его не проверяет.
/// </summary>
public class PlotApiReadScenario(JoinApplicationFactory factory) : IClassFixture<JoinApplicationFactory>
{
    [Fact]
    public async Task ReadsPlotsAndVersions()
    {
        UserIdentification masterId;
        ProjectIdentification projectId;
        using (var scope = factory.Services.CreateScope())
        {
            (masterId, _) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(scope.ServiceProvider);
            projectId = await TestUserProjectHelpers.CreateProjectAsync(scope.ServiceProvider, masterId, "Проект для чтения сюжетов");
        }

        var seed = await factory.Services.RunAsAsync(masterId, sp => SeedAsync(sp, projectId));

        // Каждая перестановка — в своём скоупе, как отдельный запрос.
        _ = await factory.Services.RunAsAsync(masterId, sp => sp.GetRequiredService<IPlotService>().ReorderPlots(seed.Second, afterPlotFolderId: null));
        _ = await factory.Services.RunAsAsync(masterId, sp => sp.GetRequiredService<IPlotService>().ReorderPlotElements(seed.ForGroup, afterPlotElementId: null));

        var (first, second, edited, deleted) = (seed.First, seed.Second, seed.Edited, seed.Deleted);

        await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var service = sp.GetRequiredService<IPlotApiViewService>();

            var all = await service.SearchPlots(projectId);
            all.Plots.Select(plot => plot.PlotFolderId).ShouldBe([second.PlotFolderId, first.PlotFolderId, seed.Emptied.PlotFolderId]);
            all.Plots.Select(plot => plot.ElementsCount).ShouldBe([2, 1, 0]);

            var afterSecond = (await service.SearchPlots(projectId, after: second)).Plots[0];
            afterSecond.PlotFolderId.ShouldBe(first.PlotFolderId);
            afterSecond.Tags.ShouldBe(["тег"]);
            afterSecond.Summary.ShouldBe("Про чёрный заговор");

            (await service.SearchPlots(projectId, "черн тег")).Plots.ShouldHaveSingleItem().PlotFolderId.ShouldBe(first.PlotFolderId);

            var forCharacter = await service.GetPlotsForTarget(seed.Character);
            forCharacter.TotalCount.ShouldBe(2);
            forCharacter.Plots.SelectMany(plot => plot.TargetedElements).Select(element => (element.PlotElementId, element.Relation)).ShouldBe([
                (seed.ForGroup.PlotElementId, PlotTargetRelationEnum.ViaGroup),
                (seed.ForRoot.PlotElementId, PlotTargetRelationEnum.ViaGroup),
                (edited.PlotElementId, PlotTargetRelationEnum.Direct)]);
            var direct = forCharacter.Plots[1].TargetedElements[0];
            (direct.LastVersion, direct.PublishedVersion).ShouldBe((1, 0));

            (await service.GetPlotsForTarget(seed.Character, after: second)).Plots.ShouldHaveSingleItem().PlotFolderId.ShouldBe(first.PlotFolderId);

            // Группе видна вводная надгруппы, а корню вводная подгруппы — нет.
            (await service.GetPlotsForTarget(seed.Group)).Plots.ShouldHaveSingleItem().TargetedElements
                .Select(element => element.PlotElementId).ShouldBe([seed.ForGroup.PlotElementId, seed.ForRoot.PlotElementId]);
            (await service.GetPlotsForTarget(seed.Root)).Plots.ShouldHaveSingleItem().TargetedElements
                .Select(element => element.PlotElementId).ShouldBe([seed.ForRoot.PlotElementId]);

            var plots = await service.GetPlots(projectId, [second.PlotFolderId, first.PlotFolderId]);
            plots.Select(plot => plot.PlotFolderId).ShouldBe([second.PlotFolderId, first.PlotFolderId]);
            plots.First().Elements[0].PlotElementId.ShouldBe(seed.ForGroup.PlotElementId);
            var last = plots.Last().Elements.ShouldHaveSingleItem();
            last.Text.ShouldBe("Новый текст");
            last.Todo.ShouldBe("Новое TODO");
            last.LastVersion.ShouldBe(1);
            last.PublishedVersion.ShouldBe(0);
            last.ModifiedBy.ShouldNotBeNull().UserId.ShouldBe(masterId.Value);

            var versions = await service.GetPlotElements(projectId, [
                new PlotElementRequest { PlotFolderId = edited.PlotFolderId.PlotFolderId, PlotElementId = edited.PlotElementId, Version = 0 },
                new PlotElementRequest { PlotFolderId = edited.PlotFolderId.PlotFolderId, PlotElementId = edited.PlotElementId },
                new PlotElementRequest { PlotFolderId = edited.PlotFolderId.PlotFolderId, PlotElementId = edited.PlotElementId, Version = 7 },
                new PlotElementRequest { PlotFolderId = deleted.PlotFolderId.PlotFolderId, PlotElementId = deleted.PlotElementId }]);
            versions.Select(element => (element.Version, element.Text, element.Todo)).ShouldBe([(0, "Старый текст", "Старое TODO"), (1, "Новый текст", "Новое TODO")]);
        });
    }

    [Fact]
    public async Task SearchesLastVersionsOfElements()
    {
        UserIdentification masterId;
        ProjectIdentification projectId;
        using (var scope = factory.Services.CreateScope())
        {
            (masterId, _) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(scope.ServiceProvider);
            projectId = await TestUserProjectHelpers.CreateProjectAsync(scope.ServiceProvider, masterId, "Проект для поиска по вводным");
        }

        var seed = await factory.Services.RunAsAsync(masterId, sp => SeedAsync(sp, projectId));

        var (inText, inTodo, mention) = await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var plotService = sp.GetRequiredService<IPlotService>();
            var characterId = seed.Character.CharacterId;
            var inText = await AddElement(plotService, seed.First, "Граф прячет Чёрный кинжал, 100% яд");
            var inTodo = (await plotService.CreatePlotElement(
                seed.Second, "Бал у графа", todoField: "кинжал?", targetGroups: [], targetChars: [], PlotElementType.RegularPlot, isMasterOnly: true)).PlotElementId;
            var mention = await AddElement(plotService, seed.Second, $"Вас нанял %персонаж{characterId}");
            // Подстрока та же, а персонаж другой: LIKE эту вводную находит, разбор директив отбрасывает.
            _ = await AddElement(plotService, seed.Second, $"Вас нанял %персонаж{characterId}0");
            await plotService.DeleteElement(await AddElement(plotService, seed.First, $"Удалённый кинжал %персонаж{characterId}"));
            return (inText, inTodo, mention);
        });
        _ = await factory.Services.RunAsAsync(masterId, sp => sp.GetRequiredService<IPlotService>().ReorderPlots(seed.Second, afterPlotFolderId: null));

        await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var service = sp.GetRequiredService<IPlotApiViewService>();
            async Task<int[]> Find(string? query, CharacterIdentification? mentioned = null)
                => [.. (await service.SearchPlotElements(projectId, query, mentioned)).Elements.Select(element => element.PlotElementId)];

            // Порядок сюжетов — мастерский: второй сюжет переставлен в начало.
            (await Find("КИНЖАЛ")).ShouldBe([inTodo.PlotElementId, inText.PlotElementId]);
            (await service.SearchPlotElements(projectId, "кинжал", after: inTodo)).Elements
                .ShouldHaveSingleItem().PlotElementId.ShouldBe(inText.PlotElementId);
            // Одно слово в тексте, другое в TODO; е вместо ё; % — обычный символ, а не маска.
            (await Find("бал кинжал")).ShouldBe([inTodo.PlotElementId]);
            (await Find("черный")).ShouldBe([inText.PlotElementId]);
            (await Find("100%")).ShouldBe([inText.PlotElementId]);
            (await Find("граф%яд")).ShouldBeEmpty();

            // Последняя версия находится, прежняя — нет, хотя игроки видят именно её.
            (await Find("новый")).ShouldBe([seed.Edited.PlotElementId]);
            (await Find("старый")).ShouldBeEmpty();
            // Вводная восстановлена, но её сюжет удалён.
            (await Find("правка")).ShouldBeEmpty();

            (await Find(null, seed.Character)).ShouldBe([mention.PlotElementId]);
            (await Find("нанял", seed.Character)).ShouldBe([mention.PlotElementId]);
            (await Find("кинжал", seed.Character)).ShouldBeEmpty();
        });
    }

    /// <summary>Чужой проект по id вводной не читается, даже если пользователь мастер в своём.</summary>
    [Fact]
    public async Task ElementOfAnotherProject_IsNotReturned()
    {
        UserIdentification masterId;
        ProjectIdentification own;
        ProjectIdentification other;
        using (var scope = factory.Services.CreateScope())
        {
            (masterId, _) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(scope.ServiceProvider);
            own = await TestUserProjectHelpers.CreateProjectAsync(scope.ServiceProvider, masterId, "Свой проект");
            other = await TestUserProjectHelpers.CreateProjectAsync(scope.ServiceProvider, masterId, "Другой проект");
        }

        var (folder, element) = await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var plotService = sp.GetRequiredService<IPlotService>();
            var folder = await plotService.CreatePlotFolder(other, "Сюжет", todo: "", summary: "");
            return (folder, await AddElement(plotService, folder, "Текст"));
        });

        await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var service = sp.GetRequiredService<IPlotApiViewService>();
            PlotElementRequest[] request = [new() { PlotFolderId = element.PlotFolderId.PlotFolderId, PlotElementId = element.PlotElementId }];
            PlotElementRequest[] exactVersion = [new() { PlotFolderId = element.PlotFolderId.PlotFolderId, PlotElementId = element.PlotElementId, Version = 0 }];
            // Вводная своя, а сюжет не её.
            PlotElementRequest[] wrongPlot = [
                new() { PlotFolderId = element.PlotFolderId.PlotFolderId + 1, PlotElementId = element.PlotElementId },
                new() { PlotFolderId = element.PlotFolderId.PlotFolderId + 1, PlotElementId = element.PlotElementId, Version = 0 }];

            (await service.GetPlotElements(own, request)).ShouldBeEmpty();
            (await service.GetPlots(own, [folder.PlotFolderId])).ShouldBeEmpty();
            (await service.GetPlotElements(own, exactVersion)).ShouldBeEmpty();
            (await service.GetPlotElements(other, wrongPlot)).ShouldBeEmpty();
            (await service.SearchPlotElements(own, "Текст")).TotalCount.ShouldBe(0);
            (await service.GetPlotElements(other, request)).Count.ShouldBe(1);
            (await service.GetPlotElements(other, exactVersion)).Count.ShouldBe(1);
        });
    }

    private sealed record Seed(
        CharacterIdentification Character,
        CharacterGroupIdentification Group,
        CharacterGroupIdentification Root,
        PlotFolderIdentification First,
        PlotFolderIdentification Second,
        PlotFolderIdentification Emptied,
        PlotElementIdentification Edited,
        PlotElementIdentification ForRoot,
        PlotElementIdentification ForGroup,
        PlotElementIdentification Deleted);

    private static async Task<Seed> SeedAsync(IServiceProvider sp, ProjectIdentification projectId)
    {
        var plotService = sp.GetRequiredService<IPlotService>();
        var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId);
        var group = await sp.GetRequiredService<ICharacterGroupService>().AddCharacterGroup(
            projectId, "Группа", isPublic: true, parentCharacterGroupIds: [projectInfo.GroupTree.RootGroupId], description: "");
        var character = await sp.GetRequiredService<ICharacterService>().AddCharacter(
            new AddCharacterRequest(
                projectId,
                ParentCharacterGroupIds: [group],
                new CharacterTypeInfo(CharacterType.Player, IsHot: false, SlotLimit: null, SlotName: null, CharacterVisibility.Public),
                FieldValues: new FieldLayerContainer(
                    projectInfo,
                    new Dictionary<int, string?> { [projectInfo.CharacterNameField!.Id.ProjectFieldId] = "Герой" })));

        var first = await plotService.CreatePlotFolder(projectId, "Первый #тег", todo: "", summary: "Про чёрный заговор");
        var version = await plotService.CreatePlotElement(
            first, "Старый текст", "Старое TODO", targetGroups: [], targetChars: [character], PlotElementType.RegularPlot, isMasterOnly: false);
        await plotService.PublishElementVersion(version, sendNotification: false, commentText: null);
        await plotService.EditPlotElement(
            version.PlotElementId, "Новый текст", "Новое TODO", targetGroups: [], targetChars: [character], isMasterOnly: false);

        var second = await plotService.CreatePlotFolder(projectId, "Второй", todo: "", summary: "");
        var forRoot = await AddElement(plotService, second, "Для всех", projectInfo.GroupTree.RootGroupId);
        var forGroup = await AddElement(plotService, second, "Для группы", group);

        // Адресату осталась только удалённая вводная: такого сюжета в выдаче быть не должно.
        var emptied = await plotService.CreatePlotFolder(projectId, "Опустевший", todo: "", summary: "");
        await plotService.DeleteElement(await AddElement(plotService, emptied, "Удалено", group));

        var deletedFolder = await plotService.CreatePlotFolder(projectId, "Удалённый", todo: "", summary: "");
        var deleted = await AddElement(plotService, deletedFolder, "Удалён сюжет", group);
        await plotService.DeleteFolder(projectId.Value, deletedFolder.PlotFolderId);
        // Правка восстанавливает вводную, но сюжет остаётся удалённым.
        await plotService.EditPlotElement(deleted, "Правка после удаления", "", targetGroups: [group], targetChars: [], isMasterOnly: false);

        return new Seed(character, group, projectInfo.GroupTree.RootGroupId, first, second, emptied, version.PlotElementId, forRoot, forGroup, deleted);
    }

    private static async Task<PlotElementIdentification> AddElement(
        IPlotService plotService, PlotFolderIdentification folder, string text, params CharacterGroupIdentification[] groups)
        => (await plotService.CreatePlotElement(
            folder, text, todoField: "", targetGroups: groups, targetChars: [], PlotElementType.RegularPlot, isMasterOnly: false)).PlotElementId;
}
