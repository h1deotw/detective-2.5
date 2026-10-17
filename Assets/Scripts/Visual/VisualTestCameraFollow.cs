using UnityEngine;

// Камера тестовой сцены VisualTest едет за игроком на фиксированном смещении.
// Зачем: PlayerController читает направление от Camera.main, поэтому камера
// остаётся в конфликте с его управлением только по ПОВОРОТУ камеры, но не по
// позиции - игрок всегда в кадре, и шейдер можно осматривать, ходя по сцене.
//
// Только для VisualTest, в игровую камеру не идёт.
public class VisualTestCameraFollow : MonoBehaviour
{
    [SerializeField] private Vector3 _offset = new Vector3(0f, 1.7f, -4.2f);
    [SerializeField] private Vector3 _lookAtHeight = new Vector3(0f, 1.1f, 0f);
    [SerializeField] private float _smoothTime = 0.15f;

    private Transform _target;
    private Vector3 _velocity;

    // Смещение и высоту взгляда можно задать из сборщика сцены: стенду нужно ровно
    // то же расстояние камеры от игрока, что в основной сцене (SampleScene).
    public void Configure(Vector3 offset, Vector3 lookAtHeight)
    {
        _offset = offset;
        _lookAtHeight = lookAtHeight;
    }

    // Вызывается из VisualTestSceneBuilder сразу после создания сцены.
    public void SetTarget(Transform target)
    {
        _target = target;
        if (_target != null)
        {
            // Без рывка на первом кадре камера не пролетает через всю сцену.
            _velocity = Vector3.zero;
            transform.position = _target.position + _offset;
            transform.rotation = Quaternion.LookRotation((_target.position + _lookAtHeight) - transform.position);
        }
    }

    private void LateUpdate()
    {
        if (_target == null)
        {
            return;
        }

        Vector3 desired = _target.position + _offset;
        transform.position = Vector3.SmoothDamp(transform.position, desired, ref _velocity, _smoothTime);

        Vector3 lookPoint = _target.position + _lookAtHeight;
        transform.rotation = Quaternion.LookRotation(lookPoint - transform.position);
    }
}
