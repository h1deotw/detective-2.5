using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

// Иконки предметов рисуются процедурно: SDF-силуэт в низком разрешении (64 px), три тона
// на материал, тёмная обводка и мягкая тень. С distance-поля берётся нормаль, по ней
// считается свет — объём читается без 3D-моделей. Текстура создаётся раз на id и кэшируется.
public static class ItemIconFactory
{
    private const int Size = 256;
    private const int LayerCount = 2;       // 0 — корпус, 1 — накладные детали
    private const float OutlineWidth = 0.016f;

    // Свет сверху-слева: нормаль смотрит наружу, поэтому верх и левый край светлее.
    private static readonly Vector2 LightDir = new Vector2(-0.62f, 0.79f);
    private static readonly Color32 ShadowColor = new Color32(0, 0, 0, 255);
    // Обводка чуть светлее фона ячейки (#0E0E0E): тёмные предметы не сливаются с подложкой.
    private static readonly Color32 OutlineColor = new Color32(0x30, 0x2E, 0x2A, 0xFF);

    private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
    // Пиксели считаются в фоне: тяжёлый двойной цикл 256x256 не должен вешать кадр.
    private static readonly ConcurrentQueue<PendingIcon> Completed = new ConcurrentQueue<PendingIcon>();
    // Иконки, которые сейчас считаются в фоне. Трогается только с главного потока.
    private static readonly HashSet<string> Pending = new HashSet<string>();
    // Растёт при ClearCache: результаты фоновых задач прошлой «эпохи» отбрасываются.
    private static int _generation;
    private static MonoBehaviour _driver;

    private enum ShapeKind { Circle, Capsule, Box, Triangle }

    // Материал задаёт три тона: свет / основа / тень.
    private enum Mat { Ink, Steel, DarkSteel, Wood, Brass, Paper, Red, White, Glyph, Amber, Leather }

    private static readonly Color32[] ToneDark =
    {
        new Color32(0x6B, 0x66, 0x58, 0xFF), // Ink
        new Color32(0x52, 0x58, 0x60, 0xFF), // Steel
        new Color32(0x24, 0x28, 0x2D, 0xFF), // DarkSteel
        new Color32(0x4E, 0x2D, 0x18, 0xFF), // Wood
        new Color32(0x7C, 0x5E, 0x26, 0xFF), // Brass
        new Color32(0x87, 0x82, 0x72, 0xFF), // Paper
        new Color32(0x5C, 0x12, 0x0D, 0xFF), // Red
        new Color32(0x94, 0x94, 0x90, 0xFF), // White
        new Color32(0x4E, 0x4E, 0x4E, 0xFF), // Glyph
        new Color32(0x6E, 0x3F, 0x12, 0xFF), // Amber
        new Color32(0x1E, 0x14, 0x10, 0xFF)  // Leather
    };

    private static readonly Color32[] ToneBase =
    {
        new Color32(0xB4, 0xAE, 0x9A, 0xFF),
        new Color32(0x9A, 0xA1, 0xA8, 0xFF),
        new Color32(0x4A, 0x50, 0x57, 0xFF),
        new Color32(0x8A, 0x56, 0x33, 0xFF),
        new Color32(0xC2, 0x9C, 0x4E, 0xFF),
        new Color32(0xC9, 0xC4, 0xB2, 0xFF),
        new Color32(0xA3, 0x2A, 0x1F, 0xFF),
        new Color32(0xDD, 0xDD, 0xD8, 0xFF),
        new Color32(0x8A, 0x8A, 0x8A, 0xFF),
        new Color32(0xA0, 0x60, 0x1E, 0xFF), // Amber
        new Color32(0x2A, 0x1E, 0x1A, 0xFF)  // Leather
    };

    private static readonly Color32[] ToneLight =
    {
        new Color32(0xE4, 0xDF, 0xCB, 0xFF),
        new Color32(0xD6, 0xDC, 0xE2, 0xFF),
        new Color32(0x74, 0x7B, 0x84, 0xFF),
        new Color32(0xAE, 0x74, 0x47, 0xFF),
        new Color32(0xE8, 0xC7, 0x7A, 0xFF),
        new Color32(0xE8, 0xE3, 0xD4, 0xFF), // Paper: не светлее #E8E3D4, иначе выжигает глаз
        new Color32(0xC9, 0x42, 0x30, 0xFF),
        new Color32(0xFF, 0xFF, 0xFF, 0xFF),
        new Color32(0xB4, 0xB4, 0xB4, 0xFF),
        new Color32(0xC9, 0x84, 0x36, 0xFF), // Amber
        new Color32(0x4A, 0x36, 0x2C, 0xFF)  // Leather
    };

    private struct Shape
    {
        public ShapeKind Kind;
        public Vector2 A;
        public Vector2 B;
        public Vector2 C;
        public Vector2 Half;
        public float Radius;
        public float Cos;
        public float Sin;
        public Mat Mat;
        public int Layer;
        public bool Subtract;
    }

