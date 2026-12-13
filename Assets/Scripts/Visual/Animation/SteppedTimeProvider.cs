using UnityEngine;

namespace Noir.Visual
{
    // Глобальный провайдер ступенчатого времени для всей визуальной части.
    // Единый clock для Animator/Outline/Wind/Grain/Breath - один ритм на весь кадр.
    // Значение уходит в шейдеры через глобальный uniform _NoirStepFpsOverride
    // (см. Assets/Shaders/Includes/SteppedTime.hlsl).
    [DefaultExecutionOrder(-1000)]
    public class SteppedTimeProvider : MonoBehaviour
    {
        public static SteppedTimeProvider Instance { get; private set; }

        private static readonly int OverrideFpsId = Shader.PropertyToID("_NoirStepFpsOverride");

        [Header("Stepping")]
        // Главный выключатель ступенчатого времени. Выключен — анимации идут обычным fps,
        // но весь код степпинга остаётся на месте: включить обратно можно флагом в инспекторе.
        [SerializeField] private bool _steppingEnabled = false;

        [Range(4, 24)]
        [SerializeField] private int _stepFps = 12;

        // 0 = override выключен, каждый эффект считает по своему fps.
        private int _overrideFps;

        // При выключенном степпинге в шейдеры уходит fps выше кадрового: квантование мельче
        // кадра, эффект визуально непрерывный, шейдеры менять не нужно.
        private const float ContinuousFps = 1000f;

        public int StepFps => _stepFps;
        public int OverrideFps => _overrideFps;
        public bool HasOverride => _overrideFps > 0;
        public bool SteppingEnabled => _steppingEnabled;

        public float StepTime => !_steppingEnabled || _stepFps <= 0
            ? Time.time
            : Mathf.Floor(Time.time * _stepFps + 0.0001f) / _stepFps;
        public int StepIndex => !_steppingEnabled || _stepFps <= 0
            ? Mathf.FloorToInt(Time.time * 1000f)
            : Mathf.FloorToInt(Time.time * _stepFps + 0.0001f);
        public float DeltaStepped { get; private set; }

        private float _lastStepTime;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _lastStepTime = StepTime;
            PushGlobals();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                Shader.SetGlobalFloat(OverrideFpsId, 0f);
            }
        }

        private void Update()
        {
            float st = StepTime;
            if (Mathf.Abs(st - _lastStepTime) > 0.00001f)
            {
                DeltaStepped = st - _lastStepTime;
                _lastStepTime = st;
            }
            else
            {
                DeltaStepped = 0f;
            }
        }

        // Принудительный шаг для всей картинки (и для шейдеров, и для SteppedAnimator).
        public void SetGlobalFps(int fps)
        {
            int clamped = Mathf.Clamp(fps, 4, 24);
            if (clamped == _overrideFps && clamped == _stepFps)
            {
                return;
            }

            _overrideFps = clamped;
            _stepFps = clamped;
            _lastStepTime = StepTime;
            PushGlobals();
            Debug.Log("[SteppedTimeProvider] глобальный шаг = " + clamped + " fps");
        }

        // Вернуть каждому эффекту его собственный fps (ветер 13, зерно 12, контур 15...).
        public void ClearOverride()
        {
            if (_overrideFps == 0)
            {
                return;
            }

            _overrideFps = 0;
            PushGlobals();
            Debug.Log("[SteppedTimeProvider] override снят - у каждого эффекта свой fps");
        }

        public void SetStepFps(int fps)
        {
            SetGlobalFps(fps);
        }

        public float GetSteppedDelta()
        {
            return DeltaStepped > 0f ? DeltaStepped : 0f;
        }

        // Переключатель степпинга на лету (инспектор/консоль). Код эффектов не удаляется.
        public void SetSteppingEnabled(bool enabled)
        {
            if (_steppingEnabled == enabled)
            {
                return;
            }

            _steppingEnabled = enabled;
            _lastStepTime = StepTime;
            PushGlobals();
        }

        private void PushGlobals()
        {
            // Выключенный степпинг = максимально частый шаг, чтобы шейдеры шли плавно.
            float fps = _steppingEnabled ? _overrideFps : ContinuousFps;
            Shader.SetGlobalFloat(OverrideFpsId, fps);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureExists()
        {
            if (Instance != null)
            {
                return;
            }

            var go = new GameObject("[SteppedTimeProvider]");
            go.AddComponent<SteppedTimeProvider>();
            DontDestroyOnLoad(go);
        }
    }
}
