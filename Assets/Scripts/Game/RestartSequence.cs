// Логика рестарта после смерти: экран смерти -> затемнение -> загрузка сцены -> проявление.
// Без MonoBehaviour и UnityEngine, чтобы переходы и тайминги проверялись EditMode-тестами.
public sealed class RestartSequence
{
    public enum Phase
    {
        Idle,
        DeathScreen,
        FadeOut,
        ReloadPending,
        FadeIn
    }

    // Тайминги подобраны под темп игры: надпись появляется быстро, затемнение заметное.
    public const float DeathScreenFadeDuration = 0.25f;
    public const float FadeOutDuration = 0.6f;
    public const float FadeInDuration = 0.4f;

    // Плотность чёрного под надписью «Вы погибли»: сцена видна, но понятно, что проиграл.
    public const float DeathScreenAlpha = 0.65f;

    // Запрос на перезагрузку сцены. Подписчик сам решает, когда её загрузить.
    public event System.Action ReloadRequested;

    private float _elapsed;

    public Phase CurrentPhase { get; private set; } = Phase.Idle;
    public float OverlayAlpha { get; private set; }

    // Клавишу принимаем только когда надпись уже проявилась: иначе случайное нажатие
    // в кадре смерти сразу уводит в затемнение и игрок не видит экран смерти.
    public bool AcceptsRestartInput => CurrentPhase == Phase.DeathScreen && _elapsed >= DeathScreenFadeDuration;

    // Гибель игрока: показываем экран смерти.
    public void BeginDeath()
    {
        CurrentPhase = Phase.DeathScreen;
        _elapsed = 0f;
        OverlayAlpha = 0f;
    }

    // Игрок нажал клавишу на экране смерти — начинаем затемнение.
    public bool TryBeginFadeOut()
    {
        if (!AcceptsRestartInput) return false;

        CurrentPhase = Phase.FadeOut;
        _elapsed = 0f;
        return true;
    }

    // Запрос на загрузку уже отправлен: держим чёрный экран, пока сцена не загрузится.
    public void MarkReloadIssued()
    {
        if (CurrentPhase != Phase.FadeOut && CurrentPhase != Phase.ReloadPending) return;

        CurrentPhase = Phase.ReloadPending;
        OverlayAlpha = 1f;
    }

    // Сцена загружена: чёрный экран плавно уходит.
    public void BeginReveal()
    {
        CurrentPhase = Phase.FadeIn;
        _elapsed = 0f;
        OverlayAlpha = 1f;
    }

    // Сброс в исходное состояние (например, при выходе из Play Mode без domain reload).
    public void Reset()
    {
        CurrentPhase = Phase.Idle;
        _elapsed = 0f;
        OverlayAlpha = 0f;
    }

    // Продвижение по времени. Вызывается каждый кадр на unscaled-времени: время в игре
    // на экране смерти остановлено, а тайминги должны идти.
    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0f || CurrentPhase == Phase.Idle) return;

        _elapsed += deltaTime;

        switch (CurrentPhase)
        {
            case Phase.DeathScreen:
                OverlayAlpha = Lerp(0f, DeathScreenAlpha, _elapsed / DeathScreenFadeDuration);
                break;

            case Phase.FadeOut:
                OverlayAlpha = Lerp(DeathScreenAlpha, 1f, _elapsed / FadeOutDuration);
                if (_elapsed >= FadeOutDuration)
                {
                    OverlayAlpha = 1f;
                    CurrentPhase = Phase.ReloadPending;
                    ReloadRequested?.Invoke();
                }
                break;

            case Phase.ReloadPending:
                OverlayAlpha = 1f;
                break;

            case Phase.FadeIn:
                OverlayAlpha = 1f - Clamp01(_elapsed / FadeInDuration);
                if (_elapsed >= FadeInDuration)
                {
                    OverlayAlpha = 0f;
                    CurrentPhase = Phase.Idle;
                }
                break;
        }
    }

    private static float Clamp01(float value)
    {
        if (value < 0f) return 0f;
        return value > 1f ? 1f : value;
    }

    private static float Lerp(float from, float to, float t)
    {
        return from + (to - from) * Clamp01(t);
    }
}