    // Готовый результат фонового расчёта: пиксели и границы обрезки. Unity-объектов здесь нет,
    // поэтому структура безопасно ходит между потоками.
    private sealed class PendingIcon
    {
        public string Id;
        public Color32[] Pixels;
        public Rect Bounds;
        public int Generation;
    }

    // Событие срабатывает на главном потоке, когда иконка досчитана. UI перерисовывает
    // только те элементы, чей id совпал, — без полной перестройки интерфейса.
    public static event Action<string> IconReady;

    // Готовый PNG из Resources грузится мгновенно — процедурный расчёт остаётся фолбэком.
    private static Sprite LoadAsset(string itemId)
    {
        Sprite sprite = Resources.Load<Sprite>("UI/Icons/" + itemId);
        if (sprite != null) Cache[itemId] = sprite;
        return sprite;
    }

    // Синхронный расчёт: нужен тестам и редактору, где нет игрового цикла для Pump.
    public static Sprite Get(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return null;
        if (Cache.TryGetValue(itemId, out Sprite cached) && cached != null) return cached;

        Sprite asset = LoadAsset(itemId);
        if (asset != null) return asset;

        return GetProcedural(itemId);
    }

    // Расчёт без поиска в Resources: нужен тестам, чтобы проверять саму фабрику,
    // даже когда рядом лежат запечённые PNG.
    public static Sprite GetProcedural(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return null;
        if (Cache.TryGetValue(itemId, out Sprite cached) && cached != null) return cached;

        List<Shape> shapes = BuildShape(itemId);
        if (shapes == null) return null;

        Color32[] pixels = Rasterize(shapes, out Rect bounds);
        Sprite sprite = CreateSprite(itemId, pixels, bounds);
        Cache[itemId] = sprite;
        return sprite;
    }

    // Запрашивает иконку без блокировки кадра. true — спрайт уже готов,
    // false — либо его нет для этого id, либо он считается в фоне (придёт в IconReady).
    public static bool TryGet(string itemId, out Sprite sprite)
    {
        sprite = null;
        if (string.IsNullOrEmpty(itemId)) return false;
        if (Cache.TryGetValue(itemId, out Sprite cached) && cached != null)
        {
            sprite = cached;
            return true;
        }

        Sprite asset = LoadAsset(itemId);
        if (asset != null)
        {
            sprite = asset;
            return true;
        }

        // Вне Play Mode игрового цикла нет — считаем сразу, иначе иконка не появится никогда.
        if (!Application.isPlaying)
        {
            sprite = Get(itemId);
            return sprite != null;
        }

        if (Pending.Contains(itemId)) return false;

        List<Shape> shapes = BuildShape(itemId);
        if (shapes == null) return false;

        int generation = _generation;
        Pending.Add(itemId);
        Task.Run(() =>
        {
            Color32[] pixels = Rasterize(shapes, out Rect bounds);
            Completed.Enqueue(new PendingIcon
            {
                Id = itemId,
                Pixels = pixels,
                Bounds = bounds,
                Generation = generation
            });
        });
        return false;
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
        Pending.Clear();
        _generation++;
    }

    // Забирает готовые фоновые расчёты и создаёт из них текстуры.
    // Вызывается драйвером раз в кадр — SetPixels32/Apply/Sprite.Create только здесь.
    private static void Pump()
    {
        while (Completed.TryDequeue(out PendingIcon done))
        {
            // Снимаем отметку всегда: иначе после ClearCache id остался бы «занятым» навсегда.
            Pending.Remove(done.Id);
            if (done.Generation != _generation) continue;
            if (Cache.TryGetValue(done.Id, out Sprite existing) && existing != null) continue;

            Sprite sprite = CreateSprite(done.Id, done.Pixels, done.Bounds);
            Cache[done.Id] = sprite;
            IconReady?.Invoke(done.Id);
        }
    }

