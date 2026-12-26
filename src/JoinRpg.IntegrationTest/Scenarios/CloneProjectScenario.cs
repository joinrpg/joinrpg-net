using System.Data.Entity;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Dal.Impl;
using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.ProjectMetadata;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.ProjectMetadata.Badges;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Interfaces;
using JoinRpg.Services.Interfaces.Characters;
using JoinRpg.Services.Interfaces.ProjectMetadata;
using JoinRpg.Services.Interfaces.Projects;
using ProjectField = JoinRpg.DataModel.ProjectField;

namespace JoinRpg.IntegrationTest.Scenarios;

public class CloneProjectScenario(JoinApplicationFactory factory) : IClassFixture<JoinApplicationFactory>
{
    [Fact]
    public async Task CloneProject_WithRolesLists_CopiesThemToNewProject()
    {
        UserIdentification masterId;
        ProjectIdentification originalProjectId;
        using (var scope = factory.Services.CreateScope())
        {
            masterId = await TestUserProjectHelpers.CreateTestUserAsync(scope.ServiceProvider);
            originalProjectId = await TestUserProjectHelpers.CreateProjectAsync(
                scope.ServiceProvider, masterId, "Исходный проект для клонирования");
        }

        string rolesListAName = "Публичная сетка";
        string rolesListBName = "Сетка по группе";

        await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var metadataRepository = sp.GetRequiredService<IProjectMetadataRepository>();
            var fieldSetupService = sp.GetRequiredService<IFieldSetupService>();
            var characterGroupService = sp.GetRequiredService<ICharacterGroupService>();
            var characterService = sp.GetRequiredService<ICharacterService>();
            var rolesListService = sp.GetRequiredService<IProjectRolesListService>();

            var projectInfo = await metadataRepository.GetProjectMetadata(originalProjectId);
            var rootGroupId = projectInfo.GroupTree.RootGroupId;
            var nameFieldId = (projectInfo.CharacterNameField
                ?? throw new InvalidOperationException("В проекте нет поля имени"))
                .Id.ProjectFieldId;

            // Строковое поле для колонки сетки
            var extraFieldId = await fieldSetupService.AddField(new CreateFieldRequest(
                originalProjectId,
                ProjectFieldType.String,
                "Цитата",
                fieldHint: "",
                canPlayerEdit: false,
                visibility: ProjectFieldVisibility.Public,
                fieldBoundTo: FieldBoundTo.Character,
                MandatoryStatus.Optional,
                showForGroups: [],
                validForNpc: false,
                includeInPrint: false,
                showForUnapprovedClaims: false,
                price: 0,
                masterFieldHint: "",
                programmaticValue: null));

            // Группа персонажей
            var groupId = await characterGroupService.AddCharacterGroup(
                originalProjectId,
                "Северяне",
                isPublic: true,
                parentCharacterGroupIds: [rootGroupId],
                description: "");

            // Шаблонный персонаж
            await characterService.AddCharacter(new AddCharacterRequest(
                originalProjectId,
                ParentCharacterGroupIds: [rootGroupId],
                new CharacterTypeInfo(CharacterType.Slot, IsHot: false, SlotLimit: 5, SlotName: "Северянин", CharacterVisibility.Public),
                FieldValues: new FieldLayerContainer(projectInfo, new Dictionary<int, string?> { [nameFieldId] = "Шаблон Северянина" })));

            // Сетка A: от корня, со строковым полем
            await rolesListService.CreateAsync(new ProjectRolesList(
                new ProjectRolesListIdentification(originalProjectId, -1),
                rolesListAName,
                CharacterGroupId: null,
                PublicMode: true,
                Fields: [extraFieldId],
                ContactsColumn: PlayerColumnMode.NameOnly,
                GroupsColumn: ProjectRolesListVisibilityMode.PublicOnly,
                GroupsViewMode: RolesGridGroupsViewMode.Sections,
                ShowRolesFilter: ShowRolesFilter.All));

            // Сетка B: от конкретной группы, без полей
            await rolesListService.CreateAsync(new ProjectRolesList(
                new ProjectRolesListIdentification(originalProjectId, -1),
                rolesListBName,
                CharacterGroupId: groupId,
                PublicMode: false,
                Fields: [],
                ContactsColumn: PlayerColumnMode.NameOnly,
                GroupsColumn: ProjectRolesListVisibilityMode.None,
                GroupsViewMode: RolesGridGroupsViewMode.None,
                ShowRolesFilter: ShowRolesFilter.VacantOnly));
        });

        // Клонирование проекта на уровне SettingsFieldsGroupsAndTemplates
        var cloneProjectId = await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var createProjectService = sp.GetRequiredService<ICreateProjectService>();
            var result = await createProjectService.CreateProject(
                new CloneProjectRequest(
                    new ProjectName("Клон проекта"),
                    originalProjectId,
                    ProjectCopySettingsDto.SettingsFieldsGroupsAndTemplates,
                    KogdaIgraLinkChoiceDto.ShouldNotBeOnKogdaIgra,
                    null,
                    null));

            return result switch
            {
                SuccessCreateProjectResult r => r.ProjectId,
                PartiallySuccessCreateProjectResult r => r.ProjectId,
                _ => throw new InvalidOperationException($"Не удалось склонировать проект: {result}")
            };
        });

        // Проверяем, что сетки ролей скопировались
        await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var metadataRepository = sp.GetRequiredService<IProjectMetadataRepository>();
            var cloneInfo = await metadataRepository.GetProjectMetadata(cloneProjectId);

            // В Larp-проекте автоматически создаются сетки «Все роли», «Горячие роли» и «Вакантные роли» — они тоже клонируются.
            cloneInfo.ProjectRolesLists.Count.ShouldBe(5);

            foreach (var rolesList in cloneInfo.ProjectRolesLists)
            {
                // Все сетки принадлежат новому проекту
                rolesList.ProjectRolesListId!.ProjectId.ShouldBe(cloneProjectId);

                // Поля ссылаются на новый проект
                foreach (var field in rolesList.Fields)
                {
                    field.ProjectId.ShouldBe(cloneProjectId);
                }

                // CharacterGroupId, если задан, ссылается на новый проект
                if (rolesList.CharacterGroupId is { } cgId)
                {
                    cgId.ProjectId.ShouldBe(cloneProjectId);
                }
            }

            var names = cloneInfo.ProjectRolesLists.Select(r => r.Name).ToHashSet();
            names.ShouldContain(rolesListAName);
            names.ShouldContain(rolesListBName);
            names.ShouldContain("Горячие роли");
            names.ShouldContain("Все роли");
            names.ShouldContain("Вакантные роли");

            // Сетка A: без привязки к группе, с полем, публичная
            var cloneA = cloneInfo.ProjectRolesLists.Single(r => r.Name == rolesListAName);
            cloneA.CharacterGroupId.ShouldBeNull();
            cloneA.Fields.Count.ShouldBe(1);
            cloneA.PublicMode.ShouldBeTrue();
            cloneA.GroupsColumn.ShouldBe(ProjectRolesListVisibilityMode.PublicOnly);
            cloneA.ShowRolesFilter.ShouldBe(ShowRolesFilter.All);

            // Сетка B: с привязкой к группе, без полей, приватная
            var cloneB = cloneInfo.ProjectRolesLists.Single(r => r.Name == rolesListBName);
            cloneB.CharacterGroupId.ShouldNotBeNull();
            cloneB.Fields.Count.ShouldBe(0);
            cloneB.PublicMode.ShouldBeFalse();
            cloneB.GroupsViewMode.ShouldBe(RolesGridGroupsViewMode.None);
            cloneB.ShowRolesFilter.ShouldBe(ShowRolesFilter.VacantOnly);
        });
    }

    [Fact]
    public async Task CloneProject_CopiesBadgeTemplatesWithRemappedFields()
    {
        UserIdentification masterId;
        ProjectIdentification originalProjectId;
        using (var scope = factory.Services.CreateScope())
        {
            masterId = await TestUserProjectHelpers.CreateTestUserAsync(scope.ServiceProvider);
            originalProjectId = await TestUserProjectHelpers.CreateProjectAsync(
                scope.ServiceProvider, masterId, "Исходный проект с бейджами");
        }

        await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var fieldSetupService = sp.GetRequiredService<IFieldSetupService>();
            var badgeService = sp.GetRequiredService<IProjectBadgeTemplateService>();

            var keptField = await AddStringField(fieldSetupService, originalProjectId, "Позывной");
            var droppedField = await AddStringField(fieldSetupService, originalProjectId, "Удалённое поле");

            await badgeService.CreateAsync(originalProjectId, "Игрок", new BadgeLayout(90, 55, null,
            [
                new BadgeLine(keptField.ProjectFieldId, null, null, 10, 8, 20, Bold: true),
                new BadgeLine(null, "Каэр Морхен", null, 30, 8, 12, Bold: false),
                new BadgeLine(droppedField.ProjectFieldId, null, null, 40, 8, 12, Bold: false),
            ]));

            // Поле уже в бейдже — удаление мягкое, а выключенные поля при клонировании не копируются.
            await fieldSetupService.DeleteField(originalProjectId.Value, droppedField.ProjectFieldId);
        });

        var cloneProjectId = await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var result = await sp.GetRequiredService<ICreateProjectService>().CreateProject(
                new CloneProjectRequest(
                    new ProjectName("Клон проекта с бейджами"),
                    originalProjectId,
                    ProjectCopySettingsDto.SettingsAndFields,
                    KogdaIgraLinkChoiceDto.ShouldNotBeOnKogdaIgra,
                    null,
                    null));

            return result switch
            {
                SuccessCreateProjectResult r => r.ProjectId,
                PartiallySuccessCreateProjectResult r => r.ProjectId,
                _ => throw new InvalidOperationException($"Не удалось склонировать проект: {result}")
            };
        });

        await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var cloneInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(cloneProjectId);
            var template = (await sp.GetRequiredService<IProjectBadgeTemplateRepository>().GetForProjectAsync(cloneProjectId))
                .ShouldHaveSingleItem();

            template.Name.ShouldBe("Игрок");
            template.Layout.Lines.Count.ShouldBe(2);

            var fieldLine = template.Layout.Lines[0];
            var clonedField = cloneInfo.GetFieldById(new ProjectFieldIdentification(cloneProjectId, fieldLine.ProjectFieldId.ShouldNotBeNull()));
            clonedField.Name.ShouldBe("Позывной");

            template.Layout.Lines[1].StaticText.ShouldBe("Каэр Морхен");
        });
    }

    /// <summary>
    /// Legacy-проекты с непубличным полем-именем (#965) клонируются: поле-имя в клоне
    /// становится публичным, а не ломает клонирование невалидной комбинацией флагов
    /// (публичное, но невидимое игроку).
    /// </summary>
    [Fact]
    public async Task CloneProject_MakesLegacyNotPublicNameFieldPublic()
    {
        UserIdentification masterId;
        ProjectIdentification originalProjectId;
        using (var scope = factory.Services.CreateScope())
        {
            masterId = await TestUserProjectHelpers.CreateTestUserAsync(scope.ServiceProvider);
            originalProjectId = await TestUserProjectHelpers.CreateProjectAsync(
                scope.ServiceProvider, masterId, "Исходный проект с непубличным полем-именем");
        }

        int nameFieldId;
        using (var scope = factory.Services.CreateScope())
        {
            var info = await scope.ServiceProvider.GetRequiredService<IProjectMetadataRepository>()
                .GetProjectMetadata(originalProjectId);
            nameFieldId = info.CharacterNameField.ShouldNotBeNull().Id.ProjectFieldId;

            // Состояние, недостижимое через сервисы после #965: поле-имя непубличное
            // и невидимое игроку. Воссоздаём legacy-данные напрямую в БД.
            var db = scope.ServiceProvider.GetRequiredService<MyDbContext>();
            var field = await db.Set<ProjectField>()
                .SingleAsync(f => f.ProjectId == originalProjectId && f.ProjectFieldId == nameFieldId);
            field.IsPublic = false;
            field.CanPlayerView = false;
            field.CanPlayerEdit = false;
            field.IncludeInPrint = false;
            await db.SaveChangesAsync();
        }

        var cloneProjectId = await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var result = await sp.GetRequiredService<ICreateProjectService>().CreateProject(
                new CloneProjectRequest(
                    new ProjectName("Клон проекта с legacy полем-именем"),
                    originalProjectId,
                    ProjectCopySettingsDto.SettingsAndFields,
                    KogdaIgraLinkChoiceDto.ShouldNotBeOnKogdaIgra,
                    null,
                    null));

            return result switch
            {
                SuccessCreateProjectResult r => r.ProjectId,
                PartiallySuccessCreateProjectResult r => r.ProjectId,
                _ => throw new InvalidOperationException($"Не удалось склонировать проект: {result}")
            };
        });

        await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var cloneInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(cloneProjectId);
            var nameField = cloneInfo.CharacterNameField.ShouldNotBeNull();
            nameField.IsPublic.ShouldBeTrue();
            nameField.CanPlayerView.ShouldBeTrue();
        });
    }

    [Fact]
    public async Task CloneProject_CopiesPlotSummary()
    {
        UserIdentification masterId;
        ProjectIdentification originalProjectId;
        using (var scope = factory.Services.CreateScope())
        {
            masterId = await TestUserProjectHelpers.CreateTestUserAsync(scope.ServiceProvider);
            originalProjectId = await TestUserProjectHelpers.CreateProjectAsync(
                scope.ServiceProvider, masterId, "Исходный проект с сюжетами");
        }

        await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var plotService = sp.GetRequiredService<IPlotService>();
            _ = await plotService.CreatePlotFolder(originalProjectId, "Интриги", todo: "", summary: "Заговор **эльфов**");
            _ = await plotService.CreatePlotFolder(originalProjectId, "Без описания", todo: "", summary: null);
        });

        var cloneProjectId = await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var result = await sp.GetRequiredService<ICreateProjectService>().CreateProject(
                new CloneProjectRequest(
                    new ProjectName("Клон проекта с сюжетами"),
                    originalProjectId,
                    ProjectCopySettingsDto.SettingsFieldsGroupsCharactersAndPlot,
                    KogdaIgraLinkChoiceDto.ShouldNotBeOnKogdaIgra,
                    null,
                    null));

            return result.ShouldBeOfType<SuccessCreateProjectResult>().ProjectId;
        });

        using var checkScope = factory.Services.CreateScope();
        var folders = await checkScope.ServiceProvider.GetRequiredService<IPlotRepository>().GetPlots(cloneProjectId);
        folders.Select(f => (f.MasterTitle, f.MasterSummary?.Value))
            .ShouldBe([("Интриги", "Заговор **эльфов**"), ("Без описания", null)], ignoreOrder: true);
    }

    private static Task<ProjectFieldIdentification> AddStringField(IFieldSetupService fieldSetupService, ProjectIdentification projectId, string name)
        => fieldSetupService.AddField(new CreateFieldRequest(
            projectId,
            ProjectFieldType.String,
            name,
            fieldHint: "",
            canPlayerEdit: false,
            visibility: ProjectFieldVisibility.Public,
            fieldBoundTo: FieldBoundTo.Character,
            MandatoryStatus.Optional,
            showForGroups: [],
            validForNpc: false,
            includeInPrint: false,
            showForUnapprovedClaims: false,
            price: 0,
            masterFieldHint: "",
            programmaticValue: null));

    [Fact]
    public async Task CloneProject_CopiesTimeZone()
    {
        UserIdentification masterId;
        ProjectIdentification originalProjectId;
        using (var scope = factory.Services.CreateScope())
        {
            masterId = await TestUserProjectHelpers.CreateTestUserAsync(scope.ServiceProvider);
            originalProjectId = await TestUserProjectHelpers.CreateProjectAsync(
                scope.ServiceProvider, masterId, "Исходный проект с часовым поясом");
        }

        // Новый проект по умолчанию московский — значение доезжает из БД
        await factory.Services.RunAsAsync(masterId, async sp =>
            (await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(originalProjectId))
                .TimeZone.Id.ShouldBe("Europe/Moscow"));

        await factory.Services.RunAsAsync(masterId, sp => sp.GetRequiredService<IProjectService>()
            .SetTimeZone(originalProjectId, TimeZoneInfo.FindSystemTimeZoneById("Asia/Yekaterinburg")));

        var cloneProjectId = await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var result = await sp.GetRequiredService<ICreateProjectService>().CreateProject(
                new CloneProjectRequest(
                    new ProjectName("Клон проекта с часовым поясом"),
                    originalProjectId,
                    ProjectCopySettingsDto.SettingsAndFields,
                    KogdaIgraLinkChoiceDto.ShouldNotBeOnKogdaIgra,
                    null,
                    null));

            return result switch
            {
                SuccessCreateProjectResult r => r.ProjectId,
                PartiallySuccessCreateProjectResult r => r.ProjectId,
                _ => throw new InvalidOperationException($"Не удалось склонировать проект: {result}")
            };
        });

        await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var cloneInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(cloneProjectId);
            cloneInfo.TimeZone.Id.ShouldBe("Asia/Yekaterinburg");
        });
    }

    [Fact]
    public async Task CloneProject_CopiesShowCheckInBlockersToPlayers()
    {
        UserIdentification masterId;
        ProjectIdentification originalProjectId;
        using (var scope = factory.Services.CreateScope())
        {
            masterId = await TestUserProjectHelpers.CreateTestUserAsync(scope.ServiceProvider);
            originalProjectId = await TestUserProjectHelpers.CreateProjectAsync(
                scope.ServiceProvider, masterId, "Исходный проект без показа незаполненных полей");
        }

        await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(originalProjectId);
            // Новый проект показывает незаполненные поля; клон должен скопировать выключенный флаг, а не взять дефолт.
            projectInfo.ProjectCheckInSettings.ShowCheckInBlockersToPlayers.ShouldBeTrue();
            await sp.GetRequiredService<IProjectService>().SetCheckInSettings(
                originalProjectId,
                projectInfo.ProjectCheckInSettings with { ShowCheckInBlockersToPlayers = false });
        });

        var cloneProjectId = await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var result = await sp.GetRequiredService<ICreateProjectService>().CreateProject(
                new CloneProjectRequest(
                    new ProjectName("Клон проекта без показа незаполненных полей"),
                    originalProjectId,
                    ProjectCopySettingsDto.SettingsAndFields,
                    KogdaIgraLinkChoiceDto.ShouldNotBeOnKogdaIgra,
                    null,
                    null));

            return result switch
            {
                SuccessCreateProjectResult r => r.ProjectId,
                PartiallySuccessCreateProjectResult r => r.ProjectId,
                _ => throw new InvalidOperationException($"Не удалось склонировать проект: {result}")
            };
        });

        await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var cloneInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(cloneProjectId);
            cloneInfo.ProjectCheckInSettings.ShowCheckInBlockersToPlayers.ShouldBeFalse();
        });
    }
}
