using UnityEngine;

// Единые настройки масштаба и акцентов для всего UI (нуар-ротоскоп).
// ReferenceResolution задаёт общий размер интерфейса на экране: чем больше число, тем мельче UI.
public static class UiTheme
{
    // 2560x1440 при экране 1920x1080 даёт ~0.75 масштаба относительно прежних 1920x1080.
    public static readonly Vector2 ReferenceResolution = new Vector2(2560f, 1440f);

    // Единый приглушённый латунный акцент вместо кислотно-жёлтого.
    public static readonly Color Accent = new Color(0.82f, 0.69f, 0.40f, 1f);
}
