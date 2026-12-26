namespace JoinRpg.Mcp;

/// <summary>
/// Сколько символов текста ещё можно отдать в одном ответе инструмента: ответ целиком попадает
/// в контекст модели (ADR035 §4).
/// </summary>
internal sealed class McpTextBudget
{
    /// <summary>Примерно 7–10 тысяч токенов на русском тексте.</summary>
    public const int MaxTextLength = 20_000;

    private int left = MaxTextLength;

    /// <summary>Учитывает тексты, которые отдаются в любом случае.</summary>
    public void Spend(params string?[] texts) => left -= texts.Sum(text => text?.Length ?? 0);

    /// <summary>
    /// Помещается ли текст. Если нет, бюджет не тратится — следующий, более короткий, ещё может поместиться.
    /// </summary>
    /// <param name="text">Текст.</param>
    /// <param name="force">Отдать, даже если не помещается.</param>
    public bool TrySpend(string text, bool force)
    {
        if (!force && text.Length > left)
        {
            return false;
        }

        left -= text.Length;
        return true;
    }
}
