using NUnit.Framework;

// EditMode-тесты боевой логики (магазин/темп/перезарядка и миниигра кольца).
// asmdef нет намеренно: папка Editor попадает в Assembly-CSharp-Editor, который видит
// и наш код из Assembly-CSharp, и NUnit.
public class CombatTests
{
    // ---- WeaponLogic ----

    [Test]
    public void Fire_ConsumesAmmo_AndRespectsFireRate()
    {
        var logic = new WeaponLogic(magazineSize: 6, fireInterval: 0.5f, reloadTime: 1f);

        Assert.IsTrue(logic.Fire(0f), "первый выстрел должен пройти");
        Assert.AreEqual(5, logic.InMagazine);

        // Слишком рано — интервал не прошёл.
        Assert.IsFalse(logic.Fire(0.2f), "выстрел раньше интервала должен быть отклонён");
        Assert.AreEqual(5, logic.InMagazine);

        // Интервал прошёл.
        Assert.IsTrue(logic.Fire(0.5f));
        Assert.AreEqual(4, logic.InMagazine);
    }

    [Test]
    public void Fire_EmptyMagazine_ReturnsFalse()
    {
        var logic = new WeaponLogic(magazineSize: 2, fireInterval: 0f, reloadTime: 1f);

        Assert.IsTrue(logic.Fire(0f));
        Assert.IsTrue(logic.Fire(0f));
        Assert.IsFalse(logic.Fire(0f), "пустой магазин стрелять не должен");
        Assert.AreEqual(0, logic.InMagazine);
    }

    [Test]
    public void Reload_Tick_FillsMagazine_AndCompletes()
    {
        var logic = new WeaponLogic(magazineSize: 6, fireInterval: 0f, reloadTime: 1f);
        logic.Fire(0f);
        logic.Fire(0f);
        Assert.AreEqual(4, logic.InMagazine);

        Assert.IsTrue(logic.TryStartReload());
        Assert.IsTrue(logic.IsReloading);

        Assert.IsFalse(logic.Tick(0.5f), "перезарядка ещё не завершена");
        Assert.IsTrue(logic.IsReloading);

        Assert.IsTrue(logic.Tick(0.6f), "перезарядка должна завершиться");
        Assert.IsFalse(logic.IsReloading);
        Assert.AreEqual(4, logic.InMagazine, "Tick не заполняет магазин сам — только завершает таймер");

        // Патроны доливает контроллер из инвентаря через FillFromAmmo.
        int loaded = logic.FillFromAmmo(available: 2);
        Assert.AreEqual(2, loaded);
        Assert.AreEqual(6, logic.InMagazine);
    }

    [Test]
    public void Reload_WithZeroAvailable_LeavesMagazineEmpty()
    {
        var logic = new WeaponLogic(magazineSize: 6, fireInterval: 0f, reloadTime: 1f);
        for (int i = 0; i < 6; i++) Assert.IsTrue(logic.Fire(0f));
        Assert.AreEqual(0, logic.InMagazine);

        Assert.IsTrue(logic.TryStartReload());
        Assert.IsTrue(logic.Tick(1f));

        int loaded = logic.FillFromAmmo(available: 0);
        Assert.AreEqual(0, loaded, "из нуля патронов в магазин ничего не попадает");
        Assert.AreEqual(0, logic.InMagazine, "магазин остаётся пустым без патронов в инвентаре");
    }

    [Test]
    public void Reload_NotStarted_WhenFull_OrAlreadyReloading()
    {
        var logic = new WeaponLogic(magazineSize: 4, fireInterval: 0f, reloadTime: 1f);
        Assert.IsFalse(logic.TryStartReload(), "полный магазин перезаряжать не нужно");

        logic.Fire(0f);
        Assert.IsTrue(logic.TryStartReload());
        Assert.IsFalse(logic.TryStartReload(), "повторный старт перезарядки запрещён");
    }

    [Test]
    public void ReloadProgress_GoesFromZeroToOne()
    {
        var logic = new WeaponLogic(magazineSize: 4, fireInterval: 0f, reloadTime: 2f);
        logic.Fire(0f);
        logic.TryStartReload();

        Assert.AreEqual(0f, logic.ReloadProgress, 0.0001f);
        logic.Tick(1f);
        Assert.AreEqual(0.5f, logic.ReloadProgress, 0.0001f);
    }

