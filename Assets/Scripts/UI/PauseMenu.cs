using UnityEngine;
using UnityEngine.InputSystem;

// Меню-пауза (Д5.1): оверлей поверх кадра с пунктами «Продолжить / Настройки / Выход».
// Собирается кодом в рантайме, как инвентарь: сцена и префабы не правятся.
[DefaultExecutionOrder(-50)]
public partial class PauseMenu : MonoBehaviour
{
    public static PauseMenu Instance { get; private set; }

    public bool IsOpen => _isOpen;

    // Поведение паузы настраивается в инспекторе, а не «магическими» числами в коде.
    [SerializeField] private bool _blockPlayerWhileOpen = true;
    [SerializeField] private bool _stopTimeWhileOpen = true;

    private bool _isOpen;
    private bool _settingsOpen;
    private PlayerController _playerController;
    private bool _cursorWasLocked;

    private GameObject _overlay;
    private GameObject _mainGroup;
    private GameObject _settingsGroup;

    // Меню появляется само при загрузке сцены: объекта в сцене нет.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;

        var root = new GameObject("[PauseMenu]");
        DontDestroyOnLoad(root);
        root.AddComponent<PauseMenu>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        BuildCanvas();
        ApplyVisibility(false);
    }

    private void OnDestroy()
    {
        if (Instance != this) return;

        Instance = null;
        // Пауза не должна оставить нулевое время и занятый замок ввода после выхода из Play Mode.
        if (_isOpen)
        {
            if (_stopTimeWhileOpen) Time.timeScale = 1f;
            UiInputLock.Release();
            _isOpen = false;
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;

        // Другой модальный экран (экран смерти) уже занял замок ввода: паузу не открываем.
        if (!_isOpen && UiInputLock.Blocked) return;

        // Во время диалога Esc закрывает сам диалог (DialogueUI), а не открывает паузу.
        if (!_isOpen && DialogueRunner.IsOpen) return;

        // Инвентарь главнее: когда он открыт, Esc закрывает его, а не паузу.
        if (!_isOpen && InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) return;

        // Мини-игра перезарядки: Esc прерывает её как промах (перезарядка доиграет по таймеру),
        // после чего открывается пауза.
        if (!_isOpen && ReloadMinigameUI.Instance != null && ReloadMinigameUI.Instance.IsActive)
        {
            ReloadMinigameUI.Instance.Hide();
        }

        // Из настроек Esc возвращает в главное меню паузы.
        if (_isOpen && _settingsOpen)
        {
            ShowMainGroup();
            return;
        }

        SetOpen(!_isOpen);
    }

    // Открыть/закрыть паузу: останавливает время, разблокирует курсор и гасит управление игроком.
    public void SetOpen(bool open)
    {
        if (_isOpen == open) return;
        _isOpen = open;

        if (open)
        {
            // Пока пауза открыта, геймплейные клавиши и клики не читаются.
            UiInputLock.Acquire();
            UnlockCursor();
            ShowMainGroup();
        }
        else
        {
            UiInputLock.Release();
            LockCursorBack();
        }

        SetPlayerBlocked(open);
        if (_stopTimeWhileOpen) Time.timeScale = open ? 0f : 1f;

        ApplyVisibility(open);
    }

    private void ApplyVisibility(bool visible)
    {
        if (_overlay != null) _overlay.SetActive(visible);
    }

    // Главная группа — заголовок и пункты; группа настроек — три ползунка громкости.
    private void ShowMainGroup()
    {
        _settingsOpen = false;
        SetPanelHeight(MainPanelHeight);
        if (_mainGroup != null) _mainGroup.SetActive(true);
        if (_settingsGroup != null) _settingsGroup.SetActive(false);
    }

    private void ShowSettingsGroup()
    {
        _settingsOpen = true;
        SetPanelHeight(SettingsPanelHeight);
        RefreshVolumes();
        if (_mainGroup != null) _mainGroup.SetActive(false);
        if (_settingsGroup != null) _settingsGroup.SetActive(true);
    }

    private void HandleContinue()
    {
        SetOpen(false);
    }

    private void HandleSettings()
    {
        ShowSettingsGroup();
    }

    // «Выход» — закрыть игру. В редакторе Application.Quit не работает, поэтому останавливаем Play Mode.
    private void HandleQuit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void UnlockCursor()
    {
        _cursorWasLocked = Cursor.lockState == CursorLockMode.Locked || Cursor.visible == false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // Возвращаем курсор в то состояние, в котором он был до паузы.
    private void LockCursorBack()
    {
        if (_cursorWasLocked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    // Игрок ищется один раз и кэшируется; на паузе контроллер выключается целиком.
    private void SetPlayerBlocked(bool blocked)
    {
        if (!_blockPlayerWhileOpen) return;

        if (_playerController == null) _playerController = FindFirstObjectByType<PlayerController>();
        if (_playerController == null) return;

        // Перед выключением гасим скорость анимации: иначе персонаж «зависает» на бегу.
        if (blocked) _playerController.SetAnimationSpeed(0f);

        _playerController.enabled = !blocked;
    }
}
