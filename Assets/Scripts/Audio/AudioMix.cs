using UnityEngine;

// Расчёт итоговой громкости звука: клип -> шина (музыка/SFX) -> мастер.
// Вынесено из AudioManager, чтобы правило пересчёта проверялось юнит-тестами без сцены.
public static class AudioMix
{
    // Итоговая громкость одного клипа с обрезкой каждого множителя в [0..1].
    public static float Combine(float clipVolume, float busVolume, float masterVolume)
    {
        return Mathf.Clamp01(Mathf.Clamp01(clipVolume) * Mathf.Clamp01(busVolume) * Mathf.Clamp01(masterVolume));
    }

    // Кривая появления/затухания: плавный старт и финиш вместо линейного рывка.
    public static float Curve(float t)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
    }
}
