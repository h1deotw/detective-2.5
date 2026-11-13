using UnityEngine;
using UnityEngine.InputSystem;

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
        [Range(4, 24)]
        [SerializeField] private int _stepFps = 12;

        [Header("Debug hotkeys")]
        [Tooltip("7 = 24 fps, 8 = 15 fps, 9 = 8 fps, 0 = 12 fps, 5 = вернуть каждому эффекту свой fps")]
        [SerializeField] private bool _useHotkeys = true;

        [Header("Debug overlay")]
        [Tooltip("Показывать текущий шаг в левом верхнем углу Game view.")]
        [SerializeField] private bool _showOverlay = true;

        // 0 = override выключен, каждый эффект считает по своему fps.
        private int _overrideFps;
        private GUIStyle _labelStyle;

        public int StepFps => _stepFps;
        public int OverrideFps => _overrideFps;
        public bool HasOverride => _overrideFps > 0;

        public float StepTime => _stepFps <= 0 ? Time.time : Mathf.Floor(Time.time * _stepFps + 0.0001f) / _stepFps;
        public int StepIndex => _stepFps <= 0 ? 0 : Mathf.FloorToInt(Time.time * _stepFps + 0.0001f);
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
            if (_useHotkeys)
            {
                // Input System: UnityEngine.Input в проекте отключён, читаем только Keyboard.current.
                Keyboard kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.digit7Key.wasPressedThisFrame) SetGlobalFps(24);
                    else if (kb.digit8Key.wasPressedThisFrame) SetGlobalFps(15);
                    else if (kb.digit9Key.wasPressedThisFrame) SetGlobalFps(8);
                    else if (kb.digit0Key.wasPressedThisFrame) SetGlobalFps(12);
                    else if (kb.digit5Key.wasPressedThisFrame) ClearOverride();
                }
            }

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

        private void PushGlobals()
        {
            Shader.SetGlobalFloat(OverrideFpsId, _overrideFps);
        }

        private void OnGUI()
        {
            if (!_showOverlay)
            {
                return;
            }

            if (_labelStyle == null)
            {
                _labelStyle = new GUIStyle(GUI.skin.label);
                _labelStyle.fontSize = 16;
                _labelStyle.normal.textColor = Color.white;
            }

            string text = HasOverride
                ? "STEP: " + _overrideFps + " fps (общий)   [7/8/9/0 = 24/15/8/12, 5 = сброс]"
                : "STEP: по-эффектно (ветер 13 / зерно 12 / контур 15 / дыхание 6)   [7/8/9/0 = 24/15/8/12]";

            var rect = new Rect(12f, 12f, 900f, 24f);
            // Тёмная подложка, чтобы читалось на любом фоне.
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(rect.x - 6f, rect.y - 4f, rect.width, rect.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(rect, text, _labelStyle);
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
