namespace JoinRpg.DomainTypes.ProjectMetadata;

/// <summary>
/// Привязка к игре КогдаИгры, о которой известны только идентификатор и имя
/// (например, игра удалена на КогдаИгре и её даты могут быть не заполнены).
/// </summary>
public record KogdaIgraGameLink(KogdaIgraIdentification Id, string Name);
