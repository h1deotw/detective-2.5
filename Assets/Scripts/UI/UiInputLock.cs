// Глобальный замок ввода при модальных экранах (пауза). Пока замок занят,
// геймплейные скрипты не читают клавиши и мышь: Time.timeScale = 0 останавливает
// движение, но события Input System продолжают приходить. Используется вместо
// дублирования проверок «открыта ли пауза» в каждом условии ввода.
public static class UiInputLock
{
    private static int _locks;

    // Ввод заблокирован хотя бы одним модальным экраном.
    public static bool Blocked => _locks > 0;

    // Занять замок. Счётчик, чтобы вложенные экраны не снимали блок раньше времени.
    public static void Acquire()
    {
        _locks++;
    }

    // Освободить замок.
    public static void Release()
    {
        if (_locks > 0) _locks--;
    }

    // Полный сброс: выход из Play Mode с отключённым domain reload и юнит-тесты.
    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetAll()
    {
        _locks = 0;
    }
}
