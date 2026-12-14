// Экран смерти и перезапуск сцены: при гибели игрока показывает «Вы погибли», по любой
// клавише затемняет экран и перезагружает текущую сцену с обнулённым прогрессом.
// Объект, канвас и оверлей строятся кодом, поэтому сцену и префабы править не нужно.
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class RestartFlow : MonoBehaviour
{
    // Выше паузы (200): смерть перекрывает любые панели.
    private const int CanvasSortingOrder = 250;

    // Клип падения лежит в Resources, чтобы не править сцену и префаб.
    private const string DeathClipResource = "Anim/PlayerMixamo/DeathBackwardsBaked";

    // Насколько раньше конца клипа падения показываем надпись и затемнение.
    private const float DeathScreenLeadTime = 1.5f;

    // Клип падения подставляется в слот Idle: из этого состояния при Speed = 0
    // нет переходов, поэтому падение не срезается локомоцией.
    private const string IdleStateName = "Idle";
    private const string IdleClipName = "IdleGeneric";
    private const string SpeedParameter = "Speed";

    private readonly RestartSequence _sequence = new RestartSequence();

    private PlayerHealth _playerHealth;
    private Image _veil;
    private TMP_Text _headline;
    private TMP_Text _hint;

    private bool _inputLocked;
    private bool _reloadInProgress;

    // Автозапуск: объект создаётся сам, как у остальных подсистем (звук, пауза, инвентарь).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<RestartFlow>() != null) return;

        new GameObject("[RestartFlow]").AddComponent<RestartFlow>();
    }

    private void Awake()
    {
        // Объект переживает перезагрузку сцены: так оверлей не мигает и подписка остаётся.
        DontDestroyOnLoad(gameObject);

        BuildOverlay();
        _sequence.ReloadRequested += HandleReloadRequested;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
        SubscribeToPlayer();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        UnsubscribeFromPlayer();
        ReleaseInputLock();
    }

    private void OnDestroy()
    {
        _sequence.ReloadRequested -= HandleReloadRequested;
    }

    private void Update()
    {
        // Игрок может появиться позже сцены — догоняем подписку на ходу.
        if (_playerHealth == null) SubscribeToPlayer();

        if (_sequence.AcceptsRestartInput && WasAnyKeyPressed())
        {
            if (_sequence.TryBeginFadeOut()) HideDeathScreen();
        }

        // Время в игре на экране смерти остановлено, поэтому тайминги считаем по unscaled.
        _sequence.Tick(Time.unscaledDeltaTime);
        ApplyOverlay();
    }

    // Подписка на единственное событие смерти в проекте.
    private void SubscribeToPlayer()
    {
        if (_playerHealth != null) return;

        _playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (_playerHealth != null) _playerHealth.OnPlayerDied += HandlePlayerDied;
    }

    private void UnsubscribeFromPlayer()
    {
        if (_playerHealth == null) return;

        _playerHealth.OnPlayerDied -= HandlePlayerDied;
        _playerHealth = null;
    }

    private void HandlePlayerDied()
    {
        if (_sequence.CurrentPhase != RestartSequence.Phase.Idle) return;

        // Замок берём сразу при гибели, а не после падения: иначе на экране смерти
        // геймплейные клавиши (Tab, Esc и т.п.) срабатывают вместе с перезапуском.
        AcquireInputLock();
        StartCoroutine(DeathRoutine());
    }

    // Гибель: сначала падение (движение блокируем сразу), надпись и затемнение —
    // в последние секунды клипа, заморозка мира — после того как падение досмотрено.
    private IEnumerator DeathRoutine()
    {
        PlayerController controller = _playerHealth != null
            ? _playerHealth.GetComponent<PlayerController>()
            : null;
        if (controller != null) controller.BeginExternalMove();

        // Подбор мог держать подменённый контроллер: при выключении компонент
        // вернёт базовый и срежет падение, поэтому гасим его заранее.
        PickupAnimator pickup = _playerHealth != null ? _playerHealth.GetComponent<PickupAnimator>() : null;
        if (pickup != null) pickup.enabled = false;

        AnimationClip deathClip = Resources.Load<AnimationClip>(DeathClipResource);
        Animator animator = ResolvePlayerAnimator();
        float playLength = 0f;
        if (animator != null && deathClip != null)
        {
            // Сначала даём локомотивации погасить Speed: переход Walk/Run → Idle
            // иначе сбросит клип падения на обычный Idle.
            yield return WaitForLocomotionStop(animator);
            playLength = PlayDeathClip(animator, deathClip);
        }

        if (playLength <= 0f)
        {
            // Клипа падения нет — работаем как раньше: экран сразу, мир стоит.
            _sequence.BeginDeath();
            ShowDeathScreen();
            ApplyOverlay();
        }
        else
        {
            // Ждём по прогрессу самого клипа, а не по таймеру: при просадке кадров
            // Animator отстаёт от реального времени, и таймер показал бы надпись
            // раньше, чем герой упадёт.
            float showProgress = Mathf.Clamp01(1f - DeathScreenLeadTime / playLength);
            yield return WaitForFallProgress(animator, showProgress, playLength);

            _sequence.BeginDeath();
            ShowDeathScreen();
            ApplyOverlay();

            // Досматриваем падение и только потом останавливаем время и бой.
            yield return WaitForFallProgress(animator, 1f, playLength);
        }

        // Досмотрели падение — останавливаем время и бой. Если игрок успел нажать
        // клавишу и ушёл в затемнение/перезагрузку, ничего не трогаем: иначе
        // корутина выживет (объект DontDestroyOnLoad) и заморозит новую сцену.
        if (_reloadInProgress || _sequence.CurrentPhase != RestartSequence.Phase.DeathScreen) yield break;

        Time.timeScale = 0f;
        ApplyOverlay();
    }

    // Ждёт, пока клип падения доиграет до доли progress (0..1). Страховка по
    // реальному времени не даёт зависнуть, если Animator пропал или клип зациклился.
    private static IEnumerator WaitForFallProgress(Animator animator, float progress, float clipLength)
    {
        float deadline = Time.realtimeSinceStartup + clipLength * 2f + 1f;

        while (animator != null)
        {
            if (animator.GetCurrentAnimatorStateInfo(0).normalizedTime >= progress) yield break;
            if (Time.realtimeSinceStartup > deadline) yield break;
            yield return null;
        }
    }

    // Ждёт, пока контроллер погасит скорость (Speed → 0) после блокировки ввода.
    // Без этого Animator ещё находится в Walk/Run и переход в Idle срезает падение.
    private static IEnumerator WaitForLocomotionStop(Animator animator)
    {
        float deadline = Time.realtimeSinceStartup + 2f;

        while (animator != null && animator.GetFloat(SpeedParameter) > 0.01f)
        {
            if (Time.realtimeSinceStartup > deadline) yield break;
            yield return null;
        }
    }

    // Подменяет клип Idle на клип падения и запускает Idle с нуля.
    // Возвращает длительность падения; при неудаче — 0 (тогда экран смерти показывается сразу).
    private float PlayDeathClip(Animator animator, AnimationClip deathClip)
    {
        RuntimeAnimatorController controller = animator.runtimeAnimatorController;
        if (controller == null) return 0f;

        AnimationClip idleClip = FindClipByName(controller, IdleClipName);
        if (idleClip == null) return 0f;

        var overrides = new AnimatorOverrideController(controller);
        overrides[idleClip] = deathClip;
        animator.runtimeAnimatorController = overrides;
        // Страховка: с ненулевой скоростью локомоция снова уведёт из Idle.
        animator.SetFloat(SpeedParameter, 0f);
        animator.Play(IdleStateName, 0, 0f);

        return deathClip.length;
    }

    // Ищет клип по имени среди клипов контроллера.
    private static AnimationClip FindClipByName(RuntimeAnimatorController controller, string clipName)
    {
        foreach (AnimationClip clip in controller.animationClips)
        {
            if (clip != null && clip.name == clipName) return clip;
        }
        return null;
    }

    // Аниматор берём через свитчер модели, если он есть, иначе — по иерархии.
    private Animator ResolvePlayerAnimator()
    {
        if (_playerHealth == null) return null;

        var switcher = _playerHealth.GetComponent<PlayerModelSwitcher>();
        if (switcher != null && switcher.ModelAnimator != null) return switcher.ModelAnimator;

        return _playerHealth.GetComponentInChildren<Animator>();
    }

    // Новая сцена загружена: переподписываемся и проявляем картинку.
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SubscribeToPlayer();

        if (!_reloadInProgress) return;

        _reloadInProgress = false;
        Time.timeScale = 1f;
        ReleaseInputLock();
        _sequence.BeginReveal();
        ApplyOverlay();
    }

    private void HandleReloadRequested()
    {
        if (_reloadInProgress) return;

        StartCoroutine(ReloadRoutine());
    }

    // Экран уже чёрный: сбрасываем прогресс, возвращаем время и перезагружаем активную сцену.
    private IEnumerator ReloadRoutine()
    {
        _reloadInProgress = true;

        if (InventoryService.Instance != null) InventoryService.Instance.ResetProgress();

        Time.timeScale = 1f;
        // Замок держим до загрузки новой сцены (снимет HandleSceneLoaded):
        // иначе в кадре перезагрузки клавиши снова доходят до геймплея.
        _sequence.MarkReloadIssued();
        ApplyOverlay();

        // Кадр ожидания: уничтоженные объекты должны исчезнуть до загрузки сцены.
        yield return null;

        Scene active = SceneManager.GetActiveScene();
        if (active.buildIndex < 0)
        {
            Debug.LogError($"[RestartFlow] Сцена «{active.name}» не добавлена в Build Settings — перезапуск невозможен.");
            _reloadInProgress = false;
            ReleaseInputLock();
            _sequence.BeginReveal();
            yield break;
        }

        SceneManager.LoadScene(active.buildIndex);
    }

    private static bool WasAnyKeyPressed()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null && keyboard.anyKey.wasPressedThisFrame;
    }

    private void AcquireInputLock()
    {
        if (_inputLocked) return;

        UiInputLock.Acquire();
        _inputLocked = true;
    }

    private void ReleaseInputLock()
    {
        if (!_inputLocked) return;

        UiInputLock.Release();
        _inputLocked = false;
    }

    private void ShowDeathScreen()
    {
        _headline.gameObject.SetActive(true);
        _hint.gameObject.SetActive(true);
    }

    private void HideDeathScreen()
    {
        _headline.gameObject.SetActive(false);
        _hint.gameObject.SetActive(false);
    }

    // Оверлей: плотность затемнения и видимость текста берутся из машины состояний.
    private void ApplyOverlay()
    {
        float alpha = _sequence.OverlayAlpha;

        _veil.enabled = alpha > 0.001f;
        if (_veil.enabled)
        {
            Color color = UiTheme.Overlay;
            color.a = alpha;
            _veil.color = color;
        }

        bool deathScreen = _sequence.CurrentPhase == RestartSequence.Phase.DeathScreen;
        if (_headline.gameObject.activeSelf != deathScreen) _headline.gameObject.SetActive(deathScreen);
        if (_hint.gameObject.activeSelf != deathScreen) _hint.gameObject.SetActive(deathScreen);
    }

    private void BuildOverlay()
    {
        var canvasObject = new GameObject("DeathCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = CanvasSortingOrder;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = UiTheme.UiReferenceResolution;
        scaler.matchWidthOrHeight = 0.5f;

        var veilObject = new GameObject("Veil", typeof(RectTransform), typeof(Image));
        veilObject.transform.SetParent(canvasObject.transform, false);

        _veil = veilObject.GetComponent<Image>();
        _veil.color = new Color(UiTheme.Overlay.r, UiTheme.Overlay.g, UiTheme.Overlay.b, 0f);
        _veil.raycastTarget = false;
        _veil.enabled = false;
        Stretch(_veil.rectTransform);

        _headline = CreateText(canvasObject.transform, "Headline", "ВЫ ПОГИБЛИ", 96f, UiTheme.AccentRed, 70f);
        _hint = CreateText(canvasObject.transform, "Hint", "Нажмите любую клавишу", 32f, UiTheme.TextDim, -30f);
    }

    private static TMP_Text CreateText(Transform parent, string name, string content, float fontSize, Color color,
        float verticalOffset)
    {
        var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);

        TMP_Text text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = UiTheme.Font;
        text.text = content;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;

        RectTransform rect = text.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(1600f, 140f);
        rect.anchoredPosition = new Vector2(0f, verticalOffset);
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
