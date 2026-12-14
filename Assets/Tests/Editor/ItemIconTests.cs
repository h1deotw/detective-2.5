using NUnit.Framework;
using UnityEngine;

// EditMode-тесты процедурных иконок: проверяют, что для каждого id предмета
// рисуется непустой силуэт и что неизвестный id уходит на фолбэк-спрайт.
public class ItemIconTests
{
    private static readonly string[] KnownIds =
    {
        "revolver", "shotgun", "kitchen_knife", "meyers_knife", "medkit",
        "ammo_9mm", "ammo_12ga", "newspaper", "bible", "vhs_tape",
        "syringe", "pills", "revolver_hud", "cartridge"
    };

    [TearDown]
    public void TearDown()
    {
        ItemIconFactory.ClearCache();
    }

    [Test]
    public void EveryKnownItemHasIcon()
    {
        foreach (string id in KnownIds)
        {
            Sprite sprite = ItemIconFactory.GetProcedural(id);
            Assert.IsNotNull(sprite, "Нет иконки для " + id);
            Assert.IsNotNull(sprite.texture, "Нет текстуры для " + id);
            Assert.AreEqual(256, sprite.texture.width);
            Assert.AreEqual(256, sprite.texture.height);
        }
    }

    [Test]
    public void IconSilhouetteIsNotBlankAndNotSolid()
    {
        foreach (string id in KnownIds)
        {
            float coverage = Coverage(ItemIconFactory.GetProcedural(id));
            Assert.Greater(coverage, 0.03f, id + ": силуэт пустой");
            Assert.Less(coverage, 0.80f, id + ": силуэт залит целиком");
        }
    }

    [Test]
    public void UnknownIdReturnsNull()
    {
        Assert.IsNull(ItemIconFactory.GetProcedural("unknown_item"));
        Assert.IsNull(ItemIconFactory.GetProcedural(null));
        Assert.IsNull(ItemIconFactory.GetProcedural(string.Empty));
    }

    [Test]
    public void SameIdReturnsCachedSprite()
    {
        Sprite first = ItemIconFactory.GetProcedural("revolver");
        Sprite second = ItemIconFactory.GetProcedural("revolver");
        Assert.AreSame(first, second);
    }

    [Test]
    public void DifferentItemsProduceDifferentIcons()
    {
        Sprite revolver = ItemIconFactory.GetProcedural("revolver");
        Sprite shotgun = ItemIconFactory.GetProcedural("shotgun");
        Assert.AreNotSame(revolver, shotgun);

        Color32[] a = revolver.texture.GetPixels32();
        Color32[] b = shotgun.texture.GetPixels32();
        int different = 0;
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i].a != b[i].a) different++;
        }

        Assert.Greater(different, 200, "Иконки револьвера и дробовика почти совпали");
    }

    private static float Coverage(Sprite sprite)
    {
        Color32[] pixels = sprite.texture.GetPixels32();
        int filled = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].a > 16) filled++;
        }

        return filled / (float)pixels.Length;
    }
}
