// Логика бумажки состояния здоровья: выбирает цвет по доле HP без привязки к UI.

// Вид бумажки здоровья: зелёная (норма), жёлтая (тяжело), красная (критично).
public enum HealthTicketKind
{
    Green,
    Yellow,
    Red,
}

public static class HealthTicketState
{
    // Пороги: >= 75% зелёная, >= 50% жёлтая, ниже 50% красная.
    // Без валидного максимума или при нулевом HP бумажка красная.
    public static HealthTicketKind Evaluate(float current, float max)
    {
        if (max <= 0f || current <= 0f) return HealthTicketKind.Red;

        float ratio = current / max;
        if (ratio >= 0.75f) return HealthTicketKind.Green;
        if (ratio >= 0.50f) return HealthTicketKind.Yellow;
        return HealthTicketKind.Red;
    }
}
