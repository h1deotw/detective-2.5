using EndlessExistence.Third_Person_Control.Scripts;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

// Автоматическая настройка сцены для системы взаимодействия (Этап 2):
//   1. Ставит игроку тег "Player" (нужен сенсору ассета).
//   2. Создаёт в сцене InputHandler с привязкой PlayerInput.inputactions
//      (через него ассет ловит клавишу E / клавишу I).
//   3. Добавляет тестовый предмет-аптечку (HealPickup) рядом с игроком.
// Запускается вручную через меню: Tools > Setup Interaction Scene.
public static class InteractionSceneSetup
{
    const string TargetSceneName = "SampleScene";
    const string TagName = "Player";
    const string InputActionsPath =
        "Assets/EndlessExistence/Third Person Control/Input/PlayerInput.inputactions";
    const string HealthItemPrefabPath =
        "Assets/EndlessExistence/Item Interaction/Prefabs/ObjectPrefab/HealthItem 1.prefab";

    // Автозапуск при открытии SampleScene в редакторе (сцена по умолчанию —
    // открывается при запуске проекта), чтобы ничего не нужно было кликать.
    [InitializeOnLoadMethod]
    private static void RegisterSceneHook()
    {
        EditorSceneManager.sceneOpened += (scene, mode) =>
        {
            if (!EditorApplication.isPlaying && scene.name == TargetSceneName)
            {
                EditorApplication.delayCall += Setup;
            }
        };

        // Если сцена уже открыта к моменту загрузки скрипта (первая компиляция)
        if (!EditorApplication.isPlaying &&
            EditorSceneManager.GetActiveScene().name == TargetSceneName)
        {
            EditorApplication.delayCall += Setup;
        }
    }

    [MenuItem("Tools/Setup Interaction Scene")]
    public static void Setup()
    {
        if (EditorApplication.isPlaying) return;

        bool changed = false;

        // 0) Настройка уже выполнена — повторно не трогаем
        bool playerHasTag = false, hasInput = false, hasPickup = false;
        var player = GameObject.Find("Player");
        if (player != null) playerHasTag = player.tag == TagName;
        hasInput = Object.FindObjectOfType<InputHandler>() != null;
        hasPickup = GameObject.Find("HealthPickup (Test)") != null;
        if (playerHasTag && hasInput && hasPickup)
        {
            Debug.Log("[Setup] Взаимодействие уже настроено — пропускаю.");
            return;
        }

        // 1) Тег игрока
        if (player != null)
        {
            if (player.tag != TagName)
            {
                player.tag = TagName;
                changed = true;
                Debug.Log($"[Setup] Игроку назначен тег '{TagName}'.");
            }
        }
        else
        {
            Debug.LogWarning("[Setup] Объект 'Player' не найден в сцене.");
        }

        // 2) InputHandler (нужен для перехвата E/I ассетом)
        if (Object.FindObjectOfType<InputHandler>() == null)
        {
            // Создаём в неактивном состоянии, назначаем playerControls,
            // потом активируем — иначе Awake/OnEnable сработают до назначения.
            var go = new GameObject("InputHandler");
            go.SetActive(false);
            var handler = go.AddComponent<InputHandler>();
            SerializedObject so = new SerializedObject(handler);
            var prop = so.FindProperty("playerControls");
            if (prop != null)
            {
                var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
                if (asset != null)
                {
                    prop.objectReferenceValue = asset;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    Debug.Log($"[Setup] Создан InputHandler с {InputActionsPath}.");
                }
                else
                {
                    Debug.LogError($"[Setup] Не найден ассет ввода: {InputActionsPath}");
                }
            }
            go.SetActive(true);
            changed = true;
        }

        // 3) Тестовый предмет-аптечка
        var pickup = GameObject.Find("HealthPickup (Test)");
        if (pickup == null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HealthItemPrefabPath);
            if (prefab != null)
            {
                pickup = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                pickup.name = "HealthPickup (Test)";
                var pos = player != null ? player.transform.position : Vector3.zero;
                // Ставим рядом с игроком чуть над землёй (у префаба нет Rigidbody, он не упадёт)
                pickup.transform.position = pos + new Vector3(2f, 0.5f, 2f);

                // Осмотр (I) использует встроенный InspectCamera, который в проекте
                // не настроен — удаляем его с тестового предмета, оставляем подбор по E.
                var inspect = pickup.GetComponent<EndlessExistence.Item_Interaction.Scripts.ObjectScripts.EE_InspectObject>();
                if (inspect != null) Object.DestroyImmediate(inspect);

                // Информация инвентаря ассета нам не нужна (HealPickup лечит напрямую).
                var invInfo = pickup.GetComponent<EndlessExistence.Item_Interaction.Scripts.ObjectScripts.EE_ItemInventoryInfo>();
                if (invInfo != null) Object.DestroyImmediate(invInfo);

                // Эффект подбора в префабе ссылается на ассет, которого нет в проекте —
                // отключаем, чтобы не сыпался предупреждающий лог.
                var baseObj = pickup.GetComponent<EndlessExistence.Item_Interaction.Scripts.ObjectScripts.EE_Object>();
                if (baseObj != null)
                {
                    var so0 = new SerializedObject(baseObj);
                    var useFx = so0.FindProperty("useEffect");
                    if (useFx != null) { useFx.boolValue = false; so0.ApplyModifiedPropertiesWithoutUndo(); }
                }

                // Заменяем компонент EE_HealthObject (кладёт в инвентарь ассета)
                // на наш HealPickup (лечит через PlayerHealth).
                var old = pickup.GetComponent<EndlessExistence.Item_Interaction.Scripts.ObjectScripts.SingleObjectScripts.EE_HealthObject>();
                if (old != null)
                {
                    var serialized = new SerializedObject(old);
                    float healAmount = serialized.FindProperty("strength") != null ? serialized.FindProperty("strength").floatValue : 25f;
                    Object.DestroyImmediate(old);

                    var heal = pickup.AddComponent<HealPickup>();
                    var so2 = new SerializedObject(heal);
                    var strength = so2.FindProperty("strength");
                    if (strength != null)
                    {
                        strength.floatValue = healAmount > 0f ? healAmount : 25f;
                        so2.ApplyModifiedPropertiesWithoutUndo();
                    }
                    var destroy = so2.FindProperty("destroyOnUse");
                    if (destroy != null)
                    {
                        destroy.boolValue = true;
                        so2.ApplyModifiedPropertiesWithoutUndo();
                    }
                    var continuous = so2.FindProperty("continuousInteraction");
                    if (continuous != null)
                    {
                        continuous.boolValue = false;
                        so2.ApplyModifiedPropertiesWithoutUndo();
                    }
                    Debug.Log("[Setup] Аптечка: EE_HealthObject заменён на HealPickup.");
                }
                else
                {
                    Debug.LogWarning("[Setup] EE_HealthObject не найден на префабе аптечки — проверь вручную.");
                }
                changed = true;
            }
            else
            {
                Debug.LogError($"[Setup] Не найден префаб аптечки: {HealthItemPrefabPath}");
            }
        }

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }

        Debug.Log("[Setup] Настройка сцены взаимодействия завершена.");
    }
}