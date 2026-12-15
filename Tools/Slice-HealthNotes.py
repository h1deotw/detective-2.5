# Нарезка трёх бумажек состояния здоровья из референса (чёрный фон) в PNG с альфой.
# Использование: python Tools/Slice-HealthNotes.py
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "_previews/refs_uploads/15.12_health_status_papers_reference.png"
OUT_DIR = ROOT / "Assets/Resources/UI/Inventory"
# Полосы референса (y0, y1) и имена выходных файлов.
STRIPS = [
    ((90, 360), "health_note_red"),
    ((365, 640), "health_note_yellow"),
    ((640, 915), "health_note_green"),
]
PAD = 2  # прозрачный запас вокруг бумаги


def largest_component(mask):
    """Возвращает маску самой большой связной области (4-связность)."""
    h, w = mask.shape
    visited = np.zeros((h, w), dtype=bool)
    best = []
    for y in range(h):
        for x in np.where(mask[y] & ~visited[y])[0]:
            if visited[y, x] or not mask[y, x]:
                continue
            q = deque([(y, x)])
            visited[y, x] = True
            comp = []
            while q:
                cy, cx = q.popleft()
                comp.append((cy, cx))
                for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    ny, nx = cy + dy, cx + dx
                    if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not visited[ny, nx]:
                        visited[ny, nx] = True
                        q.append((ny, nx))
            if len(comp) > len(best):
                best = comp
    out = np.zeros((h, w), dtype=bool)
    for cy, cx in best:
        out[cy, cx] = True
    return out


def fill_holes(mask):
    """Закрашивает внутренние дырки (тёмные чернила), недостижимые из-за краёв маски."""
    h, w = mask.shape
    outside = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        for y in (0, h - 1):
            if not mask[y, x] and not outside[y, x]:
                outside[y, x] = True
                q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if not mask[y, x] and not outside[y, x]:
                outside[y, x] = True
                q.append((y, x))
    while q:
        cy, cx = q.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = cy + dy, cx + dx
            if 0 <= ny < h and 0 <= nx < w and not mask[ny, nx] and not outside[ny, nx]:
                outside[ny, nx] = True
                q.append((ny, nx))
    return ~outside


def erode(mask, steps):
    """Эрозия 4-связностью на steps пикселей."""
    out = mask.copy()
    for _ in range(steps):
        e = out.copy()
        e[1:, :] &= out[:-1, :]
        e[:-1, :] &= out[1:, :]
        e[:, 1:] &= out[:, :-1]
        e[:, :-1] &= out[:, 1:]
        out = e
    return out


def dilate_max(values, steps):
    """Максимум в окне (5x5 при steps=2) — локальная яркость бумаги у края."""
    out = values.copy()
    for _ in range(steps):
        m = out.copy()
        m[1:, :] = np.maximum(m[1:, :], out[:-1, :])
        m[:-1, :] = np.maximum(m[:-1, :], out[1:, :])
        m[:, 1:] = np.maximum(m[:, 1:], out[:, :-1])
        m[:, :-1] = np.maximum(m[:, :-1], out[:, 1:])
        out = m
    return out


def enhance_contrast(rgba):
    """Поднимает читаемость: бумагу светлее, чернила темнее и насыщеннее, текстура сохраняется."""
    arr = rgba.astype(np.float32)
    rgb = arr[:, :, :3]
    alpha = arr[:, :, 3]
    visible = alpha > 0
    total = rgb.sum(axis=2, keepdims=True) + 1e-5
    chroma = rgb / total
    mx = rgb.max(axis=2)
    mn = rgb.min(axis=2)
    sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1), 0)
    # Эталон оттенка бумаги — самые светлые малокрасочные пиксели листа.
    paper_ref = visible & (mx > 190) & (sat < 0.2)
    pref = np.median(chroma[paper_ref], axis=0)
    dist = np.linalg.norm(chroma - pref, axis=2)
    # Вес чернил плавный по отличию от оттенка бумаги, чтобы не рвать антиалиасинг текста.
    ink = np.clip((dist - 0.025) / (0.075 - 0.025), 0.0, 1.0)
    ink = ink * ink * (3.0 - 2.0 * ink)
    ink[~visible] = 0.0
    # Бумага светлеет гаммой: тени и складки текстуры остаются, но лист не серый.
    paper_out = 255.0 * np.power(np.clip(rgb / 255.0, 0.0, 1.0), 0.72)
    # Чернила: цвет насыщеннее и глубже, чтобы текст читался на светлой бумаге.
    lum = (0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2])[:, :, None]
    ink_out = np.clip((lum + (rgb - lum) * 1.4) * 0.72, 0.0, 255.0)
    out = paper_out * (1.0 - ink[:, :, None]) + ink_out * ink[:, :, None]
    result = rgba.copy()
    result[:, :, :3] = np.clip(out, 0.0, 255.0).astype(np.uint8)
    return result


def extract(arr, y0, y1):
    """Вырезает одну полосу, считает альфу по чёрному фону и возвращает RGBA-кроп."""
    crop = arr[y0:y1].astype(np.float32)
    lum = crop.max(axis=2)
    paper = fill_holes(largest_component(lum > 22))
    er = erode(paper, 2)
    # Локальная яркость бумаги только по внутренним пикселям.
    inner = np.where(er, lum, 0.0)
    local = dilate_max(inner, 2)
    local = np.maximum(local, 60.0)
    alpha = np.where(paper, 1.0, 0.0).astype(np.float32)
    edge = paper & ~er
    ratio = np.clip(lum / local, 0.0, 1.0)
    alpha[edge] = ratio[edge]
    alpha[alpha < 0.06] = 0.0
    rgb = crop.copy()
    semi = paper & (alpha > 0.0) & (alpha < 0.999)
    safe = np.maximum(alpha, 1e-4)
    rgb[semi] = np.clip(rgb[semi] / safe[semi, None], 0.0, 255.0)
    rgb[~paper] = 0.0
    rgba = np.dstack([rgb, alpha * 255.0]).astype(np.uint8)
    ys, xs = np.where(rgba[:, :, 3] > 16)
    x0, x1 = xs.min(), xs.max() + 1
    yb0, yb1 = ys.min(), ys.max() + 1
    return enhance_contrast(rgba[yb0:yb1, x0:x1])


def main():
    src = Image.open(SRC).convert("RGB")
    arr = np.array(src)
    crops = []
    for (y0, y1), name in STRIPS:
        c = extract(arr, y0, y1)
        crops.append((name, c))
        print(name, "crop", c.shape[1], "x", c.shape[0])
    # Общий холст: максимальные габариты + прозрачные поля, чтобы у всех трёх был одинаковый размер.
    max_w = max(c.shape[1] for _, c in crops)
    max_h = max(c.shape[0] for _, c in crops)
    cw, ch = max_w + PAD * 2, max_h + PAD * 2
    for name, c in crops:
        img = Image.fromarray(c, "RGBA")
        canvas = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))
        canvas.paste(img, ((cw - c.shape[1]) // 2, (ch - c.shape[0]) // 2))
        out = OUT_DIR / f"{name}.png"
        canvas.save(out)
        print("saved", out.relative_to(ROOT), canvas.size)


if __name__ == "__main__":
    main()
