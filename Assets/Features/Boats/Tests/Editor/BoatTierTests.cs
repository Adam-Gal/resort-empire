using NUnit.Framework;
using UnityEngine;

public class BoatTierTests
{
    private GameObject fallback;
    private GameObject[] byLevel;
    private GameObject[] made;

    [SetUp]
    public void SetUp()
    {
        fallback = new GameObject("Fallback");
        made = new[] { new GameObject("T1"), new GameObject("T2"), new GameObject("T3") };
        byLevel = (GameObject[])made.Clone();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(fallback);
        foreach (GameObject boat in made) Object.DestroyImmediate(boat);
    }

    [Test]
    public void EachHarborLevel_GetsItsOwnBoat()
    {
        Assert.That(BoatManager.PickForLevel(byLevel, 0, fallback), Is.SameAs(byLevel[0]));
        Assert.That(BoatManager.PickForLevel(byLevel, 2, fallback), Is.SameAs(byLevel[2]));
    }

    [Test]
    public void LevelPastTheList_GetsTheLastBoat()
    {
        Assert.That(BoatManager.PickForLevel(byLevel, 7, fallback), Is.SameAs(byLevel[2]));
    }

    [Test]
    public void DockPoint_MovesOutAwayFromTheHarbor()
    {
        var dock = BoatManager.DockPoint(new Vector3(-3f, -4f, 0f), Vector3.zero, 5f);
        Assert.That(dock.x, Is.EqualTo(-6f).Within(1e-4f));
        Assert.That(dock.y, Is.EqualTo(-8f).Within(1e-4f));
    }

    [Test]
    public void DockPoint_WithoutClearance_StaysAtTheAnchor()
    {
        var anchor = new Vector3(1f, 2f, 0f);
        Assert.That(BoatManager.DockPoint(anchor, Vector3.zero, 0f), Is.EqualTo(anchor));
        Assert.That(BoatManager.DockPoint(anchor, anchor, 2f), Is.EqualTo(anchor));
    }

    [Test]
    public void EmptySlotOrList_FallsBackToTheBoatPrefab()
    {
        byLevel[1] = null;
        Assert.That(BoatManager.PickForLevel(byLevel, 1, fallback), Is.SameAs(fallback));
        Assert.That(BoatManager.PickForLevel(new GameObject[0], 3, fallback), Is.SameAs(fallback));
        Assert.That(BoatManager.PickForLevel(null, 0, fallback), Is.SameAs(fallback));
    }
}
