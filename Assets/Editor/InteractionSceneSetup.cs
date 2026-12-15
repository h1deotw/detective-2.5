using EndlessExistence.Third_Person_Control.Scripts;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

// Автоматическая настройка сцены для системы взаимодействия (Этап 2):
//   1. Ставит игроку тег "Player" (нужен сенсору ассета).
//   2. Создаёт в сцене InputHandler с привязкой PlayerInput.inputactions
//      (через него ассет ловит клавишу E / клавишу I).
// Запускается вручную через меню: Tools > Setup Interaction Scene.
public static class InteractionSceneSetup
{
    const string TargetSceneName = "SampleScene";
    const string TagName = "Player";
    const string InputActionsPath =
        "Assets/EndlessExistence/Third Person Control/Input/PlayerInput.inputactions";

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
        bool playerHasTag = false, hasInput = false;
        var player = GameObject.Find("Player");
        if (player != null) playerHasTag = player.tag == TagName;
        hasInput = Object.FindObjectOfType<InputHandler>() != null;
        if (playerHasTag && hasInput)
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

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }

        Debug.Log("[Setup] Настройка сцены взаимодействия завершена.");
    }
}