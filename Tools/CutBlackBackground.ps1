# Вырезает однотонный тёмный фон у иконки: заливка от краёв (flood fill) по тёмным
# пикселям становится прозрачной. Внутренние тёмные детали (буквы) остаются непрозрачными.
# Логика на C# (Add-Type) — GetPixel/SetPixel в PowerShell слишком медленный и хрупкий.
param(
    [Parameter(Mandatory = $true)][string]$Source,
    [Parameter(Mandatory = $true)][string]$Target,
    # Порог фона по максимуму канала (0-255).
    [int]$Threshold = 24
)

Add-Type -AssemblyName System.Drawing

$code = @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;

public static class IconCutter
{
    // Возвращает путь сохранённого PNG.
    public static string Cut(string source, string target, int threshold)
    {
        using (Bitmap src = new Bitmap(source))
        {
            int w = src.Width, h = src.Height;
            bool[] dark = new bool[w * h];
            bool[] clear = new bool[w * h];

            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color c = src.GetPixel(x, y);
                    dark[y * w + x] = Math.Max(c.R, Math.Max(c.G, c.B)) <= threshold;
                }

            Queue<int> queue = new Queue<int>();
            // Стартуем от всех краевых тёмных пикселей.
            for (int x = 0; x < w; x++)
            {
                Push(queue, clear, dark, 0 * w + x);
                Push(queue, clear, dark, (h - 1) * w + x);
            }
            for (int y = 0; y < h; y++)
            {
                Push(queue, clear, dark, y * w + 0);
                Push(queue, clear, dark, y * w + (w - 1));
            }

            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int x = i % w, y = i / w;
                if (x > 0) Push(queue, clear, dark, i - 1);
                if (x < w - 1) Push(queue, clear, dark, i + 1);
                if (y > 0) Push(queue, clear, dark, i - w);
                if (y < h - 1) Push(queue, clear, dark, i + w);
            }

            Bitmap dst = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (clear[i])
                    {
                        dst.SetPixel(x, y, Color.Transparent);
                        continue;
                    }
                    Color c = src.GetPixel(x, y);
                    // Кромка: у пикселя на границе с прозрачностью альфа = яркость,
                    // цвет восстанавливаем делением на альфу — убирает серую кайму.
                    bool edge = (x > 0 && clear[i - 1]) || (x < w - 1 && clear[i + 1])
                             || (y > 0 && clear[i - w]) || (y < h - 1 && clear[i + w]);
                    int max = Math.Max(c.R, Math.Max(c.G, c.B));
                    if (edge && max > 0)
                    {
                        float k = 255f / max;
                        int r = Math.Min(255, (int)Math.Round(c.R * k));
                        int g = Math.Min(255, (int)Math.Round(c.G * k));
                        int b = Math.Min(255, (int)Math.Round(c.B * k));
                        dst.SetPixel(x, y, Color.FromArgb(max, r, g, b));
                    }
                    else
                    {
                        dst.SetPixel(x, y, c);
                    }
                }

            dst.Save(target, ImageFormat.Png);
            dst.Dispose();
        }
        return target;
    }

    private static void Push(Queue<int> queue, bool[] clear, bool[] dark, int index)
    {
        if (index < 0 || index >= clear.Length) return;
        if (clear[index] || !dark[index]) return;
        clear[index] = true;
        queue.Enqueue(index);
    }
}
'@

Add-Type -TypeDefinition $code -ReferencedAssemblies System.Drawing

$targetPath = Join-Path (Get-Location) $Target
[IconCutter]::Cut((Resolve-Path $Source).Path, $targetPath, $Threshold) | Out-Null
Write-Output "OK -> $Target"
