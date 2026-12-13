// Идентификаторы всех звуков игры; путь к файлу для каждого значения лежит в AudioCatalog.
// Enum — единственная точка правды для кода: имя звука не пишется строкой в игровых системах.
public enum SoundId
{
    None = 0,

    // Музыка, радио и эмбиент сцен
    MenuTheme,
    RadioDevilWoman,
    RadioThatsLife,
    RadioItsBeenALong,
    RadioAutumnLeaves,
    AmbDiner,
    AmbStreet,
    MysteryTheme,
    MysteryThemeAlt,
    RainLoop,

    // Игрок
    StepFast,
    StepConcrete,
    StepIndoor,
    Breath,
    Hurt,
    LowHp,
    HealPills,
    StaminaExhausted,

    // Оружие и бой
    ShotIndoor,
    ShotOutdoor,
    ReloadRevolver,
    RevolverSpin,
    RevolverClose,
    BloodHit,
    PlayerDeath,
    MonsterVoice,
    MonsterDeath,
    MonsterDeathAlt,

    // Интерфейс
    UiClick,
    InventoryOpen,
    ItemPickup,
    QuickSlot,
    Notify,
    Typewriter,

    // Голоса NPC
    ManMumble1,
    ManMumble2,
    ManMumble3,
    WomanMumble
}
