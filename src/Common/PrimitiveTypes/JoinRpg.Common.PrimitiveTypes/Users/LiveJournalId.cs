namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>Логин пользователя в LiveJournal.</summary>
/// <param name="Value">Логин LiveJournal.</param>
[TypedStringValue]
public partial record LiveJournalId(string Value);
