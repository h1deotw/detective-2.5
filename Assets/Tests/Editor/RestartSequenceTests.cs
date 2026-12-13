using NUnit.Framework;

// EditMode-тесты логики рестарта: переходы фаз, тайминги затемнения и приём клавиши.
// Play Mode не нужен: проверяется чистая машина состояний без сцены и UI.
public class RestartSequenceTests
{
    [Test]
    public void BeginDeath_ShowsDeathScreenAndStartsFromTransparent()
    {
        var sequence = new RestartSequence();

        sequence.BeginDeath();

        Assert.AreEqual(RestartSequence.Phase.DeathScreen, sequence.CurrentPhase);
        Assert.AreEqual(0f, sequence.OverlayAlpha);
    }

    [Test]
    public void DeathScreen_FadesToConfiguredAlphaAndStops()
    {
        var sequence = new RestartSequence();
        sequence.BeginDeath();

        sequence.Tick(RestartSequence.DeathScreenFadeDuration * 0.5f);
        Assert.That(sequence.OverlayAlpha, Is.GreaterThan(0f).And.LessThan(RestartSequence.DeathScreenAlpha));

        sequence.Tick(RestartSequence.DeathScreenFadeDuration);
        Assert.AreEqual(RestartSequence.DeathScreenAlpha, sequence.OverlayAlpha);

        sequence.Tick(5f);
        Assert.AreEqual(RestartSequence.DeathScreenAlpha, sequence.OverlayAlpha);
    }

    [Test]
    public void RestartInput_IgnoredUntilDeathScreenIsVisible()
    {
        var sequence = new RestartSequence();
        sequence.BeginDeath();

        Assert.IsFalse(sequence.AcceptsRestartInput, "Клавиша не должна срабатывать в первом кадре смерти");
        Assert.IsFalse(sequence.TryBeginFadeOut());

        sequence.Tick(RestartSequence.DeathScreenFadeDuration);

        Assert.IsTrue(sequence.AcceptsRestartInput);
        Assert.IsTrue(sequence.TryBeginFadeOut());
        Assert.AreEqual(RestartSequence.Phase.FadeOut, sequence.CurrentPhase);
    }

    [Test]
    public void FadeOut_RequestsReloadExactlyOnce()
    {
        var sequence = new RestartSequence();
        int requests = 0;
        sequence.ReloadRequested += () => requests++;

        sequence.BeginDeath();
        sequence.Tick(RestartSequence.DeathScreenFadeDuration);
        sequence.TryBeginFadeOut();

        sequence.Tick(RestartSequence.FadeOutDuration * 0.5f);
        Assert.AreEqual(0, requests, "Запрос не должен уходить до полного затемнения");
        Assert.That(sequence.OverlayAlpha, Is.GreaterThan(RestartSequence.DeathScreenAlpha).And.LessThan(1f));

        sequence.Tick(RestartSequence.FadeOutDuration);
        Assert.AreEqual(1, requests);
        Assert.AreEqual(RestartSequence.Phase.ReloadPending, sequence.CurrentPhase);
        Assert.AreEqual(1f, sequence.OverlayAlpha);

        sequence.Tick(2f);
        Assert.AreEqual(1, requests, "Повторный запрос на перезагрузку запрещён");
        Assert.AreEqual(1f, sequence.OverlayAlpha);
    }

    [Test]
    public void Reveal_FadesBlackOutAndReturnsToIdle()
    {
        var sequence = new RestartSequence();
        sequence.BeginDeath();
        sequence.Tick(RestartSequence.DeathScreenFadeDuration);
        sequence.TryBeginFadeOut();
        sequence.Tick(RestartSequence.FadeOutDuration);
        sequence.MarkReloadIssued();

        sequence.BeginReveal();
        Assert.AreEqual(1f, sequence.OverlayAlpha);

        sequence.Tick(RestartSequence.FadeInDuration * 0.5f);
        Assert.That(sequence.OverlayAlpha, Is.GreaterThan(0f).And.LessThan(1f));

        sequence.Tick(RestartSequence.FadeInDuration);
        Assert.AreEqual(0f, sequence.OverlayAlpha);
        Assert.AreEqual(RestartSequence.Phase.Idle, sequence.CurrentPhase);
    }

    [Test]
    public void SecondDeathAfterRestart_WorksAgain()
    {
        var sequence = new RestartSequence();
        sequence.BeginDeath();
        sequence.Tick(RestartSequence.DeathScreenFadeDuration);
        sequence.TryBeginFadeOut();
        sequence.Tick(RestartSequence.FadeOutDuration);
        sequence.MarkReloadIssued();
        sequence.BeginReveal();
        sequence.Tick(RestartSequence.FadeInDuration);

        sequence.BeginDeath();

        Assert.AreEqual(RestartSequence.Phase.DeathScreen, sequence.CurrentPhase);
        Assert.IsFalse(sequence.AcceptsRestartInput);
    }

    [Test]
    public void Tick_WithZeroOrNegativeDelta_DoesNothing()
    {
        var sequence = new RestartSequence();
        sequence.BeginDeath();

        sequence.Tick(0f);
        sequence.Tick(-1f);

        Assert.AreEqual(0f, sequence.OverlayAlpha);
        Assert.IsFalse(sequence.AcceptsRestartInput);
    }

    [Test]
    public void MarkReloadIssued_IgnoredWhileIdle()
    {
        var sequence = new RestartSequence();

        sequence.MarkReloadIssued();

        Assert.AreEqual(RestartSequence.Phase.Idle, sequence.CurrentPhase);
        Assert.AreEqual(0f, sequence.OverlayAlpha);
    }

    [Test]
    public void Reset_ReturnsToInitialState()
    {
        var sequence = new RestartSequence();
        sequence.BeginDeath();
        sequence.Tick(RestartSequence.DeathScreenFadeDuration);

        sequence.Reset();

        Assert.AreEqual(RestartSequence.Phase.Idle, sequence.CurrentPhase);
        Assert.AreEqual(0f, sequence.OverlayAlpha);
    }
}
