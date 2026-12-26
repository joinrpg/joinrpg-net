using System.Text.Json;
using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Characters;
using JoinRpg.Domain;
using JoinRpg.Domain.Access;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.Interfaces;
using JoinRpg.Services.Interfaces.Characters;
using JoinRpg.Web.Models.Characters;
using JoinRpg.XGameApi.Contract;
using CharacterHeader = JoinRpg.XGameApi.Contract.CharacterHeader;
// Не путать с доменным CharacterInfo (ADR013): здесь CharacterInfo — DTO внешнего API,
// а доменный агрегат называется DomainCharacterInfo.
using CharacterInfo = JoinRpg.XGameApi.Contract.CharacterInfo;
using DomainCharacterInfo = JoinRpg.DomainTypes.Characters.CharacterInfo;

namespace JoinRpg.WebPortal.Managers.Characters;

internal class CharacterApiViewService(
    ICharacterRepository characterRepository,
    ICharacterInfoRepository characterInfoRepository,
    IClaimInfoRepository claimInfoRepository,
    ICharacterService characterService,
    IProjectMetadataRepository projectMetadataRepository,
    ICurrentUserAccessor currentUserAccessor
        ) : ICharacterApiViewService
{
    public async Task<IReadOnlyCollection<CharacterHeader>> GetCharacterHeaders(ProjectIdentification projectId, DateTime? modifiedSince)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        _ = projectInfo.RequestMasterAccess(currentUserAccessor);

        var characters = await characterRepository.GetCharacterHeaders(projectId.Value, modifiedSince);
        return [.. characters.Select(character => BuildCharacterHeader(projectId, character.CharacterId, character.UpdatedAt, character.IsActive))];
    }

    private static CharacterHeader BuildCharacterHeader(ProjectIdentification projectId, int characterId, DateTime updatedAt, bool isActive) =>
        new CharacterHeader
        {
            CharacterId = characterId,
            UpdatedAt = updatedAt,
            IsActive = isActive,
            CharacterLink = $"/x-game-api/{projectId.Value}/characters/{characterId}/",
        };

    public async Task<CharacterInfo> GetCharacterInfo(CharacterIdentification characterId)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(characterId.ProjectId);
        _ = projectInfo.RequestMasterAccess(currentUserAccessor);

        var character = await characterInfoRepository.GetCharacterInfo(characterId);
        return MapToDto(character, await claimInfoRepository.GetApprovedClaimInfos([character]));
    }

    public async Task<IReadOnlyCollection<CharacterInfo>> GetCharactersByIds(ProjectIdentification projectId, IReadOnlyCollection<int> characterIds)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        _ = projectInfo.RequestMasterAccess(currentUserAccessor);

        var characters = await characterInfoRepository.GetCharacterInfos(
            [.. characterIds.Select(id => new CharacterIdentification(projectId, id))]);
        return await MapAllToDto(characters);
    }

    public async Task<IReadOnlyCollection<CharacterInfo>> ListCharactersByGroup(CharacterGroupIdentification groupId)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(groupId.ProjectId);
        _ = projectInfo.RequestMasterAccess(currentUserAccessor);

        var groupIds = projectInfo.GroupTree.GetChildGroupIdsIncludingThis(groupId);
        var characters = await characterInfoRepository.GetCharacterInfosByGroups(groupId.ProjectId, groupIds);
        return await MapAllToDto(characters);
    }

    /// <summary>
    /// Игроки забираются одним запросом на всех персонажей сразу.
    /// </summary>
    /// <remarks>
    /// Здесь был <c>Task.WhenAll(characters.Select(MapToDto))</c>, а внутри каждого маппинга —
    /// свой поход в БД за игроком. DAL у нас на EF6, где контекст не потокобезопасен и
    /// перекрывающихся асинхронных операций не допускает: на группе с несколькими сыгранными
    /// ролями это падало с «A second operation started on this context» и уводило соединение в
    /// закрытое состояние. Заодно N персонажей давали N запросов.
    /// </remarks>
    private async Task<IReadOnlyCollection<CharacterInfo>> MapAllToDto(IReadOnlyCollection<DomainCharacterInfo> characters)
    {
        var approvedClaims = await claimInfoRepository.GetApprovedClaimInfos(characters);
        return [.. characters.Select(character => MapToDto(character, approvedClaims))];
    }

    private CharacterInfo MapToDto(
        DomainCharacterInfo character,
        IReadOnlyDictionary<CharacterIdentification, ClaimInfo> approvedClaims)
    {
        // ProjectInfo несёт сам агрегат — отдельный запрос метаданных не нужен.
        var access = AccessArgumentsFactory.Create(character, currentUserAccessor);
        var fields = character.GetFieldLayers(access);

        return
            new CharacterInfo
            {
                CharacterId = character.Id.CharacterId,
                UpdatedAt = character.UpdatedAt,
                IsActive = character.IsActive,
                InGame = character.InGame,
                BusyStatus = ApiInfoBuilder.ToBusyStatus(character.GetBusyStatus()),
                Groups = ApiInfoBuilder.ToGroupHeaders([.. character.DirectGroups]),
                AllGroups = ApiInfoBuilder.ToGroupHeaders([.. character.ParentGroupsToTop]),
                Fields = [.. fields.GetSortedFieldsForView().Select(ApiInfoBuilder.ToFieldValue)],
#pragma warning disable CS0612 // Type or member is obsolete
                PlayerUserId = character.ApprovedClaim?.PlayerId.Value,
#pragma warning restore CS0612 // Type or member is obsolete
                CharacterDescription = character.Description.Value,
                CharacterName = character.CharacterName,
                PlayerInfo = approvedClaims.GetValueOrDefault(character.Id) is { } approvedClaim
                    ? ApiInfoBuilder.CreatePlayerInfo(approvedClaim)
                    : null,
                Claims = ApiInfoBuilder.ToClaimHeaders(character.Claims),
                CharacterType = ApiInfoBuilder.ToApiCharacterType(character.CharacterTypeInfo.CharacterType),
                CharacterVisibility = ApiInfoBuilder.ToApiCharacterVisibility(character.CharacterTypeInfo.CharacterVisibility),
                IsHot = character.CharacterTypeInfo.IsHot,
                IsAcceptingClaims = character.CharacterTypeInfo.IsAcceptingClaims,
                SlotLimit = character.CharacterTypeInfo.SlotLimit,
                SlotName = character.CharacterTypeInfo.SlotName,
            };
    }

    public async Task<CharacterHeader> CreateCharacter(ProjectIdentification projectId, CreateCharacterRequest request)
    {
        var characterTypeInfo = CreateCharacterRequestMapper.ToCharacterTypeInfo(request);

        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);

        EnsureSlotNamePresent(characterTypeInfo, projectInfo);

        var fieldsToSet = BuildFieldsFromRequest(projectInfo, request.FieldValues);

        // Группы клиент API не задаёт (ADR012 §6). Пустой список передать нельзя: в проекте
        // с обычными группами он считается ошибкой валидации (#6765).
        var characterId = await characterService.AddCharacter(new AddCharacterRequest(
            projectId,
            [projectInfo.GroupTree.RootGroupId],
            characterTypeInfo,
            fieldsToSet));

        var character = await characterInfoRepository.GetCharacterInfo(characterId);
        return BuildCharacterHeader(projectId, character.Id.CharacterId, character.UpdatedAt, character.IsActive);
    }

    public async Task<CharacterInfo> SetCharacterSettings(CharacterIdentification characterId, CharacterSettingsRequest request)
    {
        var characterTypeInfo = CreateCharacterRequestMapper.ToCharacterTypeInfo(request);

        var projectInfo = await projectMetadataRepository.GetProjectMetadata(characterId.ProjectId);

        EnsureSlotNamePresent(characterTypeInfo, projectInfo);

        await characterService.SetTypeSettings(characterId, characterTypeInfo);

        return await GetCharacterInfo(characterId);
    }

    public async Task SetCharacterFields(CharacterIdentification characterId, Dictionary<int, JsonElement> fieldValues)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(characterId.ProjectId);

        var fieldsToSet = BuildFieldsFromRequest(projectInfo, fieldValues);

        await characterService.SetFields(characterId, fieldsToSet);
    }

    /// <summary>
    /// Шаблон без имени в проекте без поля имени — ошибка запроса (400). Само правило живёт
    /// в <see cref="CharacterTypeInfo.GetSlotCharacterName"/>, здесь только понятный клиенту текст.
    /// </summary>
    private static void EnsureSlotNamePresent(CharacterTypeInfo characterTypeInfo, ProjectInfo projectInfo)
    {
        try
        {
            _ = characterTypeInfo.GetSlotCharacterName(projectInfo);
        }
        catch (FieldRequiredException ex)
        {
            throw new ArgumentException("Для шаблона нужно указать slotName: в проекте нет поля с именем персонажа", ex);
        }
    }

    /// <summary>
    /// Поля из тела запроса. Неизвестное проекту поле — ошибка запроса (400), а не «не найдено» (404):
    /// 404 здесь означает, что нет самого персонажа или проекта.
    /// </summary>
    private static FieldLayerContainer BuildFieldsFromRequest(ProjectInfo projectInfo, Dictionary<int, JsonElement> fieldValues)
    {
        try
        {
            return new FieldLayerContainer(projectInfo, FieldValueConverter.ConvertToStringValues(projectInfo, fieldValues));
        }
        catch (JoinRpgEntityNotFoundException ex)
        {
            // Без paramName: текст уходит телом 400 клиенту внешнего API.
            throw new ArgumentException(ex.Message, ex);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            // Ловим здесь, а не в контроллере: нечисловое значение из запроса — ошибка клиента (400),
            // а такое же значение из базы — порча данных, и там нужен 500.
            throw new ArgumentException("Значение поля со списком вариантов должно состоять из числовых идентификаторов вариантов", ex);
        }
    }
}
