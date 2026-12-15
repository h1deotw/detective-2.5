using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Главное меню при запуске игры: оверлей «Продолжить / Настройки / Выход» в стиле паузы.
// Собирается кодом в рантайме и показывается один раз при старте первой сцены.
[DefaultExecutionOrder(-60)]
public partial class MainMenu : MonoBehaviour
{
    public static MainMenu Instance { get; private set; }

    public bool IsOpen => _isOpen;

    private bool _isOpen;
    private bool _settingsOpen;
    private PlayerController _playerController;

    private GameObject _overlay;
    private GameObject _mainGroup;
    private GameObject _settingsGroup;

    // Меню стартует само при загрузке первой сцены, пока игрок ещё не начал движение.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        // В остальных сценах (тестовые/перезапуск) меню не показываем.
        if (SceneManager.GetActiveScene().buildIndex != 0) return;

        var root = new GameObject("[MainMenu]");
        DontDestroyOnLoad(root);
        root.AddComponent<MainMenu>();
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
        Open();
    }

    private void OnDestroy()
    {
        if (Instance != this) return;

        Instance = null;
        // Меню не должно оставить нулевое время и занятый замок ввода после выхода из Play Mode.
        if (_isOpen)
        {
            UiInputLock.Release();
            Time.timeScale = 1f;
            _isOpen = false;
        }
    }

    private void Update()
    {
        // Из настроек Esc возвращает в главное меню; сам оверлей Esc не закрывает.
        if (!_isOpen || !_settingsOpen) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            ShowMainGroup();
        }
    }

    // Открыть меню на старте: пауза мира, свободный курсор, музыка меню.
    private void Open()
    {
        if (_isOpen) return;
        _isOpen = true;

        UiInputLock.Acquire();
        UnlockCursor();
        SetPlayerBlocked(true);
        Time.timeScale = 0f;

        ShowMainGroup();
        ApplyVisibility(true);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayMusic(SoundId.MenuTheme);
    }

    // «Продолжить»: закрыть меню и вернуть управление игроку.
    private void Close()
    {
        if (!_isOpen) return;
        _isOpen = false;

        UiInputLock.Release();
        Time.timeScale = 1f;
        SetPlayerBlocked(false);
        LockCursor();
        ApplyVisibility(false);
        if (AudioManager.Instance != null) AudioManager.Instance.StopMusic(0.8f);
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
        Close();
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

    private static void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // После «Продолжить» курсор снова прячется: геймплей идёт от первого лица.
    private static void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // Игрок ищется один раз и кэшируется; пока меню открыто, контроллер выключен целиком.
    private void SetPlayerBlocked(bool blocked)
    {
        if (_playerController == null) _playerController = FindFirstObjectByType<PlayerController>();
        if (_playerController == null) return;

        // Перед выключением гасим скорость анимации: иначе персонаж «зависает» на беге.
        if (blocked) _playerController.SetAnimationSpeed(0f);

        _playerController.enabled = !blocked;
    }
}
