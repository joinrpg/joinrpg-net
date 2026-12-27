### Добавлено
- `[TypedEntityId]`: `TryParseExact` принимает только каноническую строку из `ToString()` (`GameId(5)`, но не `5`), `ExactPattern` — регулярное выражение той же формы. Сгенерированный тип реализует `ITypedEntityId<T>`, поэтому нужен `JoinRpg.Common.PrimitiveTypes` той же версии. ([#6841](https://github.com/joinrpg/joinrpg-net/pull/6841))