    // Скрытый объект-драйвер: без него некому дренировать очередь на главном потоке.
    private sealed class Driver : MonoBehaviour
    {
        private void Update()
        {
            Pump();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void HookDriver()
    {
        // Проверяем по ссылке, а не по флагу: при выключенном domain reload объект уже мог быть уничтожен.
        if (_driver != null) return;

        var driverObject = new GameObject("[ItemIconFactory]") { hideFlags = HideFlags.HideAndDontSave };
        UnityEngine.Object.DontDestroyOnLoad(driverObject);
        _driver = driverObject.AddComponent<Driver>();
    }

    private static void DestroyObject(UnityEngine.Object target)
    {
        if (Application.isPlaying) UnityEngine.Object.Destroy(target);
        else UnityEngine.Object.DestroyImmediate(target);
    }

    // ---- Растеризация ----

    // Чистая математика без Unity-объектов: считается в фоновом потоке.
    private static Color32[] Rasterize(List<Shape> shapes, out Rect bounds)
    {
        var pixels = new Color32[Size * Size];
        float step = 2f / Size;
        var shadowOffset = new Vector2(0.055f, -0.055f);

        for (int y = 0; y < Size; y++)
        {
            float py = (y + 0.5f) * step - 1f;
            for (int x = 0; x < Size; x++)
            {
                var p = new Vector2((x + 0.5f) * step - 1f, py);

                // Сглаженные края: SDF делится на размер пикселя, поэтому антиалиасинг
                // получается без супер-сэмплинга и без «лесенки».
                float shadowField = LayerField(shapes, p + shadowOffset, 0, out _);
                float shadowCoverage = Mathf.Clamp01(0.5f - shadowField / step) * 0.55f;

                Mat mat;
                float field = Sample(shapes, p, out mat);
                float coverage = Mathf.Clamp01(0.5f - field / step);

                Color32 color = default;
                if (coverage > 0.002f)
                {
                    // Нормаль — градиент distance-поля: даёт округлость стволу и рукояти.
                    Mat dummy;
                    float dx = Sample(shapes, p + new Vector2(step, 0f), out dummy) - Sample(shapes, p - new Vector2(step, 0f), out dummy);
                    float dy = Sample(shapes, p + new Vector2(0f, step), out dummy) - Sample(shapes, p - new Vector2(0f, step), out dummy);
                    var normal = new Vector2(dx, dy);
                    if (normal.sqrMagnitude > 1e-8f) normal.Normalize();

                    // Свет непрерывный: три тона материала смешиваются по нормали,
                    // поэтому предмет читается объёмным, а не тремя плоскими пятнами.
                    float shade = Vector2.Dot(normal, LightDir);
                    int index = (int)mat;
                    Color32 baseTone = ToneBase[index];
                    Color32 tone;
                    if (shade >= 0f) tone = Blend(baseTone, ToneLight[index], Mathf.SmoothStep(0f, 1f, shade * 1.35f));
                    else tone = Blend(baseTone, ToneDark[index], Mathf.SmoothStep(0f, 1f, -shade * 1.35f));

                    // Тёмная обводка по силуэту — иконка отделяется от тёмной ячейки.
                    if (field > -OutlineWidth) tone = OutlineColor;

                    color = new Color32(tone.r, tone.g, tone.b, (byte)(coverage * 255f));
                }

                // Складываем рисунок поверх тени.
                float outAlpha = coverage + shadowCoverage * (1f - coverage);
                Color32 final = default;
                if (outAlpha > 0.002f)
                {
                    float sr = color.r * coverage + ShadowColor.r * shadowCoverage * (1f - coverage);
                    float sg = color.g * coverage + ShadowColor.g * shadowCoverage * (1f - coverage);
                    float sb = color.b * coverage + ShadowColor.b * shadowCoverage * (1f - coverage);
                    final = new Color32(
                        (byte)Mathf.Clamp(sr / outAlpha, 0f, 255f),
                        (byte)Mathf.Clamp(sg / outAlpha, 0f, 255f),
                        (byte)Mathf.Clamp(sb / outAlpha, 0f, 255f),
                        (byte)(outAlpha * 255f));
                }

                pixels[y * Size + x] = final;
            }
        }

        // Обрезка по границам рисунка: в UI спрайт растягивается с preserveAspect,
        // поэтому предмет занимает блок целиком, а не «висит» в центре квадрата.
        int minX = Size, minY = Size, maxX = -1, maxY = -1;
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                if (pixels[y * Size + x].a < 8) continue;
                if (x < minX) minX = x;
                if (y < minY) minY = y;
                if (x > maxX) maxX = x;
                if (y > maxY) maxY = y;
            }
        }

        if (maxX < 0)
        {
            minX = 0; minY = 0; maxX = Size - 1; maxY = Size - 1;
        }

        const int pad = 3;
        minX = Mathf.Max(0, minX - pad);
        minY = Mathf.Max(0, minY - pad);
        maxX = Mathf.Min(Size - 1, maxX + pad);
        maxY = Mathf.Min(Size - 1, maxY + pad);

        bounds = new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
        return pixels;
    }

