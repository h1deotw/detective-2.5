using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// EditMode-тесты звуковой подсистемы: полнота каталога, наличие клипов в Resources, расчёт громкости.
// Play Mode не нужен: проверяются данные и формулы, а не воспроизведение.
public class AudioTests
{
    [Test]
    public void Catalog_CoversEverySoundId()
    {
        foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
        {
            if (id == SoundId.None)
            {
                continue;
            }

            Assert.IsFalse(string.IsNullOrEmpty(AudioCatalog.GetPath(id)), $"Нет пути к клипу для {id}");
        }
    }

    [Test]
    public void Catalog_PathsAreUniqueAndUnderResourcesRoot()
    {
        var seen = new HashSet<string>();

        foreach (KeyValuePair<SoundId, string> pair in AudioCatalog.All)
        {
            StringAssert.StartsWith(AudioCatalog.ResourcesRoot, pair.Value, $"Путь {pair.Value} вне Resources/Audio");
            Assert.IsTrue(seen.Add(pair.Value), $"Путь {pair.Value} указан для двух звуков");
        }
    }

    [Test]
    public void Catalog_EveryClipExistsInResources()
    {
        foreach (KeyValuePair<SoundId, string> pair in AudioCatalog.All)
        {
            AudioClip clip = Resources.Load<AudioClip>(pair.Value);
            Assert.IsNotNull(clip, $"Клип для {pair.Key} не найден: Resources/{pair.Value}.mp3");
        }
    }

    [Test]
    public void Mix_CombinesBusAndMasterVolumes()
    {
        Assert.AreEqual(0.9f, AudioMix.Combine(1f, 0.9f, 1f), 0.001f);
        Assert.AreEqual(0.125f, AudioMix.Combine(0.5f, 0.5f, 0.5f), 0.001f);
        Assert.AreEqual(0f, AudioMix.Combine(0f, 1f, 1f), 0.001f);
    }

    [Test]
    public void Mix_ClampsOutOfRangeInput()
    {
        Assert.AreEqual(1f, AudioMix.Combine(2f, 2f, 2f), 0.001f);
        Assert.AreEqual(0f, AudioMix.Combine(-1f, 1f, 1f), 0.001f);
        Assert.AreEqual(0f, AudioMix.Curve(0f), 0.001f);
        Assert.AreEqual(1f, AudioMix.Curve(1f), 0.001f);
        Assert.AreEqual(0.5f, AudioMix.Curve(0.5f), 0.001f);
    }
}