    [Test]
    public void CompleteReloadImmediately_EndsReload_ThenFillFromAmmoLoads()
    {
        var logic = new WeaponLogic(magazineSize: 5, fireInterval: 0f, reloadTime: 2f);
        logic.Fire(0f);
        logic.TryStartReload();

        logic.CompleteReloadImmediately();
        Assert.IsFalse(logic.IsReloading);
        Assert.AreEqual(4, logic.InMagazine, "досрочное завершение не заполняет магазин само");

        int loaded = logic.FillFromAmmo(available: 1);
        Assert.AreEqual(1, loaded);
        Assert.AreEqual(5, logic.InMagazine);
    }

    [Test]
    public void FillFromAmmo_TakesOnlyWhatFits()
    {
        var logic = new WeaponLogic(magazineSize: 6, fireInterval: 0f, reloadTime: 1f);
        logic.Fire(0f);
        logic.Fire(0f);
        logic.Fire(0f);
        logic.Fire(0f); // осталось 2, не хватает 4

        int taken = logic.FillFromAmmo(available: 10);

        Assert.AreEqual(4, taken, "нельзя взять больше, чем до полного магазина");
        Assert.AreEqual(6, logic.InMagazine);
    }

    [Test]
    public void FillFromAmmo_LimitedByAvailable()
    {
        var logic = new WeaponLogic(magazineSize: 6, fireInterval: 0f, reloadTime: 1f);
        logic.Fire(0f); // осталось 5, до полного не хватает 1

        int taken = logic.FillFromAmmo(available: 2);

        Assert.AreEqual(1, taken, "в магазин влезает только 1 патрон");
        Assert.AreEqual(6, logic.InMagazine);
    }

    // ---- ReloadMinigameLogic ----

    [Test]
    public void Minigame_Marker_SweepsAndBounces()
    {
        var logic = new ReloadMinigameLogic(sweepSpeed: 1f, zoneCenter: 0.5f, zoneHalfWidth: 0.1f);
        Assert.AreEqual(0f, logic.Position, 0.0001f);

        logic.Tick(0.5f);
        Assert.AreEqual(0.5f, logic.Position, 0.0001f);

        logic.Tick(1f); // доходит до 1.5 → отражается в 0.5
        Assert.AreEqual(0.5f, logic.Position, 0.0001f);
    }

    [Test]
    public void Minigame_Zone_Detection()
    {
        var logic = new ReloadMinigameLogic(1f, zoneCenter: 0.5f, zoneHalfWidth: 0.1f);
        Assert.IsTrue(logic.IsInZone(0.5f));
        Assert.IsTrue(logic.IsInZone(0.6f));
        Assert.IsFalse(logic.IsInZone(0.61f));
        Assert.IsFalse(logic.IsInZone(0.39f));
    }

    [Test]
    public void Minigame_Tap_ReportsSuccessAndAccuracy()
    {
        var logic = new ReloadMinigameLogic(1f, zoneCenter: 0.5f, zoneHalfWidth: 0.1f);

        // Двигаем бегунок в центр зоны (0.5).
        logic.Tick(0.5f);
        Assert.AreEqual(0.5f, logic.Position, 0.0001f);

        Assert.IsTrue(logic.TryTap(out float accuracy));
        Assert.AreEqual(1f, accuracy, 0.0001f);
    }

    [Test]
    public void Minigame_Tap_OutsideZone_IsMiss()
    {
        var logic = new ReloadMinigameLogic(1f, zoneCenter: 0.5f, zoneHalfWidth: 0.1f);

        // Бегунок на 0 — вне зоны.
        Assert.IsFalse(logic.TryTap(out float accuracy));
        Assert.AreEqual(0f, accuracy, 0.0001f);
    }

    [Test]
    public void Minigame_WrappedZone_DetectsAtEdges()
    {
        // Зона вокруг нуля: 0.9..1 и 0..0.1.
        var logic = new ReloadMinigameLogic(1f, zoneCenter: 0f, zoneHalfWidth: 0.1f);
        Assert.IsTrue(logic.IsInZone(0f));
        Assert.IsTrue(logic.IsInZone(0.95f));
        Assert.IsFalse(logic.IsInZone(0.5f));
    }
}
