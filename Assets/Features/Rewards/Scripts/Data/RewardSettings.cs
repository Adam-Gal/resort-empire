using System.Collections.Generic;
using UnityEngine;

// Tuning of what a finished wave pays in coins. Values live here so they can change without touching the rules.
[CreateAssetMenu(menuName = "Resort Empire/Rewards/Reward Settings", fileName = "RewardSettings")]
public class RewardSettings : ScriptableObject
{
    [Header("Coins")]
    //Coins for every request served in the wave, before the stars scale them
    [Min(0)] public int coinsPerRequest = 15;

    //Coins are multiplied by this for the wave's 1 to 5 stars
    public float[] coinMultiplierByStars = { .6f, .8f, 1f, 1.2f, 1.4f };

    //Share added on top for a perfect stay
    [Min(0f)] public float perfectStayBonus = .25f;

    [Header("Guaranteed minimum")]
    //Coins a wave pays at least for every guest who came, however badly it went
    [Min(0)] public int guaranteedCoinsPerGuest = 20;

    [Header("Energy")]
    //Energy a finished wave pays for its 1 to 5 stars, the same for any number of guests
    public int[] energyByStars = { 0, 1, 1, 2, 3 };

    //Energy added on top for a perfect stay
    [Min(0)] public int perfectStayEnergy = 2;

    [Header("VIP energy tips")]
    //VIPs leave energy as a tip only when their share of the guests who came is above this (.05 is 5 %)
    [Range(0f, 1f)] public float vipEnergyMinShare = .05f;

    //...and the wave's guest satisfaction is above this (.79 is 79 %)
    [Range(0f, 1f)] public float vipEnergyMinSatisfaction = .79f;

    //Energy each VIP who came leaves then
    [Min(0)] public int energyPerVip = 1;

    // How much the wave's stars scale its coins.
    public float CoinMultiplier(int stars) =>
        coinMultiplierByStars[Mathf.Clamp(stars, 1, coinMultiplierByStars.Length) - 1];

    // Energy the wave's stars pay, before the perfect stay bonus. Nothing when the table is empty,
    // so a mistake in the settings costs the energy only and never the whole reward.
    public int EnergyForStars(int stars) =>
        energyByStars == null || energyByStars.Length == 0
            ? 0
            : energyByStars[Mathf.Clamp(stars, 1, energyByStars.Length) - 1];

    // Problems that make the settings unusable, empty when they are fine.
    public List<string> Validate()
    {
        var problems = new List<string>();
        if (coinMultiplierByStars == null || coinMultiplierByStars.Length != 5)
            problems.Add("Coin multiplier needs exactly 5 values, for 1 to 5 stars.");
        else
            foreach (float multiplier in coinMultiplierByStars)
                if (multiplier < 0f) { problems.Add("Coin multipliers must not be negative."); break; }

        if (energyByStars == null || energyByStars.Length != 5)
            problems.Add("Energy needs exactly 5 values, for 1 to 5 stars.");
        else
            foreach (int energy in energyByStars)
                if (energy < 0) { problems.Add("Energy per stars must not be negative."); break; }
        return problems;
    }

    private void OnValidate()
    {
        foreach (string problem in Validate()) Debug.LogWarning($"[RewardSettings] {problem}", this);
    }
}