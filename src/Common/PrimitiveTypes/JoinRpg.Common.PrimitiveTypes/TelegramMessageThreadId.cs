namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>
/// Идентификатор темы (топика) форума в супергруппе Telegram — <c>message_thread_id</c> в Bot API.
/// Это <c>message_id</c> служебного сообщения о создании темы, поэтому 32-битный и положительный.
/// </summary>
[TypedEntityId]
public partial record TelegramMessageThreadId(int Value);
