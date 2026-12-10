using NUnit.Framework;

// EditMode-тесты логики выносливости (расход на бег, пауза регенерации, истощение).
public class StaminaTests
{
    [Test]
    public void Sprint_DrainsStaminaAtRate()
    {
        var logic = new PlayerStaminaLogic(max: 100f, runDrainPerSecond: 18f);
        logic.Tick(1f, sprinting: true);

        Assert.AreEqual(82f, logic.Current, 0.01f);
        Assert.IsTrue(logic.CanRun);
        Assert.IsFalse(logic.IsExhausted);
    }

    [Test]
    public void Regen_WaitsForDelay_ThenRestores()
    {
        var logic = new PlayerStaminaLogic(max: 100f, regenPerSecond: 12f, regenDelay: 1.5f);
        logic.Tick(1f, sprinting: true);          // 82
        logic.Tick(1f, sprinting: false);         // пауза ещё не вышла -> 82
        Assert.AreEqual(82f, logic.Current, 0.01f);

        logic.Tick(1f, sprinting: false);         // пауза прошла, реген за этот кадр
        Assert.Greater(logic.Current, 82f);
    }

    [Test]
    public void ZeroStamina_ExhaustsAndBlocksRunUntilThreshold()
    {
        var logic = new PlayerStaminaLogic(
            max: 100f, runDrainPerSecond: 100f, regenPerSecond: 10f,
            regenDelay: 0f, exhaustionRecovery: 20f);

        logic.Tick(1f, sprinting: true);          // 0
        Assert.AreEqual(0f, logic.Current, 0.01f);
        Assert.IsTrue(logic.IsExhausted);
        Assert.IsFalse(logic.CanRun, "на нуле бег запрещён");

        // Восстанавливаемся ниже порога — бег всё ещё запрещён.
        logic.Tick(1f, sprinting: false);         // 10
        Assert.IsTrue(logic.IsExhausted, "10 меньше порога 20");
        Assert.IsFalse(logic.CanRun);

        logic.Tick(1f, sprinting: false);         // 20 — порог достигнут
        Assert.IsFalse(logic.IsExhausted);
        Assert.IsTrue(logic.CanRun, "бег разрешён после восстановления");

        logic.Tick(1f, sprinting: true);          // снова тратим
        Assert.Less(logic.Current, 20f);
    }

    [Test]
    public void Exhausted_StaysBlockedBelowRecoveryThreshold()
    {
        var logic = new PlayerStaminaLogic(max: 100f, runDrainPerSecond: 200f);
        logic.Tick(1f, sprinting: true);
        Assert.IsTrue(logic.IsExhausted);

        // Реген до порога 20 требует времени; при паузе 1.5с за один тик не набрать.
        logic.Tick(0.1f, sprinting: false);
        Assert.IsTrue(logic.IsExhausted);
        Assert.IsFalse(logic.CanRun);
    }

    [Test]
    public void TrySpend_NotEnough_ChangesNothing()
    {
        var logic = new PlayerStaminaLogic(max: 100f, runDrainPerSecond: 80f);
        logic.Tick(1f, sprinting: true);          // 20

        Assert.IsFalse(logic.TrySpend(25f), "25 не хватает из 20");
        Assert.AreEqual(20f, logic.Current, 0.01f);
    }

    [Test]
    public void TrySpend_ExactCost_MarksExhausted()
    {
        var logic = new PlayerStaminaLogic(max: 100f, runDrainPerSecond: 80f);
        logic.Tick(1f, sprinting: true);          // 20
        Assert.IsTrue(logic.TrySpend(20f));
        Assert.AreEqual(0f, logic.Current, 0.01f);
        Assert.IsTrue(logic.IsExhausted);
    }

    [Test]
    public void Restore_ClearsExhaustionAtThreshold()
    {
        var logic = new PlayerStaminaLogic(max: 100f, runDrainPerSecond: 100f, exhaustionRecovery: 20f);
        logic.Tick(1f, sprinting: true);          // 0, истощение
        logic.Restore(10f);
        Assert.IsTrue(logic.IsExhausted, "10 меньше порога 20");
        logic.Restore(15f);
        Assert.IsFalse(logic.IsExhausted);
        Assert.IsTrue(logic.CanRun);
    }

    [Test]
    public void Refill_RestoresFullAndClearsExhaustion()
    {
        var logic = new PlayerStaminaLogic(max: 100f, runDrainPerSecond: 100f);
        logic.Tick(1f, sprinting: true);
        logic.Refill();

        Assert.AreEqual(100f, logic.Current, 0.01f);
        Assert.IsFalse(logic.IsExhausted);
        Assert.IsTrue(logic.CanRun);
    }

    [Test]
    public void SprintBelowZero_ClampsToZero()
    {
        var logic = new PlayerStaminaLogic(max: 100f, runDrainPerSecond: 500f);
        logic.Tick(1f, sprinting: true);
        Assert.AreEqual(0f, logic.Current, 0.01f);
        Assert.IsTrue(logic.IsExhausted);
    }
}
