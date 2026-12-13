using System.Collections.Generic;

// Таблица «SoundId -> путь внутри Resources» для всех звуков проекта.
// Единственное место, где записаны имена файлов: если клип переименован, правится только строка здесь.
public static class AudioCatalog
{
    // Префикс всех звуковых клипов в Resources (папка Assets/Resources/Audio).
    public const string ResourcesRoot = "Audio/";

    private static readonly Dictionary<SoundId, string> Paths = new Dictionary<SoundId, string>
    {
        // Музыка, радио, эмбиент
        { SoundId.MenuTheme, ResourcesRoot + "Music/menu_theme" },
        { SoundId.RadioDevilWoman, ResourcesRoot + "Music/radio_devil_woman" },
        { SoundId.RadioThatsLife, ResourcesRoot + "Music/radio_thats_life" },
        { SoundId.RadioItsBeenALong, ResourcesRoot + "Music/radio_its_been_a_long" },
        { SoundId.RadioAutumnLeaves, ResourcesRoot + "Music/radio_autumn_leaves" },
        { SoundId.AmbDiner, ResourcesRoot + "Music/amb_diner" },
        { SoundId.AmbStreet, ResourcesRoot + "Music/amb_street" },
        { SoundId.MysteryTheme, ResourcesRoot + "Music/mystery_theme" },
        { SoundId.MysteryThemeAlt, ResourcesRoot + "Music/mystery_theme_alt" },
        { SoundId.RainLoop, ResourcesRoot + "Ambient/rain_loop" },

        // Игрок
        { SoundId.StepFast, ResourcesRoot + "Player/step_fast" },
        { SoundId.StepConcrete, ResourcesRoot + "Player/step_concrete" },
        { SoundId.StepIndoor, ResourcesRoot + "Player/step_indoor" },
        { SoundId.Breath, ResourcesRoot + "Player/breath" },
        { SoundId.Hurt, ResourcesRoot + "Player/hurt" },
        { SoundId.LowHp, ResourcesRoot + "Player/low_hp" },
        { SoundId.HealPills, ResourcesRoot + "Player/heal_pills" },
        { SoundId.StaminaExhausted, ResourcesRoot + "Player/stamina_exhausted" },

        // Оружие и бой
        { SoundId.ShotIndoor, ResourcesRoot + "Combat/shot_indoor" },
        { SoundId.ShotOutdoor, ResourcesRoot + "Combat/shot_outdoor" },
        { SoundId.ReloadRevolver, ResourcesRoot + "Combat/reload_revolver" },
        { SoundId.RevolverSpin, ResourcesRoot + "Combat/revolver_spin" },
        { SoundId.RevolverClose, ResourcesRoot + "Combat/revolver_close" },
        { SoundId.BloodHit, ResourcesRoot + "Combat/blood_hit" },
        { SoundId.PlayerDeath, ResourcesRoot + "Combat/player_death" },
        { SoundId.MonsterVoice, ResourcesRoot + "Combat/monster_voice" },
        { SoundId.MonsterDeath, ResourcesRoot + "Combat/monster_death" },
        { SoundId.MonsterDeathAlt, ResourcesRoot + "Combat/monster_death_alt" },

        // Интерфейс
        { SoundId.UiClick, ResourcesRoot + "UI/ui_click" },
        { SoundId.InventoryOpen, ResourcesRoot + "UI/inventory_open" },
        { SoundId.ItemPickup, ResourcesRoot + "UI/item_pickup" },
        { SoundId.QuickSlot, ResourcesRoot + "UI/quick_slot" },
        { SoundId.Notify, ResourcesRoot + "UI/notify" },
        { SoundId.Typewriter, ResourcesRoot + "UI/typewriter" },

        // Голоса NPC
        { SoundId.ManMumble1, ResourcesRoot + "NPC/man_mumble_1" },
        { SoundId.ManMumble2, ResourcesRoot + "NPC/man_mumble_2" },
        { SoundId.ManMumble3, ResourcesRoot + "NPC/man_mumble_3" },
        { SoundId.WomanMumble, ResourcesRoot + "NPC/woman_mumble" }
    };

    // Все известные соответствия: нужны тестам и редактору для проверки полноты каталога.
    public static IReadOnlyDictionary<SoundId, string> All => Paths;

    // Путь к клипу внутри Resources или null, если звук в каталоге не описан.
    public static string GetPath(SoundId id)
    {
        return Paths.TryGetValue(id, out string path) ? path : null;
    }
}
