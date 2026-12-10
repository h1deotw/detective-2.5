using System.Collections.Generic;
using UnityEngine;

// Схематичные иконки предметов рисуются процедурно: силуэт из простых фигур (SDF),
// без внешних PNG. Так каждый предмет узнаваем и не зависит от чужого пака иконок.
// Текстура создаётся один раз на id и кэшируется.
public static class ItemIconFactory
{
    private const int Size = 128;
    private static readonly Color Ink = new Color(0.88f, 0.86f, 0.79f, 1f);
    private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

    private enum ShapeKind
    {
        Circle,
        Capsule,
        Box
    }

    private struct Shape
    {
        public ShapeKind Kind;
        public Vector2 A;
        public Vector2 B;
        public Vector2 Half;
        public float Radius;
        public float Rotation;
        public bool Subtract;
    }

    // Возвращает иконку для известного id либо null — тогда UI берёт спрайт из ассета.
    public static Sprite Get(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return null;
        if (Cache.TryGetValue(itemId, out Sprite cached) && cached != null) return cached;

        List<Shape> shapes = BuildShape(itemId);
        if (shapes == null) return null;

        Sprite sprite = Render(itemId, shapes);
        Cache[itemId] = sprite;
        return sprite;
    }

    // Освобождает созданные текстуры. Нужно тестам и смене набора предметов;
    // в игре кэш живёт до выхода, поэтому сам по себе не вызывается.
    public static void ClearCache()
    {
        foreach (KeyValuePair<string, Sprite> pair in Cache)
        {
            if (pair.Value == null) continue;

            Texture2D texture = pair.Value.texture;
            DestroyObject(pair.Value);
            if (texture != null) DestroyObject(texture);
        }

        Cache.Clear();
    }

    private static void DestroyObject(Object target)
    {
        if (Application.isPlaying) Object.Destroy(target);
        else Object.DestroyImmediate(target);
    }

    private static List<Shape> BuildShape(string id)
    {
        switch (id)
        {
            case "revolver":
            case "weapon_revolver":
                return Revolver();
            case "shotgun":
            case "weapon_shotgun":
                return Shotgun();
            case "kitchen_knife":
            case "meyers_knife":
                return Knife();
            case "medkit":
            case "health_pack":
                return Medkit();
            case "syringe":
                return Syringe();
            case "pills":
                return Pills();
            case "ammo_9mm":
            case "ammo_12ga":
            case "pistol_ammo":
            case "shotgun_ammo":
                return AmmoBox();
            case "newspaper":
                return Newspaper();
            case "bible":
                return Bible();
            case "vhs_tape":
                return VhsTape();
            default:
                return null;
        }
    }

    // ---- Силуэты ----

    // Ракурс «сбоку, ствол влево» — как у модели револьвера в руках.
    private static List<Shape> Revolver()
    {
        var s = new List<Shape>();
        s.Add(Cap(-0.90f, 0.20f, -0.18f, 0.20f, 0.072f));    // ствол
        s.Add(Box(-0.84f, 0.30f, 0.045f, 0.05f, 0f));        // мушка
        s.Add(Cap(-0.30f, 0.28f, 0.36f, 0.28f, 0.085f));     // верхняя рамка
        s.Add(Circle(0.08f, 0.16f, 0.225f));                 // барабан
        s.Add(Sub(Circle(0.08f, 0.16f, 0.075f)));            // ось барабана
        s.Add(Cap(0.28f, 0.02f, 0.60f, -0.58f, 0.135f));     // рукоять
        s.Add(Box(0.40f, 0.36f, 0.055f, 0.075f, -0.35f));    // курок
        s.Add(Cap(0.10f, -0.04f, 0.22f, -0.04f, 0.05f));     // рама к скобе
        s.Add(Sub(Circle(0.16f, -0.24f, 0.135f)));           // скоба спускового крючка
        s.Add(Cap(0.30f, -0.06f, 0.22f, -0.16f, 0.035f));    // спусковой крючок
        return s;
    }

    private static List<Shape> Shotgun()
    {
        var s = new List<Shape>();
        s.Add(Cap(-0.85f, -0.28f, -0.46f, 0.02f, 0.14f));    // приклад
        s.Add(Cap(-0.50f, 0.02f, -0.20f, 0.02f, 0.13f));     // ствольная коробка
        s.Add(Cap(-0.24f, 0.17f, 0.84f, 0.17f, 0.055f));     // ствол
        s.Add(Cap(-0.24f, 0.02f, 0.58f, 0.02f, 0.045f));     // магазинная трубка
        s.Add(Box(0.24f, 0.02f, 0.15f, 0.085f, 0f));         // цевьё-помпа
        s.Add(Cap(-0.42f, -0.06f, -0.30f, -0.36f, 0.085f));  // пистолетная рукоять
        s.Add(Sub(Circle(-0.30f, -0.12f, 0.07f)));           // скоба
        return s;
    }

