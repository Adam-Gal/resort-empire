using NUnit.Framework;
using UnityEngine;

// The wave bar between the resort value and the coins, on screens 1080 units high.
public class FitBetweenTests
{
    private static Vector2 Fit(float screen) => FitBetween.Fit(screen, 365f, 505f, 660f, -20f);

    [Test]
    public void WideScreen_StaysAsLaidOut()
    {
        Assert.That(Fit(1920f), Is.EqualTo(new Vector2(660f, -20f)));
        Assert.That(Fit(2400f), Is.EqualTo(new Vector2(660f, -20f)));
    }

    [TestCase(1440f)]
    [TestCase(1620f)]
    [TestCase(1728f)]
    public void NarrowScreen_KeepsClearOfBothSides(float screen)
    {
        Vector2 fitted = Fit(screen);
        float left = screen * .5f + fitted.y - fitted.x * .5f;

        Assert.That(left, Is.GreaterThanOrEqualTo(365f - .01f));
        Assert.That(left + fitted.x, Is.LessThanOrEqualTo(screen - 505f + .01f));
    }
}