    // Создание текстуры и спрайта — только главный поток (Unity-объекты).
    private static Sprite CreateSprite(string id, Color32[] pixels, Rect bounds)
    {
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
        {
            name = "ItemIcon_" + id,
            filterMode = FilterMode.Trilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        texture.SetPixels32(pixels);
        texture.Apply(true, false);

        Sprite sprite = Sprite.Create(texture, bounds, new Vector2(0.5f, 0.5f), 100f);
        sprite.name = "ItemIcon_" + id;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    // Линейное смешивание двух тонов с сохранением альфы.
    private static Color32 Blend(Color32 a, Color32 b, float t)
    {
        t = Mathf.Clamp01(t);
        return new Color32(
            (byte)(a.r + (b.r - a.r) * t),
            (byte)(a.g + (b.g - a.g) * t),
            (byte)(a.b + (b.b - a.b) * t),
            (byte)(a.a + (b.a - a.a) * t));
    }
    // Поле одного слоя: минимум по фигурам, дырки вычитаются через max(f, -d).
    private static float LayerField(List<Shape> shapes, Vector2 p, int layer, out Mat mat)
    {
        float best = float.PositiveInfinity;
        mat = Mat.Ink;

        for (int i = 0; i < shapes.Count; i++)
        {
            Shape shape = shapes[i];
            if (shape.Subtract || shape.Layer != layer) continue;

            float d = Evaluate(shape, p);
            if (d < best)
            {
                best = d;
                mat = shape.Mat;
            }
        }

        for (int i = 0; i < shapes.Count; i++)
        {
            Shape shape = shapes[i];
            if (!shape.Subtract || shape.Layer != layer) continue;
            best = Mathf.Max(best, -Evaluate(shape, p));
        }

        return best;
    }

    // Верхний слой, в который попала точка, задаёт и материал, и нормаль для света;
    // если точка вне всех фигур — отдаём объединённое поле (по нему считается сглаживание края).
    private static float Sample(List<Shape> shapes, Vector2 p, out Mat mat)
    {
        float union = float.PositiveInfinity;
        float top = float.PositiveInfinity;
        Mat topMat = Mat.Ink;

        for (int layer = LayerCount - 1; layer >= 0; layer--)
        {
            Mat layerMat;
            float d = LayerField(shapes, p, layer, out layerMat);
            if (d < union) union = d;
            if (d < 0f && top == float.PositiveInfinity)
            {
                top = d;
                topMat = layerMat;
            }
        }

        if (top != float.PositiveInfinity)
        {
            mat = topMat;
            return top;
        }

        mat = Mat.Ink;
        return union;
    }

    // ---- Примитивы ----

    private static Shape Circle(float x, float y, float radius, Mat mat = Mat.Ink, int layer = 0)
    {
        return new Shape { Kind = ShapeKind.Circle, A = new Vector2(x, y), Radius = radius, Mat = mat, Layer = layer };
    }

    private static Shape Cap(float ax, float ay, float bx, float by, float radius, Mat mat = Mat.Ink, int layer = 0)
    {
        return new Shape
        {
            Kind = ShapeKind.Capsule,
            A = new Vector2(ax, ay),
            B = new Vector2(bx, by),
            Radius = radius,
            Mat = mat,
            Layer = layer
        };
    }

    private static Shape Box(float x, float y, float halfX, float halfY, float rotationDegrees, Mat mat = Mat.Ink, int layer = 0)
    {
        float radians = rotationDegrees * Mathf.Deg2Rad;
        return new Shape
        {
            Kind = ShapeKind.Box,
            A = new Vector2(x, y),
            Half = new Vector2(halfX, halfY),
            Cos = Mathf.Cos(radians),
            Sin = Mathf.Sin(radians),
            Mat = mat,
            Layer = layer
        };
    }

    // Треугольник: клинок, острие, любые сужающиеся детали.
    private static Shape Tri(Vector2 a, Vector2 b, Vector2 c, Mat mat = Mat.Ink, int layer = 0)
    {
        return new Shape { Kind = ShapeKind.Triangle, A = a, B = b, C = c, Mat = mat, Layer = layer };
    }

    // Дырка: та же фигура, но вырезается из своего слоя.
    private static Shape Sub(Shape shape)
    {
        shape.Subtract = true;
        return shape;
    }

    private static List<Shape> BuildShape(string id)
    {
        switch (id)
        {
            case "revolver":
            case "weapon_revolver":
                return Revolver();
            case "revolver_hud":
                return RevolverHud();
            case "cartridge":
                return Cartridge();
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
            case "pistol_ammo":
                return PistolAmmo();
            case "ammo_12ga":
            case "shotgun_ammo":
                return ShotgunAmmo();
            case "newspaper":
                return Newspaper();
            case "bible":
                return Bible();
            case "vhs_tape":
                return VhsTape();
            case "gear":
                return Gear();
            default:
                return null;
        }
    }

    // ---- SDF ----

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
            case ShapeKind.Triangle:
                return TriangleDistance(p, shape.A, shape.B, shape.C);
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

    // SDF ориентированного прямоугольника без скругления.
    private static float BoxDistance(Shape shape, Vector2 p)
    {
        Vector2 local = p - shape.A;
        var q = new Vector2(local.x * shape.Cos + local.y * shape.Sin,
                            -local.x * shape.Sin + local.y * shape.Cos);
        Vector2 d = new Vector2(Mathf.Abs(q.x), Mathf.Abs(q.y)) - shape.Half;
        Vector2 outside = new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f));
        return outside.magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
    }

