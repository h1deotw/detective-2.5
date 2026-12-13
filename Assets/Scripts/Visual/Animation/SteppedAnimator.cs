using UnityEngine;

namespace Noir.Visual
{
    // Ступенчатый Animator: вместо плавного Update используем квантованный тик.
    // Даёт тот самый "12-15 fps" ритм анимаций без ломающегося кривого времени.
    [RequireComponent(typeof(Animator))]
    [DefaultExecutionOrder(100)]
    public class SteppedAnimator : MonoBehaviour
    {
        [SerializeField] private Animator _animator;
        [SerializeField] private int _stepFps = 12;
        [SerializeField] private bool _useProvider = true;
        [SerializeField] private bool _pauseWhenNotMoving = false;

        [Header("Hold Curve (опционально)")]
        [Tooltip("Задержка старта движения: держать скорость 0 N кадров, потом рывок.")]
        [SerializeField] private bool _useHold = false;
        [SerializeField] private int _holdFrames = 3;
        [SerializeField] private AnimationCurve _holdCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        private float _lastStepped;
        private float _accumDelta;
        private int _holdCounter;
        private bool _wasMoving;
        private float _velocity;

        private void Awake()
        {
            if (_animator == null) _animator = GetComponent<Animator>();
            if (_animator != null) _animator.enabled = false;
            _lastStepped = Time.time;
            _holdCounter = 0;
        }

        private void LateUpdate()
        {
            if (_animator == null) return;

            SteppedTimeProvider provider = _useProvider ? SteppedTimeProvider.Instance : null;

            // Степпинг выключен провайдером — играем анимацию обычным кадровым временем,
            // код квантования ниже остаётся рабочим на случай, если степпинг включат обратно.
            if (provider != null && !provider.SteppingEnabled)
            {
                _lastStepped = Time.time;
                _animator.Update(Time.deltaTime);
                return;
            }

            int fps = provider != null ? provider.StepFps : _stepFps;

            float t = Time.time;
            float steppedNow = Mathf.Floor(t * fps + 0.0001f) / fps;
            if (steppedNow <= _lastStepped + 0.000001f) return;

            float dt = steppedNow - _lastStepped;
            _lastStepped = steppedNow;

            // Hold-curve: имитация "задержка -> рывок" как в пиксельной анимации
            if (_useHold)
            {
                bool moving = _velocity > 0.0001f;
                if (moving && !_wasMoving)
                {
                    _holdCounter = _holdFrames;
                }
                _wasMoving = moving;

                if (_holdCounter > 0 && moving)
                {
                    dt = 0f;
                    _holdCounter--;
                }
                else if (moving)
                {
                    dt *= Mathf.Clamp01(_holdCurve.Evaluate(1f));
                }
            }

            if (dt > 0f)
            {
                _animator.Update(dt);
            }
        }

        public void SetVelocity(float v)
        {
            _velocity = v;
        }

        public void SetStepFps(int fps)
        {
            _stepFps = Mathf.Clamp(fps, 4, 24);
        }
    }
}