    private static List<Shape> Knife()
    {
        var s = new List<Shape>();
        s.Add(Cap(-0.84f, 0f, -0.16f, 0f, 0.10f));           // рукоять
        s.Add(Box(-0.14f, 0f, 0.035f, 0.19f, 0f));           // гарда
        s.Add(Cap(-0.06f, 0.02f, 0.18f, 0.05f, 0.085f));     // клинок у гарды
        s.Add(Cap(0.16f, 0.05f, 0.44f, 0.10f, 0.055f));      // клинок
        s.Add(Cap(0.42f, 0.10f, 0.68f, 0.16f, 0.030f));      // к острию
        s.Add(Cap(0.66f, 0.16f, 0.80f, 0.19f, 0.012f));      // остриё
        s.Add(Sub(Cap(-0.74f, 0f, -0.30f, 0f, 0.025f)));     // линия рукояти
        return s;
    }

    private static List<Shape> Medkit()
    {
        var s = new List<Shape>();
        s.Add(Box(0f, -0.08f, 0.62f, 0.42f, 0.08f));         // корпус
        s.Add(Cap(-0.18f, 0.37f, 0.18f, 0.37f, 0.045f));     // ручка
        s.Add(Sub(Cap(0f, 0.07f, 0f, -0.23f, 0.07f)));       // крест: вертикаль
        s.Add(Sub(Cap(-0.20f, -0.08f, 0.20f, -0.08f, 0.07f))); // крест: горизонталь
        return s;
    }

    // Диагональ от левого-верхнего к правому-нижнему: поршень вверху, игла внизу.
    private static List<Shape> Syringe()
    {
        var s = new List<Shape>();
        s.Add(Cap(-0.74f, 0.44f, -0.44f, 0.74f, 0.045f));    // фланец поршня
        s.Add(Cap(-0.66f, 0.66f, -0.48f, 0.48f, 0.032f));    // шток
        s.Add(Cap(-0.50f, 0.50f, 0.28f, -0.28f, 0.105f));    // корпус
        s.Add(Cap(0.14f, -0.42f, 0.42f, -0.14f, 0.042f));    // фланец под иглу
        s.Add(Cap(0.34f, -0.34f, 0.86f, -0.86f, 0.020f));    // игла
        s.Add(Sub(Cap(-0.20f, 0.06f, -0.06f, 0.20f, 0.026f))); // деление 1
        s.Add(Sub(Cap(-0.06f, -0.08f, 0.08f, 0.06f, 0.026f))); // деление 2
        return s;
    }

    // Таблетка: круг с риской посередине.
    private static List<Shape> Pills()
    {
        var s = new List<Shape>();
        s.Add(Circle(0f, 0f, 0.72f));                        // таблетка
        s.Add(Sub(Cap(-0.50f, 0f, 0.50f, 0f, 0.032f)));      // риска
        return s;
    }

    private static List<Shape> AmmoBox()
    {
        var s = new List<Shape>();
        s.Add(Box(0f, -0.14f, 0.56f, 0.36f, 0.06f));         // коробка
        s.Add(Sub(Cap(-0.56f, 0.06f, 0.56f, 0.06f, 0.022f))); // крышка
        s.Add(Cap(-0.30f, 0.06f, -0.30f, 0.52f, 0.065f));     // патрон 1
        s.Add(Cap(0f, 0.06f, 0f, 0.56f, 0.065f));            // патрон 2
        s.Add(Cap(0.30f, 0.06f, 0.30f, 0.50f, 0.065f));      // патрон 3
        s.Add(Sub(Box(-0.30f, -0.14f, 0.10f, 0.09f, 0.02f))); // наклейка 1
        s.Add(Sub(Box(0.30f, -0.14f, 0.10f, 0.09f, 0.02f)));  // наклейка 2
        return s;
    }

    private static List<Shape> Newspaper()
    {
        var s = new List<Shape>();
        s.Add(Box(0f, 0f, 0.62f, 0.75f, 0.03f));             // лист
        s.Add(Sub(Circle(0.62f, 0.75f, 0.22f)));             // загнутый угол
        s.Add(Sub(Cap(-0.42f, 0.48f, 0.28f, 0.48f, 0.055f))); // заголовок
        s.Add(Sub(Cap(-0.45f, 0.26f, 0.45f, 0.26f, 0.028f)));
        s.Add(Sub(Cap(-0.45f, 0.08f, 0.18f, 0.08f, 0.028f)));
        s.Add(Sub(Cap(-0.45f, -0.10f, 0.45f, -0.10f, 0.028f)));
        s.Add(Sub(Cap(-0.45f, -0.28f, 0.05f, -0.28f, 0.028f)));
        s.Add(Sub(Cap(-0.45f, -0.46f, 0.32f, -0.46f, 0.028f)));
        s.Add(Sub(Cap(0f, 0.34f, 0f, -0.54f, 0.02f)));       // колонка
        return s;
    }

