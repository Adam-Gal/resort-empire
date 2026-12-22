using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// Checks the level lists in the building assets, a mistake there is easy to make and hard to see.
public class BuildingLevelsTests
{
    private static IEnumerable<BuildingDefinition> BuildingsWithLevels()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:BuildingDefinition"))
        {
            var building = AssetDatabase.LoadAssetAtPath<BuildingDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (building != null && building.HasLevel(0)) yield return building;
        }
    }

    private static long Price(BuildingLevel level)
    {
        long total = 0;
        if (level.upgradeCost != null)
            foreach (ResourceCost cost in level.upgradeCost) total += cost.amount;
        return total;
    }

    [TestCaseSource(nameof(BuildingsWithLevels))]
    public void FirstLevelIsFree_AndEveryUpgradeCostsMore(BuildingDefinition building)
    {
        Assert.That(Price(building.levels[0]), Is.EqualTo(0), "the first level is paid by the building's own price");
        for (int i = 1; i < building.levels.Length; i++)
            Assert.That(Price(building.levels[i]), Is.GreaterThan(Price(building.levels[i - 1])), $"price of level {i + 1}");
    }

    [TestCaseSource(nameof(BuildingsWithLevels))]
    public void CapacityGrowsWithEveryLevel(BuildingDefinition building)
    {
        for (int i = 1; i < building.levels.Length; i++)
            Assert.That(building.levels[i].capacity, Is.GreaterThan(building.levels[i - 1].capacity), $"capacity of level {i + 1}");
    }

    [TestCaseSource(nameof(BuildingsWithLevels))]
    public void EveryLevelHasItsOwnArt(BuildingDefinition building)
    {
        var seen = new HashSet<GameObject>();
        for (int i = 0; i < building.levels.Length; i++)
        {
            Assert.That(building.levels[i].prefab != null, Is.True, $"art of level {i + 1}");
            Assert.That(seen.Add(building.levels[i].prefab), Is.True, $"level {i + 1} repeats the art of a lower one");
        }
    }
}
