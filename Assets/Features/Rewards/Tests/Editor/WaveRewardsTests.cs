using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class WaveRewardsTests
{
    private RewardSettings settings;

    [SetUp]
    public void SetUp()
    {
        settings = ScriptableObject.CreateInstance<RewardSettings>();
        settings.coinsPerRequest = 10;
        settings.coinMultiplierByStars = new[] { .6f, .8f, 1f, 1.2f, 1.4f };
        settings.perfectStayBonus = .25f;
        settings.guaranteedCoinsPerGuest = 20;
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(settings);

    private WaveReward Reward(int guests, int requests, int stars, bool perfect = false, int reputation = 7) =>
        WaveRewards.Create(settings, "island", 3, guests, requests, .8f, stars, perfect, reputation, null);

    [Test]
    public void EarnedCoins_ScaleWithRequestsAndStars()
    {
        Assert.That(WaveRewards.EarnedCoins(settings, 10, 3, false), Is.EqualTo(100));
        Assert.That(WaveRewards.EarnedCoins(settings, 10, 1, false), Is.EqualTo(60));
        Assert.That(WaveRewards.EarnedCoins(settings, 10, 5, false), Is.EqualTo(140));
    }

    [Test]
    public void EarnedCoins_PerfectStayAddsTheBonus()
    {
        Assert.That(WaveRewards.EarnedCoins(settings, 10, 5, true), Is.EqualTo(175));
    }

    [Test]
    public void EarnedCoins_NoRequestsEarnNothing()
    {
        Assert.That(WaveRewards.EarnedCoins(settings, 0, 5, true), Is.EqualTo(0));
    }

    [Test]
    public void GoodWave_PaysWhatItEarned()
    {
        WaveReward reward = Reward(guests: 4, requests: 10, stars: 4);

        Assert.That(reward.earnedCoins, Is.EqualTo(120));
        Assert.That(reward.coins, Is.EqualTo(120));
        Assert.That(reward.guaranteed, Is.False);
    }

    [Test]
    public void BadWave_PaysTheGuaranteedMinimum()
    {
        WaveReward reward = Reward(guests: 4, requests: 2, stars: 1);

        Assert.That(reward.earnedCoins, Is.EqualTo(12));
        Assert.That(reward.coins, Is.EqualTo(80));
        Assert.That(reward.guaranteed, Is.True);
    }

    [Test]
    public void Minimum_GrowsWithTheGuestsWhoCame()
    {
        Assert.That(WaveRewards.GuaranteedCoins(settings, 6), Is.EqualTo(120));
        Assert.That(WaveRewards.GuaranteedCoins(settings, 0), Is.EqualTo(0));
    }

    [Test]
    public void NobodyCame_PaysNothing()
    {
        WaveReward reward = Reward(guests: 0, requests: 0, stars: 1, reputation: 0);

        Assert.That(reward.coins, Is.EqualTo(0));
        Assert.That(reward.guaranteed, Is.False);
    }

    [Test]
    public void Reward_CarriesReputationAndResults()
    {
        var needs = new List<NeedSatisfaction> { new NeedSatisfaction { category = BuildingCategory.Food, sum = 3f, units = 4 } };

        WaveReward reward = WaveRewards.Create(settings, "start", 5, 4, 10, .9f, 5, false, 12, needs);
        needs[0].units = 99;

        Assert.That(reward.reputation, Is.EqualTo(12));
        Assert.That(reward.waveNumber, Is.EqualTo(5));
        Assert.That(reward.stars, Is.EqualTo(5));
        Assert.That(reward.needs, Has.Count.EqualTo(1));
        Assert.That(reward.needs[0].units, Is.EqualTo(4), "the reward keeps its own copy");
    }

    [Test]
    public void Settings_RejectWrongMultiplierCount()
    {
        settings.coinMultiplierByStars = new[] { 1f, 1f };

        Assert.That(settings.Validate(), Is.Not.Empty);
    }
}
