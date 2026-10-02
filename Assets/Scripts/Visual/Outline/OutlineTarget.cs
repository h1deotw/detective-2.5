using UnityEngine;

// Помечает конкретные рендереры, которым нужна тёмная обводка.
//
// Список задаётся ТОЛЬКО ссылками в инспекторе. Авто-скан сцены здесь запрещён
// намеренно: FindObjectsOfType/GetComponentWithTag стоят полного прохода по сцене
// на каждом вызове, а строковые теги молча ломаются при переименовании объекта
// и не различают «персонаж», «реквизит» и «пол».
//
// Задача этого компонента - быть тупым маркером. Вся фильтрация, кэш и обновление
// живут в OutlineManager, чтобы логика не расползлась по сцене.
public class OutlineTarget : MonoBehaviour
{
    // Состояния для геймплея: обычный объект, заблокированный, подсвеченный уликой.
    // Именно эти три состояния просил сценарий (доступен / заблокирован / улика).
    public enum OutlineState
    {
        Normal = 0,
        Blocked = 1,
        Highlighted = 2
    }

    // Renderer, а не MeshRenderer: персонажи - это SkinnedMeshRenderer, и жёсткий
    // тип MeshRenderer молча оставил бы их без обводки.
    [SerializeField] private Renderer[] _renderers = new Renderer[0];
    [SerializeField] private OutlineState _initialState = OutlineState.Normal;
    [SerializeField] private bool _outlineEnabled = true;

    public OutlineState InitialState
    {
        get { return _initialState; }
    }

    public bool OutlineEnabled
    {
        get { return _outlineEnabled; }
    }

    public int RendererCount
    {
        get { return _renderers != null ? _renderers.Length : 0; }
    }

    // Возвращает заведомо невалидный рендерер вместо null, чтобы вызывающий код
    // не проверял на null в цикле.
    public Renderer GetRenderer(int index)
    {
        if (_renderers == null || index < 0 || index >= _renderers.Length)
        {
            return null;
        }

        return _renderers[index];
    }
}