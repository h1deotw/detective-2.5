using UnityEngine;

// Позволяет менять размер игрока в инспекторе, масштабируя весь объект от ног.
// Скиннинг, Animator и анимации не ломаются: анимации идут "на месте",
// а CharacterController масштабируется вместе с игроком.
public class PlayerScaler : MonoBehaviour
{
    [Range(0.5f, 3f)]
    public float size = 1f;

    Vector3 baseScale;
    bool inited;

    void Start()
    {
        Init();
        Apply();
    }

    void OnValidate()
    {
        Update();
    }

    void Update()
    {
        Init();
        float s = size * baseScale.x;
        Vector3 target = new Vector3(s, s, s);
        if (transform.localScale != target)
            transform.localScale = target;
    }

    void Apply()
    {
        float s = size * baseScale.x;
        Vector3 target = new Vector3(s, s, s);
        if (transform.localScale != target)
            transform.localScale = target;
    }

    void Init()
    {
        if (inited) return;
        baseScale = transform.localScale;
        inited = true;
    }
}