    private static List<Shape> Bible()
    {
        var s = new List<Shape>();
        s.Add(Box(0f, 0f, 0.54f, 0.72f, 0.06f));             // обложка
        s.Add(Cap(-0.50f, 0.70f, -0.50f, -0.70f, 0.055f));   // корешок
        s.Add(Sub(Cap(0.48f, 0.66f, 0.48f, -0.66f, 0.03f))); // блок страниц
        s.Add(Sub(Cap(0.12f, 0.48f, 0.12f, 0.04f, 0.05f)));  // крест: вертикаль
        s.Add(Sub(Cap(0.01f, 0.35f, 0.23f, 0.35f, 0.05f)));  // крест: горизонталь
        return s;
    }

    private static List<Shape> VhsTape()
    {
        var s = new List<Shape>();
        s.Add(Box(0f, 0f, 0.78f, 0.48f, 0.07f));             // кассета
        s.Add(Sub(Circle(-0.30f, 0.06f, 0.14f)));            // окно 1
        s.Add(Sub(Circle(0.30f, 0.06f, 0.14f)));             // окно 2
        s.Add(Sub(Box(0f, -0.33f, 0.55f, 0.09f, 0.02f)));    // наклейка
        s.Add(Circle(-0.30f, 0.06f, 0.045f));                // катушка 1
        s.Add(Circle(0.30f, 0.06f, 0.045f));                 // катушка 2
        return s;
    }

    // ---- Примитивы ----

    private static Shape Circle(float x, float y, float radius)
    {
        return new Shape { Kind = ShapeKind.Circle, A = new Vector2(x, y), Radius = radius };
    }

    private static Shape Cap(float ax, float ay, float bx, float by, float radius)
    {
        return new Shape
        {
            Kind = ShapeKind.Capsule,
            A = new Vector2(ax, ay),
            B = new Vector2(bx, by),
            Radius = radius
        };
    }

    private static Shape Box(float x, float y, float halfX, float halfY, float rotationDegrees)
    {
        return new Shape
        {
            Kind = ShapeKind.Box,
            A = new Vector2(x, y),
            Half = new Vector2(halfX, halfY),
            Rotation = rotationDegrees * Mathf.Deg2Rad
        };
    }

    private static Shape Sub(Shape shape)
    {
        shape.Subtract = true;
        return shape;
    }

    // ---- Растеризация SDF ----

    private static Sprite Render(string id, List<Shape> shapes)
    {
        var pixels = new Color32[Size * Size];
        float step = 2f / Size;
        Color32 ink = Ink;

        for (int y = 0; y < Size; y++)
        {
            float py = (y + 0.5f) * step - 1f;
            for (int x = 0; x < Size; x++)
            {
                float px = (x + 0.5f) * step - 1f;
                var p = new Vector2(px, py);

                float distance = float.PositiveInfinity;
                for (int i = 0; i < shapes.Count; i++)
                {
                    float d = Evaluate(shapes[i], p);
                    distance = shapes[i].Subtract ? Mathf.Max(distance, -d) : Mathf.Min(distance, d);
                }

                float coverage = Mathf.Clamp01(0.5f - distance / step);
                if (coverage <= 0f) continue;

                pixels[y * Size + x] = new Color32(ink.r, ink.g, ink.b, (byte)(coverage * 255f));
            }
        }

        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            name = "ItemIcon_" + id,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, false);

        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = "ItemIcon_" + id;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    private static float Evaluate(Shape shape, Vector2 p)
    {
        switch (shape.Kind)
        {
            case ShapeKind.Circle:
                return Vector2.Distance(p, shape.A) - shape.Radius;
            case ShapeKind.Capsule:
                return DistanceToSegment(p, shape.A, shape.B) - shape.Radius;
            case ShapeKind.Box:
                return BoxDistance(shape, p);
            default:
                return float.PositiveInfinity;
        }
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSquared = ab.sqrMagnitude;
        if (lengthSquared < 1e-6f) return Vector2.Distance(p, a);

        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSquared);
        return Vector2.Distance(p, a + ab * t);
    }

    // SDF ориентированного прямоугольника со скруглением 0.
    private static float BoxDistance(Shape shape, Vector2 p)
    {
        Vector2 local = p - shape.A;
        float cos = Mathf.Cos(-shape.Rotation);
        float sin = Mathf.Sin(-shape.Rotation);
        var q = new Vector2(local.x * cos - local.y * sin, local.x * sin + local.y * cos);
        Vector2 d = new Vector2(Mathf.Abs(q.x), Mathf.Abs(q.y)) - shape.Half;
        Vector2 outside = new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f));
        return outside.magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
    }
}
