namespace JoinRpg.Domain.CharacterFields;

/// <summary>
/// Всё, что <see cref="IFieldDefaultValueGenerator"/> знает о персонаже и заявке, поля которых сохраняются.
/// </summary>
/// <param name="CharacterName">
/// Текущее имя персонажа; <c>null</c>, если персонаж не сохраняется (заявка ещё не принята).
/// </param>
/// <param name="ApprovedPlayerId">Игрок принятой заявки; <c>null</c>, если принятой заявки нет.</param>
/// <remarks>
/// TODO: заменить на передачу подходящих доменных типов (заголовок персонажа и заголовок заявки с игроком),
/// когда они появятся. <see cref="DomainTypes.Characters.CharacterInfo"/> не подходит: он снят до начала
/// операции, а здесь нужно состояние посреди неё — например, заявка, которую принимают прямо сейчас.
/// </remarks>
public record class FieldDefaultValueContext(string? CharacterName, UserIdentification? ApprovedPlayerId);
