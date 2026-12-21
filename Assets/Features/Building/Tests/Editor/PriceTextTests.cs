using NUnit.Framework;

public class PriceTextTests
{
    private static string Price(long amount, bool abbreviate = true) =>
        BuildMenuUI.FormatCost(new[] { new ResourceCost(ResourceType.Money, amount) }, abbreviate);

    [TestCase(600, "600")]
    [TestCase(2000, "2K")]
    [TestCase(1000000, "1M")]
    public void RoundPrices_AreShortened(long amount, string expected)
    {
        Assert.That(Price(amount), Is.EqualTo(expected));
    }

    [TestCase(1037, "1\u00A0037")]
    [TestCase(1550, "1\u00A0550")]
    [TestCase(1000050, "1\u00A0000\u00A0050")]
    public void OtherPrices_AreShownInFull(long amount, string expected)
    {
        Assert.That(Price(amount), Is.EqualTo(expected));
    }

    [Test]
    public void FullPrice_IsNeverShortened()
    {
        Assert.That(Price(2000, false), Is.EqualTo("2\u00A0000"));
    }
}
