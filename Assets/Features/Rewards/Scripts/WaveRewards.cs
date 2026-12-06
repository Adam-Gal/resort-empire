using System.Collections.Generic;
using UnityEngine;

// What a finished wave pays in coins.
//
//   earned = requests served × coins per request × multiplier by stars (× 1 + bonus for a perfect stay)
//   paid   = max(earned, guests × guaranteed coins per guest)
//
//   energy = energy by stars (+ perfect stay energy), nothing when nobody came
//
// Reputation is counted from the guests' satisfaction as before, the reward only carries it.
public static class WaveRewards
{
    // Energy the wave pays. A flat amount by stars, so bigger waves do not flood the player with energy.
    public static int EarnedEnergy(RewardSettings settings, int guests, int stars, bool perfectStay)
    {
        if (guests <= 0) return 0;
        int energy = settings.EnergyForStars(stars);
        if (perfectStay) energy += settings.perfectStayEnergy;
        return Mathf.Max(0, energy);
    }

    // Coins the requests and stars earned, before the guaranteed minimum.
    public static long EarnedCoins(RewardSettings settings, int servedRequests, int stars, bool perfectStay)
    {
        if (servedRequests <= 0) return 0;
        double coins = (double)servedRequests * settings.coinsPerRequest * settings.CoinMultiplier(stars);
        if (perfectStay) coins *= 1.0 + settings.perfectStayBonus;
        return (long)System.Math.Round(coins);
    }

    // Coins a wave pays at least, for the guests who came. Nothing when nobody came.
    public static long GuaranteedCoins(RewardSettings settings, int guests) =>
        guests > 0 ? (long)guests * settings.guaranteedCoinsPerGuest : 0;

    // The reward of a finished wave from its counts.
    public static WaveReward Create(RewardSettings settings, string islandId, int waveNumber, int guests, int servedRequests,
        float satisfaction, int stars, bool perfectStay, int reputation, IEnumerable<NeedSatisfaction> needs)
    {
        long earned = EarnedCoins(settings, servedRequests, stars, perfectStay);
        long guaranteed = GuaranteedCoins(settings, guests);

        var reward = new WaveReward
        {
            islandId = islandId,
            waveNumber = waveNumber,
            guests = guests,
            servedRequests = Mathf.Max(0, servedRequests),
            satisfaction = satisfaction,
            stars = stars,
            perfectStay = perfectStay,
            earnedCoins = earned,
            coins = System.Math.Max(earned, guaranteed),
            guaranteed = guaranteed > earned,
            reputation = Mathf.Max(0, reputation),
            energy = EarnedEnergy(settings, guests, stars, perfectStay)
        };

        // Copies, so the reward keeps its numbers however the wave's own data changes.
        if (needs != null)
            foreach (NeedSatisfaction need in needs)
                if (need != null) reward.needs.Add(new NeedSatisfaction { category = need.category, sum = need.sum, units = need.units });

        return reward;
    }

    // The reward of a wave whose guests all checked out.
    public static WaveReward Create(RewardSettings settings, GuestSimulation guests)
    {
        GuestWaveData data = guests.Data;
        // Requests a version before rewards already paid during the wave are not paid twice.
        int unpaid = data.servedRequests - data.paidRequests;
        return Create(settings, data.islandId, data.waveNumber, data.arrived, unpaid,
            guests.Satisfaction, guests.Stars, guests.IsPerfectStay, guests.Reputation, data.needs);
    }
}
