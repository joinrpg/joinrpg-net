using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Characters;
using JoinRpg.Data.Interfaces.ProjectMetadata;
using JoinRpg.Domain.Access;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.ProjectMetadata.Badges;
using JoinRpg.Interfaces;
using JoinRpg.Portal.Controllers.Common;
using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Web.Models;
using JoinRpg.Web.Models.Helpers;
using JoinRpg.Web.Models.Print;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.WebPortal.Managers.Plots;
using JoinRpg.WebPortal.Managers.Print;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers;

[Authorize]
[Route("{projectId}/print/[action]")]
public class PrintController(
    ICharacterInfoRepository characterInfoRepository,
    IProjectMetadataRepository projectMetadataRepository,
    ICurrentUserAccessor currentUserAccessor,
    IUserRepository userRepository,
    CharacterPlotViewService characterPlotViewService,
    PrintViewService printViewService,
    BadgePrintService badgePrintService,
    IProjectBadgeTemplateRepository badgeTemplateRepository,
    JoinrpgMarkdownLinkRendererFactory linkRendererFactory
    ) : JoinControllerGameBase
{
    [HttpGet]
    public async Task<IActionResult> Character(ProjectIdentification projectId, int characterid)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);

        var characterId = new CharacterIdentification(projectId, characterid);
        var character = await characterInfoRepository.GetCharacterInfoOrDefault(characterId, projectInfo);
        if (character is null)
        {
            return NotFound();
        }
        if (!AccessArgumentsFactory.Create(character, currentUserAccessor).AnyAccessToCharacter)
        {
            return NoAccesToProjectView(projectInfo, currentUserAccessor);
        }

        var plots = await characterPlotViewService.GetPlotForCharacters([characterId], CharacterAccessMode.Print);

        var handouts = await characterPlotViewService.GetHandoutsForCharacters([characterId]);

        return View(new PrintCharacterViewModel(
            currentUserAccessor,
            character,
            await printViewService.GetEnvelope(character),
            plots[characterId],
            handouts[characterId],
            await linkRendererFactory.Load(projectId, plots[characterId]),
            await userRepository.LoadFieldUserLinks(character)));
    }

    [MasterAuthorize()]
    [HttpGet]
    public async Task<ActionResult> CharacterList(ProjectIdentification projectId, CompressedIntList characterIds)
        => View(await LoadCharactersToPrint(projectId, characterIds));

    /// <summary>
    /// Печатает для каждого персонажа только заглавную страницу конверта (надпись и чек-лист раздатки),
    /// без полей персонажа и загрузов.
    /// </summary>
    [MasterAuthorize()]
    [HttpGet]
    public async Task<ActionResult> HandoutOnly(ProjectIdentification projectId, CompressedIntList characterIds)
        => View(await LoadCharactersToPrint(projectId, characterIds));

    private async Task<PrintCharacterViewModel[]> LoadCharactersToPrint(ProjectIdentification projectId, CompressedIntList characterIds)
    {
        // Агрегаты одним запросом на всю пачку — на них живёт и вью-модель печати, и конверт (ADR013).
        // Шаблоны отсекаются здесь, а не в ссылке: «Распечатать все» над списком персонажей шлёт весь список.
        var characters = (await characterInfoRepository.GetCharacterInfos(characterIds.ToCharacterIds(projectId)))
            .Where(character => !character.CharacterTypeInfo.IsSlot)
            .ToList();
        IReadOnlyCollection<CharacterIdentification> characterIdsList = [.. characters.Select(character => character.Id)];

        var plots = await characterPlotViewService.GetPlotForCharacters(characterIdsList, CharacterAccessMode.Print);
        var handouts = await characterPlotViewService.GetHandoutsForCharacters(characterIdsList);

        var linkRenderer = await linkRendererFactory.Load(projectId, plots.Values.SelectMany(p => p));

        // Эти два тоже по одному запросу на пачку, а не на персонажа.
        var fieldUsers = await userRepository.LoadFieldUserLinks(characters);
        var envelopes = (await printViewService.GetEnvelopes(characters)).ToDictionary(e => e.CharacterId);

        return
          [.. characters.Select(
            character => new PrintCharacterViewModel(
                currentUserAccessor,
                character,
                envelopes[character.Id],
                plots[character.Id],
                handouts[character.Id],
                linkRenderer,
                fieldUsers))];
    }

    [MasterAuthorize()]
    [HttpGet]
    public async Task<ActionResult> Index(ProjectIdentification projectId)
    {
        // Странице нужны только идентификаторы ссылок, поэтому лёгкая проекция, а не агрегаты.
        // Шаблоны (слоты) не печатают: ни конверта, ни бейджа у них нет.
        var characters = (await characterInfoRepository.GetCharactersForList(projectId, CharacterStatusSpec.Active))
            .Where(character => !character.CharacterTypeInfo.IsSlot);

        var badgeTemplates = await GetActiveBadgeTemplates(projectId);

        return View(new PrintIndexViewModel(projectId, [.. characters.Select(character => character.Id)], badgeTemplates));
    }

    [MasterAuthorize()]
    [HttpGet]
    public async Task<ActionResult> HandoutReport(ProjectIdentification projectid)
    {
        var report = await characterPlotViewService.GetHandoutReport(projectid, PlotVersionFilter.LatestVersion);

        return View(report);
    }

    [MasterAuthorize()]
    [HttpGet]
    public async Task<ActionResult> Stickers(ProjectIdentification projectId, CompressedIntList characterIds)
        => View(await printViewService.GetEnvelopesForActiveCharacters(characterIds.ToCharacterIds(projectId)));

    /// <summary>
    /// Бейджи перечисленных активных персонажей по шаблону, сеткой на A4. Без шаблона (кнопка над
    /// списком персонажей): единственный шаблон проекта берётся сразу, из нескольких — выбрать.
    /// </summary>
    [MasterAuthorize()]
    [HttpGet]
    public async Task<ActionResult> Badges(ProjectIdentification projectId, int? badgeTemplateId, CompressedIntList? characterIds)
    {
        if (characterIds is null)
        {
            return BadRequest();
        }

        if (badgeTemplateId is null)
        {
            var templates = await GetActiveBadgeTemplates(projectId);
            if (templates.Count != 1)
            {
                return View("BadgesChooseTemplate", new BadgeTemplateChoiceViewModel(projectId, characterIds.ToString(), templates));
            }
            badgeTemplateId = templates.Single().BadgeTemplateId;
        }

        var model = await badgePrintService.GetBadges(
            new ProjectBadgeTemplateIdentification(projectId, badgeTemplateId.Value),
            characterIds.ToCharacterIds(projectId));
        return model is null ? NotFound() : View(model);
    }

    private async Task<List<BadgeTemplateLink>> GetActiveBadgeTemplates(ProjectIdentification projectId)
        => [.. (await badgeTemplateRepository.GetForProjectAsync(projectId))
            .Where(template => template.IsActive)
            .Select(template => new BadgeTemplateLink(template.Id.ProjectBadgeTemplateId, template.Name))];

    [MasterAuthorize()]
    [HttpGet]
    public async Task<ActionResult> EnvelopesC5(ProjectIdentification projectId)
        => View(await printViewService.GetEnvelopesForActiveCharacters(projectId));
}
