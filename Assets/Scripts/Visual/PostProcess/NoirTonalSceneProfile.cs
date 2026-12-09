using UnityEngine;

// Настройки тонального прохода для конкретной сцены (визуальный тест). Включает проход только пока
// компонент активен, в других сценах Weight возвращается в 0.
[ExecuteAlways]
public class NoirTonalSceneProfile : MonoBehaviour
{
    [Range(0f, 1f)] [SerializeField] private float _weight = 1f;

    [Header("Горизонт")]
    [Range(0f, 1f)] [SerializeField] private float _horizonY = 0.5f;
    [Range(0.02f, 0.6f)] [SerializeField] private float _horizonWidth = 0.12f;
    [Range(0f, 0.5f)] [SerializeField] private float _horizonLift = 0.08f;
    [SerializeField] private Color _horizonTint = new Color(0.85f, 0.88f, 0.9f, 1f);

    [Header("Затемнение")]
    [Range(0f, 1f)] [SerializeField] private float _topDark = 0.55f;
    [Range(0f, 1f)] [SerializeField] private float _topStart = 0.55f;
    [Range(0f, 1f)] [SerializeField] private float _bottomDark = 0.45f;
    [Range(0.05f, 1f)] [SerializeField] private float _bottomEnd = 0.3f;
    [Range(0f, 1f)] [SerializeField] private float _sideDark = 0.35f;
    [Range(0f, 0.95f)] [SerializeField] private float _sideStart = 0.55f;

    [Header("Тон")]
    [Range(0f, 1f)] [SerializeField] private float _blackCrush = 0.35f;
    [Range(0.5f, 2f)] [SerializeField] private float _contrast = 1.15f;
    [Range(0f, 1.5f)] [SerializeField] private float _saturation = 0.9f;

    private void OnEnable() { Apply(); }
    private void OnValidate() { Apply(); }
    private void Update() { Apply(); }
    private void OnDisable() { NoirTonalState.Weight = 0f; }

    private void Apply()
    {
        NoirTonalState.Weight = _weight;
        NoirTonalState.HorizonY = _horizonY;
        NoirTonalState.HorizonWidth = _horizonWidth;
        NoirTonalState.HorizonLift = _horizonLift;
        NoirTonalState.HorizonTint = _horizonTint;
        NoirTonalState.TopDark = _topDark;
        NoirTonalState.TopStart = _topStart;
        NoirTonalState.BottomDark = _bottomDark;
        NoirTonalState.BottomEnd = _bottomEnd;
        NoirTonalState.SideDark = _sideDark;
        NoirTonalState.SideStart = _sideStart;
        NoirTonalState.BlackCrush = _blackCrush;
        NoirTonalState.Contrast = _contrast;
        NoirTonalState.Saturation = _saturation;
    }
}
