using UnityEngine;

// Проигрывает разовую анимацию подбора (Lifting) поверх локомоции игрока.
// Живёт на корневом объекте Player. Работает без правок чужого контроллера
// (Assets/Animators/Player.controller): на время подбора подменяет контроллер
// через AnimatorOverrideController (создаётся в памяти) и возвращает исходный
// после проигрывания. Никакие ассеты не изменяются.
//
// Механика: клип подбора подставляется в слот Idle (подбор игрок обычно стоит
// на месте), принудительно включается Idle-состояние, затем контроллер
// возвращается как был. Если игрок в этот момент идёт — возврат мгновенный,
// локомоция продолжается без «залипания».
[DisallowMultipleComponent]
public class PickupAnimator : MonoBehaviour
{
    [Header("Анимация подбора")]
    [Tooltip("Клип разового подбора (PickUpBaked). Если пусто — подбор анимацией не сопровождается.")]
    [SerializeField] private AnimationClip _pickupClip;

    [Tooltip("Длительность перехода в анимацию подбора (сек).")]
    [SerializeField, Min(0f)] private float _fadeIn = 0.12f;

    [Tooltip("Длительность возврата к обычной анимации (сек).")]
    [SerializeField, Min(0f)] private float _fadeOut = 0.15f;

    [Tooltip("Скорость проигрывания клипа подбора.")]
    [SerializeField, Min(0.01f)] private float _playbackSpeed = 1f;

    // Имя состояния локомоции, в которое переводим игрока на время подбора.
    private const string LocomotionStateName = "Idle";
    // Имя клипа, который лежит в слоте Idle: именно его подменяем на клип подбора.
    private const string LocomotionClipName = "IdleGeneric";
    private const string SpeedParameter = "Speed";
    // Клип подбора лежит в Resources — грузим сами, чтобы не править сцену.
    private const string PickupClipResource = "Anim/PlayerMixamo/PickUpBaked";

    private Animator _anim;
    private RuntimeAnimatorController _baseController;
    private AnimatorOverrideController _overrideController;
    private AnimationClip _originalIdleClip;
    private Coroutine _routine;
    private bool _playing;
    private PlayerController _controller;
    // true, если мы сами заблокировали движение (чтобы не отпустить чужую блокировку).
    private bool _moveLocked;

    // Компонент ставится на игрока сам при загрузке сцены — сцену не правим.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        var player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        if (player == null) return;
        if (player.GetComponent<PickupAnimator>() == null)
            player.gameObject.AddComponent<PickupAnimator>();
    }

    private void Awake()
    {
        if (_pickupClip == null)
            _pickupClip = Resources.Load<AnimationClip>(PickupClipResource);
        _anim = ResolveAnimator();
        _controller = GetComponent<PlayerController>();
        CacheBaseController();
    }

    // Аниматор берём через свитчер модели, если он есть, иначе — по иерархии.
    private Animator ResolveAnimator()
    {
        var switcher = GetComponent<PlayerModelSwitcher>();
        if (switcher != null && switcher.ModelAnimator != null) return switcher.ModelAnimator;
        return GetComponentInChildren<Animator>();
    }

    private void OnEnable()
    {
        PickupEvent.ItemPickedUp += OnItemPickedUp;
    }

    private void OnDisable()
    {
        PickupEvent.ItemPickedUp -= OnItemPickedUp;
        // Отключаем компонент во время подбора — прерываем и возвращаем контроллер.
        if (_routine != null) StopCoroutine(_routine);
        _routine = null;
        RestoreController();
    }

    private void OnItemPickedUp(ItemData item, int amount)
    {
        // Подбор «в движении» тоже подхватывается: анимацию не перезапускаем,
        // если она уже играет — иначе спам подбора будет дёргать скелет.
        if (_pickupClip == null || _anim == null || _playing) return;
        _routine = StartCoroutine(PlayPickup());
    }

    private System.Collections.IEnumerator PlayPickup()
    {
        _playing = true;

        // Кэш исходного контроллера: модель могла быть подменена свитчером.
        CacheBaseController();
        if (_baseController == null)
        {
            _playing = false;
            yield break;
        }

        // Подставляем клип подбора в слот Idle.
        _overrideController = new AnimatorOverrideController(_baseController);
        _originalIdleClip = FindClipByName(_baseController, LocomotionClipName);
        if (_originalIdleClip != null)
            _overrideController[_originalIdleClip] = _pickupClip;

        _anim.runtimeAnimatorController = _overrideController;
        // Idle включается только при нулевой скорости: гасим параметр.
        _anim.SetFloat(SpeedParameter, 0f);
        _anim.Play(LocomotionStateName, 0, 0f);
        // На время подбора движение заблокировано: анимацию нельзя прервать бегом или уворотом.
        LockMovement(true);

        // Ждём полное проигрывание клипа с учётом скорости, плюс кадр на вход.
        // Считаем по реальному времени (unscaled): анимация не должна «залипать»,
        // если игра приостановлена или таймскейл изменён.
        float duration = _pickupClip.length / Mathf.Max(0.01f, _playbackSpeed);
        float deadline = Time.realtimeSinceStartup + duration;
        while (Time.realtimeSinceStartup < deadline)
        {
            // Клип доигрывается до конца: движение заблокировано, ранних выходов нет.
            if (_anim == null) break;
            yield return null;
        }

        // Возвращаем исходный контроллер и плавный переход.
        RestoreController();

        _overrideController = null;
        _routine = null;
        _playing = false;
    }

    // Возвращает базовый контроллер, если сейчас стоит подменённый.
    private void RestoreController()
    {
        if (_anim != null && _baseController != null &&
            _anim.runtimeAnimatorController is AnimatorOverrideController)
        {
            _anim.runtimeAnimatorController = _baseController;
            _anim.Play(LocomotionStateName, 0, 0f);
        }
        LockMovement(false);
        _playing = false;
    }

    // Блокирует ввод и движение игрока на время подбора, затем отпускает.
    private void LockMovement(bool locked)
    {
        if (_controller == null) return;

        if (locked)
        {
            if (_moveLocked) return;
            _controller.BeginExternalMove();
            _moveLocked = true;
        }
        else
        {
            if (!_moveLocked) return;
            _controller.EndExternalMove();
            _moveLocked = false;
        }
    }

    // Пересобрать кэш базового контроллера из текущей модели.
    private void CacheBaseController()
    {
        if (_anim == null) _anim = ResolveAnimator();
        if (_anim == null) return;
        // Если уже подменили — не затираем базовый исходник подменённым.
        if (_anim.runtimeAnimatorController is AnimatorOverrideController) return;
        if (_anim.runtimeAnimatorController != null)
            _baseController = _anim.runtimeAnimatorController;
    }

    // Ищет клип по имени состояния среди клипов контроллера.
    private static AnimationClip FindClipByName(RuntimeAnimatorController controller, string clipName)
    {
        foreach (AnimationClip clip in controller.animationClips)
        {
            if (clip != null && clip.name == clipName) return clip;
        }
        return null;
    }

    private void OnDestroy()
    {
        if (_routine != null) StopCoroutine(_routine);
        // Если уничтожили в момент подбора — вернём базовый контроллер, чтобы
        // не осталось «пустого» AnimatorOverrideController.
        RestoreController();
        _overrideController = null;
    }
}
