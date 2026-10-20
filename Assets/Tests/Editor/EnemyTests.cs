using NUnit.Framework;
using UnityEngine;

// EditMode-тесты слуха врагов-заражённых и шины шума. asmdef нет намеренно:
// папка Editor попадает в Assembly-CSharp-Editor (видит наш код + NUnit).
public class EnemyTests
{
    // ---- EnemyHearingLogic ----

    [Test]
    public void CanHear_InsideRadius_True()
    {
        var hearing = new EnemyHearingLogic(1f);
        Assert.IsTrue(hearing.CanHear(Vector3.zero, new Vector3(3f, 0f, 4f), 10f, 0f),
            "шум в радиусе 10 при расстоянии 5 должен быть слышен");
    }

    [Test]
    public void CanHear_OutsideRadius_False()
    {
        var hearing = new EnemyHearingLogic(1f);
        Assert.IsFalse(hearing.CanHear(Vector3.zero, new Vector3(30f, 0f, 0f), 10f, 0f),
            "шум за радиусом должен быть не слышен");
    }

    [Test]
    public void CanHear_NegativeRadius_False()
    {
        var hearing = new EnemyHearingLogic(1f);
        Assert.IsFalse(hearing.CanHear(Vector3.zero, Vector3.zero, -5f, 0f));
    }

    [Test]
    public void Sensitivity_ScalesRadius()
    {
        var deaf = new EnemyHearingLogic(0.5f);
        // Расстояние 6 при радиусе 10: эффективный радиус = 5 → не слышит.
        Assert.IsFalse(deaf.CanHear(Vector3.zero, new Vector3(6f, 0f, 0f), 10f, 0f));

        var normal = new EnemyHearingLogic(1f);
        Assert.IsTrue(normal.CanHear(Vector3.zero, new Vector3(6f, 0f, 0f), 10f, 0f));
    }

    [Test]
    public void RegisterNoise_And_Age()
    {
        var hearing = new EnemyHearingLogic(1f);
        hearing.RegisterNoise(new Vector3(5f, 0f, 0f), 2f);

        Assert.IsTrue(hearing.HasHeard);
        Assert.AreEqual(new Vector3(5f, 0f, 0f), hearing.LastNoisePosition);
        Assert.AreEqual(0f, hearing.NoiseAge(2f));

        Assert.AreEqual(3f, hearing.NoiseAge(5f));
    }

    [Test]
    public void NoiseAge_NoNoise_ReturnsMax()
    {
        var hearing = new EnemyHearingLogic(1f);
        Assert.AreEqual(float.MaxValue, hearing.NoiseAge(100f));
    }

    [Test]
    public void ShouldInvestigate_RespectsMemory()
    {
        var hearing = new EnemyHearingLogic(1f);
        hearing.RegisterNoise(Vector3.zero, 0f);

        Assert.IsTrue(hearing.ShouldInvestigate(5f, 6f), "шум свежий — идём проверять");
        Assert.IsFalse(hearing.ShouldInvestigate(7f, 6f), "шум старше памяти — забыть");
    }

    [Test]
    public void Clear_ForgetsNoise()
    {
        var hearing = new EnemyHearingLogic(1f);
        hearing.RegisterNoise(new Vector3(1f, 0f, 0f), 0f);
        hearing.Clear();

        Assert.IsFalse(hearing.HasHeard);
        Assert.AreEqual(0f, hearing.LastNoisePosition.x);
    }

    // ---- NoiseEvent ----

    [Test]
    public void NoiseEvent_Publishes_And_Reset()
    {
        NoiseEvent.Reset();
        int count = 0;
        NoiseEvent.Noise captured = default;

        NoiseEvent.OnNoise += n => { count++; captured = n; };
        NoiseEvent.Publish(new Vector3(1f, 2f, 3f), 15f, null);

        Assert.AreEqual(1, count);
        Assert.AreEqual(15f, captured.Radius);
        Assert.AreEqual(new Vector3(1f, 2f, 3f), captured.Position);

        NoiseEvent.Reset();
        NoiseEvent.Publish(Vector3.zero, 10f, null);
        Assert.AreEqual(1, count, "после Reset подписки сброшены");
    }

    [Test]
    public void NoiseEvent_ZeroRadius_NotPublished()
    {
        NoiseEvent.Reset();
        int count = 0;
        NoiseEvent.OnNoise += _ => count++;

        NoiseEvent.Publish(Vector3.zero, 0f, null);
        Assert.AreEqual(0, count, "шум с нулевым радиусом не публикуется");
        NoiseEvent.Reset();
    }
}