    // SDF треугольника: знак определяется ориентацией, край считается по ближайшей стороне.
    private static float TriangleDistance(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
        Vector2 v0 = p - a, v1 = p - b, v2 = p - c;

        Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Mathf.Max(e0.sqrMagnitude, 1e-6f));
        Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Mathf.Max(e1.sqrMagnitude, 1e-6f));
        Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Mathf.Max(e2.sqrMagnitude, 1e-6f));

        float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
        var d = new Vector2(
            Mathf.Min(Mathf.Min(pq0.sqrMagnitude, pq1.sqrMagnitude), pq2.sqrMagnitude),
            Mathf.Min(Mathf.Min(s * (v0.x * e0.y - v0.y * e0.x), s * (v1.x * e1.y - v1.y * e1.x)),
                      s * (v2.x * e2.y - v2.y * e2.x)));

        return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
    }

    // ---- Силуэты ----

    // Револьвер: ствол влево, барабан в центре, деревянная рукоять вниз-вправо.
    private static List<Shape> Revolver()
    {
        var s = new List<Shape>();
        s.Add(Cap(-0.92f, 0.24f, -0.14f, 0.24f, 0.072f, Mat.Steel));       // ствол
        s.Add(Cap(-0.86f, 0.10f, -0.20f, 0.10f, 0.038f, Mat.DarkSteel));    // кожух штока
        s.Add(Box(-0.53f, 0.30f, 0.34f, 0.022f, 0f, Mat.DarkSteel));        // верхнее ребро
        s.Add(Box(-0.80f, 0.36f, 0.030f, 0.042f, 0f, Mat.Brass));           // мушка
        s.Add(Cap(-0.22f, 0.30f, 0.30f, 0.28f, 0.052f, Mat.Steel));         // рамка сверху
        s.Add(Box(0.30f, 0.12f, 0.10f, 0.20f, -8f, Mat.DarkSteel));         // щиток рамки
        s.Add(Circle(0.04f, 0.14f, 0.235f, Mat.Steel));                     // барабан
        s.Add(Box(0.37f, 0.34f, 0.05f, 0.08f, -40f, Mat.DarkSteel));        // курок
        s.Add(Cap(0.40f, 0.00f, 0.60f, -0.54f, 0.145f, Mat.Wood));          // рукоять
        s.Add(Circle(0.30f, -0.26f, 0.165f, Mat.DarkSteel));                // скоба
        s.Add(Sub(Circle(0.30f, -0.26f, 0.112f)));                          // скоба: прорезь
        s.Add(Cap(0.30f, -0.14f, 0.30f, -0.30f, 0.026f, Mat.Steel));        // спуск
        s.Add(Circle(-0.05f, 0.20f, 0.032f, Mat.DarkSteel, 1));             // каморы
        s.Add(Circle(0.12f, 0.19f, 0.032f, Mat.DarkSteel, 1));
        s.Add(Circle(0.02f, 0.02f, 0.032f, Mat.DarkSteel, 1));
        s.Add(Circle(0.15f, 0.05f, 0.032f, Mat.DarkSteel, 1));
        s.Add(Circle(0.04f, 0.14f, 0.045f, Mat.Brass, 1));                  // ось барабана
        s.Add(Box(0.50f, -0.28f, 0.085f, 0.012f, 52f, Mat.DarkSteel, 1));   // насечка рукояти
        return s;
    }

    // Иконка револьвера для HUD: те же пропорции, читается в маленьком размере.
    private static List<Shape> RevolverHud()
    {
        return Revolver();
    }

    // Патрон: латунная гильза, стальная пуля, проточка у фланца.
    private static List<Shape> Cartridge()
    {
        var s = new List<Shape>();
        s.Add(Box(0f, -0.12f, 0.175f, 0.36f, 0f, Mat.Brass));     // гильза
        s.Add(Box(0f, -0.50f, 0.215f, 0.045f, 0f, Mat.Brass));    // фланец
        s.Add(Box(0f, 0.22f, 0.12f, 0.08f, 0f, Mat.Brass));       // дульце
        s.Add(Cap(0f, 0.24f, 0f, 0.40f, 0.115f, Mat.Steel));      // пуля
        s.Add(Circle(0f, 0.42f, 0.10f, Mat.Steel));               // головка
        s.Add(Box(-0.075f, -0.12f, 0.030f, 0.28f, 0f, Mat.Paper, 1));
        s.Add(Box(0f, -0.30f, 0.175f, 0.012f, 0f, Mat.DarkSteel, 1));
        return s;
    }

    // Дробовик: два ствола, деревянное цевьё и приклад, стальная коробка.
    private static List<Shape> Shotgun()
    {
        var s = new List<Shape>();
        s.Add(Cap(-0.92f, 0.28f, 0.22f, 0.22f, 0.062f, Mat.Steel));
        s.Add(Cap(-0.92f, 0.12f, 0.22f, 0.08f, 0.058f, Mat.Steel));
        s.Add(Cap(-0.62f, 0.06f, -0.10f, 0.03f, 0.10f, Mat.Wood));       // цевьё
        s.Add(Box(0.32f, 0.10f, 0.18f, 0.19f, 0f, Mat.DarkSteel));       // коробка
        s.Add(Cap(0.48f, 0.06f, 0.88f, -0.20f, 0.15f, Mat.Wood));        // приклад
        s.Add(Box(0.94f, -0.26f, 0.05f, 0.16f, -32f, Mat.DarkSteel));    // затыльник
        s.Add(Circle(0.30f, -0.20f, 0.13f, Mat.DarkSteel));              // скоба
        s.Add(Sub(Circle(0.30f, -0.20f, 0.085f)));
        s.Add(Cap(0.30f, -0.10f, 0.30f, -0.22f, 0.022f, Mat.Steel));     // спуск
        s.Add(Box(-0.35f, 0.20f, 0.57f, 0.018f, -1f, Mat.DarkSteel, 1));  // планка
        s.Add(Box(0.66f, -0.08f, 0.16f, 0.012f, -32f, Mat.DarkSteel, 1)); // текстура приклада
        s.Add(Box(-0.36f, 0.045f, 0.22f, 0.012f, -3f, Mat.DarkSteel, 1)); // насечка цевья
        return s;
    }

    // Нож: клинок-треугольник с остриём, латунная гарда, деревянная рукоять с заклёпками.
    private static List<Shape> Knife()
    {
        var s = new List<Shape>();
        Vector2 heelSpine = new Vector2(-0.18f, 0.06f);
        Vector2 heelEdge = new Vector2(-0.24f, -0.26f);
        Vector2 tip = new Vector2(0.88f, 0.42f);
        s.Add(Tri(heelSpine, heelEdge, tip, Mat.Steel));                 // клинок
        s.Add(Box(-0.21f, -0.10f, 0.055f, 0.24f, 35f, Mat.Brass));       // гарда
        s.Add(Cap(-0.28f, -0.18f, -0.68f, -0.46f, 0.100f, Mat.Wood));    // рукоять
        s.Add(Circle(-0.73f, -0.50f, 0.095f, Mat.DarkSteel));            // навершие
        s.Add(Cap(-0.24f, -0.25f, 0.86f, 0.40f, 0.014f, Mat.White, 1));  // светлая кромка
        s.Add(Cap(-0.18f, 0.06f, 0.86f, 0.42f, 0.016f, Mat.DarkSteel, 1));// обух
        s.Add(Circle(-0.37f, -0.25f, 0.028f, Mat.Brass, 1));             // заклёпки
        s.Add(Circle(-0.49f, -0.33f, 0.028f, Mat.Brass, 1));
        s.Add(Circle(-0.61f, -0.41f, 0.028f, Mat.Brass, 1));
        return s;
    }

    // Аптечка: белый корпус, красный крест, металлическая крышка и замок.
    private static List<Shape> Medkit()
    {
        var s = new List<Shape>();
        s.Add(Box(0f, -0.08f, 0.62f, 0.52f, 0f, Mat.White));        // корпус
        s.Add(Box(0f, 0.34f, 0.62f, 0.14f, 0f, Mat.Paper));         // крышка
        s.Add(Cap(-0.14f, 0.46f, 0.14f, 0.46f, 0.05f, Mat.DarkSteel)); // ручка
        s.Add(Box(-0.56f, 0.34f, 0.06f, 0.14f, 0f, Mat.DarkSteel)); // уголки
        s.Add(Box(0.56f, 0.34f, 0.06f, 0.14f, 0f, Mat.DarkSteel));
        s.Add(Box(0f, -0.06f, 0.085f, 0.26f, 0f, Mat.Red, 1));      // крест
        s.Add(Box(0f, -0.06f, 0.26f, 0.085f, 0f, Mat.Red, 1));
        s.Add(Box(0f, 0.22f, 0.05f, 0.035f, 0f, Mat.Brass, 1));     // замок
        return s;
    }

    // Шприц по диагонали: стеклянный корпус с жидкостью, шток поршня, игла и фланец.
    private static List<Shape> Syringe()
    {
        var s = new List<Shape>();
        s.Add(Cap(-0.46f, -0.58f, -0.28f, -0.36f, 0.050f, Mat.Steel));    // шток поршня
        s.Add(Box(-0.58f, -0.72f, 0.20f, 0.050f, -50f, Mat.DarkSteel));   // рукоять поршня
        s.Add(Box(0.20f, 0.32f, 0.24f, 0.048f, -50f, Mat.DarkSteel));     // фланец
        s.Add(Cap(0.28f, 0.40f, 0.70f, 0.82f, 0.022f, Mat.Steel));        // игла
        s.Add(Cap(-0.34f, -0.44f, 0.18f, 0.28f, 0.150f, Mat.White));      // стекло
        s.Add(Cap(-0.24f, -0.34f, 0.06f, 0.16f, 0.092f, Mat.Red, 1));     // жидкость
        s.Add(Box(-0.10f, -0.18f, 0.030f, 0.150f, -50f, Mat.DarkSteel, 1));// деления
        s.Add(Box(0.02f, -0.06f, 0.030f, 0.150f, -50f, Mat.DarkSteel, 1));
        return s;
    }

    // Упаковка таблеток: янтарная банка с белой крышкой, бумажная этикетка и две капсулы под ней.
    private static List<Shape> Pills()
    {
        var s = new List<Shape>();
        s.Add(Box(0f, 0.10f, 0.38f, 0.46f, 0f, Mat.Amber));            // банка
        s.Add(Box(0f, 0.60f, 0.40f, 0.12f, 0f, Mat.White));            // крышка
        for (int i = -2; i <= 2; i++)
            s.Add(Box(i * 0.155f, 0.60f, 0.013f, 0.09f, 0f, Mat.Glyph, 1)); // риски крышки
        s.Add(Box(0f, 0.10f, 0.30f, 0.26f, 0f, Mat.Paper, 1));         // этикетка
        s.Add(Box(0f, 0.23f, 0.30f, 0.046f, 0f, Mat.Red, 1));          // красная полоса
        s.Add(Box(0f, 0.10f, 0.21f, 0.020f, 0f, Mat.Glyph, 1));        // строки
        s.Add(Box(0f, 0.02f, 0.15f, 0.020f, 0f, Mat.Glyph, 1));
        s.Add(Cap(-0.62f, -0.58f, -0.18f, -0.68f, 0.105f, Mat.White)); // капсулы под банкой
        s.Add(Cap(-0.40f, -0.63f, -0.18f, -0.68f, 0.105f, Mat.Red));
        s.Add(Cap(0.18f, -0.68f, 0.62f, -0.58f, 0.105f, Mat.White));
        s.Add(Cap(0.40f, -0.63f, 0.62f, -0.58f, 0.105f, Mat.Red));
        return s;
    }

    // Патроны 9 мм: три остроконечные пули над картонной коробкой с этикеткой.
    private static List<Shape> PistolAmmo()
    {
        var s = new List<Shape>();
        s.Add(Box(0f, -0.46f, 0.58f, 0.32f, 0f, Mat.Paper));            // коробка
        s.Add(Box(0f, -0.15f, 0.58f, 0.045f, 0f, Mat.DarkSteel, 1));    // верхняя кромка
        s.Add(Box(0f, -0.42f, 0.48f, 0.15f, 0f, Mat.DarkSteel, 1));     // тёмная этикетка
        s.Add(Box(-0.12f, -0.42f, 0.17f, 0.045f, 0f, Mat.Paper, 1));    // надпись
        s.Add(Box(0.17f, -0.42f, 0.045f, 0.085f, 0f, Mat.Red, 1));      // красная метка
        for (int i = -1; i <= 1; i++)
        {
            float x = i * 0.24f;
            s.Add(Box(x, 0.06f, 0.082f, 0.42f, 0f, Mat.Brass));          // гильза
            s.Add(Box(x, -0.17f, 0.105f, 0.040f, 0f, Mat.Brass));        // фланец
            s.Add(Box(x, -0.02f, 0.082f, 0.030f, 0f, Mat.DarkSteel, 1)); // проточка
            s.Add(Box(x, 0.29f, 0.062f, 0.12f, 0f, Mat.Steel));          // основание пули
            s.Add(Tri(new Vector2(x - 0.072f, 0.34f), new Vector2(x + 0.072f, 0.34f),
                      new Vector2(x, 0.66f), Mat.Steel));                // остриё
        }
        return s;
    }

    // Патроны 12 калибра: три красные пластиковые гильзы с латунным донцем и капсюлем.
    private static List<Shape> ShotgunAmmo()
    {
        var s = new List<Shape>();
        for (int i = -1; i <= 1; i++)
        {
            float x = i * 0.38f;
            float tilt = i * 4f;
            s.Add(Box(x, 0.04f, 0.135f, 0.48f, tilt, Mat.Red));          // корпус гильзы
            s.Add(Box(x, -0.36f, 0.145f, 0.14f, tilt, Mat.Brass));       // латунное донце
            s.Add(Box(x, -0.45f, 0.100f, 0.030f, tilt, Mat.DarkSteel));  // капсюль
            s.Add(Box(x, 0.45f, 0.118f, 0.055f, tilt, Mat.Red));         // завальцовка
            s.Add(Box(x, 0.45f, 0.118f, 0.014f, tilt, Mat.Glyph, 1));    // линия завальцовки
        }
        return s;
    }

    // Газета: два сложенных листа, тёмная шапка заголовка, фото и колонки текста.
    private static List<Shape> Newspaper()
    {
        var s = new List<Shape>();
        s.Add(Box(0f, 0.02f, 0.70f, 0.52f, 6f, Mat.Paper));            // нижний лист
        s.Add(Box(-0.02f, 0.02f, 0.68f, 0.50f, 0f, Mat.White));        // верхний лист
        s.Add(Box(-0.02f, 0.38f, 0.46f, 0.075f, 0f, Mat.DarkSteel, 1));// шапка
        s.Add(Box(-0.32f, 0.16f, 0.16f, 0.11f, 0f, Mat.Glyph, 1));     // фото
        s.Add(Box(0.08f, 0.22f, 0.28f, 0.016f, 0f, Mat.Glyph, 1));     // колонки
        s.Add(Box(0.08f, 0.15f, 0.28f, 0.016f, 0f, Mat.Glyph, 1));
        s.Add(Box(0.08f, 0.08f, 0.20f, 0.016f, 0f, Mat.Glyph, 1));
        s.Add(Box(-0.32f, -0.14f, 0.16f, 0.13f, 0f, Mat.Glyph, 1));
        s.Add(Box(0.08f, -0.14f, 0.30f, 0.016f, 0f, Mat.Glyph, 1));
        s.Add(Box(0.08f, -0.21f, 0.30f, 0.016f, 0f, Mat.Glyph, 1));
        s.Add(Box(0.08f, -0.28f, 0.22f, 0.016f, 0f, Mat.Glyph, 1));
        s.Add(Box(-0.32f, -0.36f, 0.30f, 0.016f, 0f, Mat.Glyph, 1));
        return s;
    }

    // Библия: закрытая книга 3/4, тёмный кожаный переплёт, корешок с бандами,
    // светлый срез страниц справа, золотой крест и рамка на крышке.
    private static List<Shape> Bible()
    {
        var s = new List<Shape>();
        s.Add(Box(0.52f, -0.01f, 0.11f, 0.70f, 0f, Mat.Paper));         // блок страниц
        s.Add(Box(0.60f, 0f, 0.014f, 0.70f, 0f, Mat.Glyph));            // внешний край страниц
        s.Add(Box(0.50f, 0.34f, 0.12f, 0.012f, 0f, Mat.Glyph));         // насечки листов
        s.Add(Box(0.50f, 0f, 0.12f, 0.012f, 0f, Mat.Glyph));
        s.Add(Box(0.50f, -0.34f, 0.12f, 0.012f, 0f, Mat.Glyph));
        s.Add(Box(0.00f, 0f, 0.56f, 0.72f, 0f, Mat.Leather));           // передняя крышка
        s.Add(Box(-0.50f, 0f, 0.10f, 0.72f, 0f, Mat.Leather));          // корешок
        s.Add(Box(-0.50f, 0.46f, 0.10f, 0.024f, 0f, Mat.Brass, 1));     // банды корешка
        s.Add(Box(-0.50f, 0f, 0.10f, 0.024f, 0f, Mat.Brass, 1));
        s.Add(Box(-0.50f, -0.46f, 0.10f, 0.024f, 0f, Mat.Brass, 1));
        s.Add(Box(0.00f, 0.62f, 0.50f, 0.016f, 0f, Mat.Brass, 1));      // золотая рамка
        s.Add(Box(0.00f, -0.62f, 0.50f, 0.016f, 0f, Mat.Brass, 1));
        s.Add(Box(0.42f, 0f, 0.016f, 0.58f, 0f, Mat.Brass, 1));
        s.Add(Box(-0.34f, 0f, 0.016f, 0.58f, 0f, Mat.Brass, 1));
        s.Add(Box(0.02f, 0.02f, 0.055f, 0.32f, 0f, Mat.Brass, 1));      // крест
        s.Add(Box(0.02f, 0.14f, 0.19f, 0.055f, 0f, Mat.Brass, 1));
        s.Add(Box(0.18f, -0.74f, 0.05f, 0.12f, 0f, Mat.Red, 1));        // закладка
        return s;
    }

    // Видеокассета: тёмный корпус, белая наклейка, окно катушек и защитная шторка.
    private static List<Shape> VhsTape()
    {
        var s = new List<Shape>();
        s.Add(Box(0f, 0f, 0.78f, 0.48f, 0f, Mat.DarkSteel));          // корпус
        s.Add(Box(-0.12f, 0.20f, 0.52f, 0.16f, 0f, Mat.Paper, 1));    // наклейка
        s.Add(Box(-0.22f, 0.22f, 0.34f, 0.030f, 0f, Mat.Glyph, 1));   // текст
        s.Add(Box(-0.26f, 0.14f, 0.20f, 0.020f, 0f, Mat.Glyph, 1));
        s.Add(Circle(-0.34f, -0.16f, 0.14f, Mat.Steel, 1));           // окно катушек
        s.Add(Circle(0.34f, -0.16f, 0.14f, Mat.Steel, 1));
        s.Add(Circle(-0.34f, -0.16f, 0.055f, Mat.DarkSteel, 1));
        s.Add(Circle(0.34f, -0.16f, 0.055f, Mat.DarkSteel, 1));
        s.Add(Box(0f, -0.40f, 0.78f, 0.06f, 0f, Mat.Steel, 1));       // шторка
        return s;
    }

    // Шестерёнка: венец с 8 зубьями, ступица и сквозное отверстие.
    private static List<Shape> Gear()
    {
        var s = new List<Shape>();
        s.Add(Circle(0f, 0f, 0.52f, Mat.Glyph));                      // тело
        for (int i = 0; i < 8; i++)
        {
            float angle = i * 45f * Mathf.Deg2Rad;
            var center = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.60f;
            s.Add(Box(center.x, center.y, 0.11f, 0.11f, i * 45f, Mat.Glyph));
        }

        s.Add(Sub(Circle(0f, 0f, 0.30f)));                            // проточка между венцом и ступицей
        s.Add(Circle(0f, 0f, 0.26f, Mat.Glyph));                      // ступица
        s.Add(Sub(Circle(0f, 0f, 0.115f)));                           // отверстие
        return s;
    }

// MARK_SHAPES
}
