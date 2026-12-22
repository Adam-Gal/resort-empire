using System;
using UnityEngine;

// Picture at the top of a building dialog, one per kind of building.
[Serializable]
public struct CategoryBanner
{
    public BuildingCategory category;
    public Sprite sprite;

    // The banner of the category, or the fallback when it has none of its own.
    public static Sprite Find(CategoryBanner[] banners, BuildingCategory category, Sprite fallback)
    {
        if (banners != null)
            foreach (CategoryBanner banner in banners)
                if (banner.category == category && banner.sprite != null) return banner.sprite;
        return fallback;
    }
}
