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
    public static long EarnedCoins(RewardSettings settings, int servedRequests, int stars, bool perfectStay) =>
        EarnedCoins(settings, (double)servedRequests, stars, perfectStay);

    // The same for requests counted in what a regular guest's request is worth, so a VIP's counts several.
    public static long EarnedCoins(RewardSettings settings, double servedRequests, int stars, bool perfectStay)
    {
        if (servedRequests <= 0) return 0;
        double coins = servedRequests * settings.coinsPerRequest * settings.CoinMultiplier(stars);
        if (perfectStay) coins *= 1.0 + settings.perfectStayBonus;
        return (long)System.Math.Round(coins);
    }

    // Coins a wave pays at least, for the guests who came. Nothing when nobody came.
    public static long GuaranteedCoins(RewardSettings settings, int guests) =>
        guests > 0 ? (long)guests * settings.guaranteedCoinsPerGuest : 0;

    // The same for guests counted in what a regular guest is worth, so a VIP counts several.
    public static long GuaranteedCoins(RewardSettings settings, double guests) =>
        guests > 0 ? (long)System.Math.Round(guests * settings.guaranteedCoinsPerGuest) : 0;

    // Energy the VIPs tip: energyPerVip for each VIP who came, only when the VIPs were above their share
    // of the guests and the guests were satisfied above the threshold. Nothing otherwise.
    public static int VipTipEnergy(RewardSettings settings, int guests, int vipGuests, float satisfaction)
    {
        if (guests <= 0 || vipGuests <= 0) return 0;
        if ((double)vipGuests / guests <= settings.vipEnergyMinShare) return 0;
        if (satisfaction <= settings.vipEnergyMinSatisfaction) return 0;
        return vipGuests * Mathf.Max(0, settings.energyPerVip);
    }

    // A count with its VIPs counted vipCoinMultiplier times. The VIPs are part of the count already.
    public static double Worth(int count, int vips, float vipCoinMultiplier) =>
        count + Mathf.Max(0, vips) * (double)Mathf.Max(0f, vipCoinMultiplier - 1f);

    // The reward of a finished wave from its counts. VIPs are part of guests and servedRequests,
    // the VIP counts only say how many of them pay vipCoinMultiplier times. Without them it pays as before.
    public static WaveReward Create(RewardSettings settings, string islandId, int waveNumber, int guests, int servedRequests,
        float satisfaction, int stars, bool perfectStay, int reputation, IEnumerable<NeedSatisfaction> needs,
        int vipGuests = 0, int vipServedRequests = 0, float vipCoinMultiplier = 1f)
    {
        long earned = EarnedCoins(settings, Worth(servedRequests, vipServedRequests, vipCoinMultiplier), stars, perfectStay);
        long guaranteed = GuaranteedCoins(settings, Worth(guests, vipGuests, vipCoinMultiplier));
        long coins = System.Math.Max(earned, guaranteed);

        // The same wave with every VIP paying like a regular guest. Never more than the coins, so tips are never negative.
        long regular = System.Math.Max(EarnedCoins(settings, servedRequests, stars, perfectStay), GuaranteedCoins(settings, guests));

        var reward = new WaveReward
        {
            islandId = islandId,
            waveNumber = waveNumber,
            guests = guests,
            vipGuests = Mathf.Max(0, vipGuests),
            servedRequests = Mathf.Max(0, servedRequests),
            satisfaction = satisfaction,
            stars = stars,
            perfectStay = perfectStay,
            earnedCoins = earned,
            coins = coins,
            vipTipCoins = System.Math.Max(0, coins - regular),
            vipTipEnergy = VipTipEnergy(settings, guests, vipGuests, satisfaction),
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
        // Those waves had no VIPs, so the VIP requests are never part of them.
        int unpaid = data.servedRequests - data.paidRequests;
        return Create(settings, data.islandId, data.waveNumber, data.arrived, unpaid,
            guests.Satisfaction, guests.Stars, guests.IsPerfectStay, guests.Reputation, data.needs,
            data.vipArrived, data.vipServedRequests, guests.VipCoinMultiplier);
    }
}