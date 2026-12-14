using UnityEngine;

// Скрипт следящей камеры от третьего лица: камера всегда держит одну и ту же
// позицию относительно цели (игрока), плавно догоняя её через Lerp.
// Поворот камеры не меняется — угол выставляется вручную в сцене.
public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Следование")]
    [InspectorName("Цель следования")]
    [Tooltip("Объект (Transform игрока), за которым камера будет следовать. Если пусто — камера сама найдёт объект по имени из поля ниже.")]
    public Transform target;

    [InspectorName("Имя цели для авто-поиска")]
    [Tooltip("Если 'Цель следования' не назначена, камера при старте ищет объект с этим именем (обычно Player).")]
    public string autoTargetName = "Player";

    [InspectorName("Плавность следования")]
    [Tooltip("Скорость догоняющего движения камеры (Lerp-фактор). Чем больше — тем быстрее и резче камера следует за целью.")]
    public float followSmooth = 12f;

    [Header("Автоподстройка под модель")]
    [InspectorName("Автоподстройка высоты камеры")]
    [Tooltip("Если включено, вертикальное смещение камеры пересчитывается от роста текущей модели игрока (берётся из PlayerModelSwitcher): инспекторная высота делится на базовый рост и умножается на текущий.")]
    public bool autoFitModelHeight = true;

    [InspectorName("Дистанция до цели")]
    [Tooltip("Горизонтальная дистанция камеры до цели. Если 0 — берётся текущее расстояние из редактора.")]
    public float fixedDistance = 0f;

    [InspectorName("Высота камеры над целью")]
    [Tooltip("Высота камеры над точкой цели (0 = размер из редактора). При автоподстройке масштабируется вместе с ростом модели.")]
    public float fixedHeight = 0f;

    // Запомненное смещение камеры относительно цели (снимается в момент старта
    // с той позиции, куда камера была поставлена в редакторе)
    Vector3 followOffset;
    float baseHeight = 1f;  // рост модели при старте (для пересчёта при смене модели)
    // Кэш ссылки: GetComponent в LateUpdate каждый кадр не нужен.
    PlayerModelSwitcher _modelSwitcher;
    // Первый LateUpdate ставит камеру сразу в целевую точку без плавного догона.
    bool _snapped;

    void Start()
    {
        // Если цель не назначена вручную — ищем по имени (Player).
        if (target == null && !string.IsNullOrEmpty(autoTargetName))
            target = GameObject.Find(autoTargetName) != null ? GameObject.Find(autoTargetName).transform : null;

        if (target == null) return;

        // Захват смещения: камера-цель, отставленное в редакторе
        followOffset = transform.position - target.position;

        // Базируемся на текущем росте модели
        _modelSwitcher = target.GetComponent<PlayerModelSwitcher>();
        if (_modelSwitcher != null && _modelSwitcher.ModelHeight > 0f)
            baseHeight = _modelSwitcher.ModelHeight;
    }

    void LateUpdate()
    {
        if (target == null) return;

        float heightScale = 1f;
        if (autoFitModelHeight)
        {
            PlayerModelSwitcher pms = _modelSwitcher;
            float h = (pms != null && pms.ModelHeight > 0f) ? pms.ModelHeight : baseHeight;
            if (baseHeight > 0f)
                heightScale = h / baseHeight;
        }

        // Желаемая позиция = позиция цели + ЗАПОМНЕННОЕ смещение
        Vector3 desiredPos = target.position + followOffset;

        // Автоподстройка высоты: поднимаем/опускаем камеру пропорционально
        // текущему росту модели относительно росту при старте.
        if (autoFitModelHeight && fixedHeight <= 0f)
        {
            Vector3 flat = followOffset;
            flat.y *= heightScale;
            desiredPos = target.position + flat;
        }

        // Фиксированные дистанция/высота (если заданы в инспекторе)
        if (fixedDistance > 0f || fixedHeight > 0f)
        {
            float dist = fixedDistance > 0f ? fixedDistance : new Vector2(followOffset.x, followOffset.z).magnitude;
            float hgt = fixedHeight > 0f ? fixedHeight : followOffset.y * heightScale;
            Vector3 dir = followOffset;
            dir.y = 0f;
            dir.Normalize();
            desiredPos = target.position + dir * dist + Vector3.up * hgt;
        }

        // На первом кадре — жёсткий снап, дальше плавно (Lerp с ограничением t)
        if (!_snapped)
        {
            transform.position = desiredPos;
            _snapped = true;
        }
        else
        {
            transform.position = Vector3.Lerp(transform.position, desiredPos, Mathf.Clamp01(followSmooth * Time.deltaTime));
        }
        // Поворот камеры никогда не меняется — она сохраняет угол из Scene View
    }
}