using System.Collections.Generic;
using UnityEngine;

// Tuning of the guests a wave brings. Values live here so they can change without touching the rules.
[CreateAssetMenu(menuName = "Resort Empire/Guests/Guest Settings", fileName = "GuestSettings")]
public class GuestSettings : ScriptableObject
{
    [Header("Arrivals")]
    //Guests the first wave on an island brings
    [Min(1)] public int baseGuests = 4;

    //Added with every later wave on the same island
    [Min(0)] public int guestsPerWave = 2;

    //No wave brings more than this
    [Min(1)] public int maxGuests = 60;

    //Part of the request window over which guests arrive, the rest lets the last ones finish
    [Range(.1f, 1f)] public float arrivalShare = .75f;

    //Boats bringing the guests of a wave, evenly over the arrival part of the window, the first one right away.
    //Each brings its share of the guests
    [Min(1)] public int boatsPerWave = 3;

    //Seconds between two guests stepping off the same boat, so they leave the harbor almost together
    [Min(0f)] public float disembarkSeconds = .6f;

    //Chance a new arrival is a couple, two guests who share a room and go everywhere together
    [Range(0f, 1f)] public float coupleChance = .3f;

    [Header("VIP guests")]
    //First wave on an island that can bring VIPs, the waves before it never do
    [Min(1)] public int vipFirstWave = 6;

    //Chance a wave brings any VIPs: the min at the first VIP wave, rising in a straight line
    //to the max at vipFullChanceWave and staying there
    [Range(0f, 1f)] public float vipMinChance = .2f;
    [Range(0f, 1f)] public float vipMaxChance = 1f;
    [Min(1)] public int vipFullChanceWave = 15;

    //Most of a wave's guests that can be VIPs, rounded down. A wave with VIPs brings 1 up to this many
    [Range(0f, 1f)] public float vipMaxShare = .2f;

    //Coins a VIP brings at the end of the wave, against a regular guest (5 is 500 %)
    [Min(1f)] public float vipCoinMultiplier = 5f;

    //Places a VIP takes at every building against a regular guest, beds included (3 is 3x the space).
    //A VIP always comes alone
    [Min(1)] public int vipSpace = 3;

    [Header("Walking")]
    //World units a guest walks per second along the paths, on screen and for the simulation alike,
    //so the layout of the buildings sets how long a walk takes. Walking is not waiting, it costs no stars
    [Min(.05f)] public float walkSpeed = 1f;

    [Header("Requests")]
    //Chance a guest also asks for each optional service the island offers, a pool, a spa or a tennis court.
    //Food and drinks are always asked for, an optional service never while the island has none
    [Range(0f, 1f)] public float optionalServiceChance = .6f;

    //Seconds one guest is served at a building, a speed up divides it
    [Min(.1f)] public float serviceSeconds = 5f;

    //Seconds a guest rests in their room between two requests
    [Min(0f)] public float minBreakSeconds = 4f;
    [Min(0f)] public float maxBreakSeconds = 8f;

    [Header("Patience")]
    //Seconds a guest waits in a queue before leaving, their request then counts at the unit floor
    [Min(1f)] public float queuePatienceSeconds = 25f;

    //Seconds a new guest waits for a free room before leaving, the room then counts at the unit floor
    [Min(1f)] public float roomPatienceSeconds = 60f;

    [Header("Satisfaction")]
    //Every need served is one unit of satisfaction, a couple brings two. A unit waited for up to the grace
    //counts in full, then less and less until the limit, and from there at the unit floor
    [Min(0f)] public float patienceGraceSeconds = 10f;
    [Min(0f)] public float patienceLimitSeconds = 30f;

    //Least a unit counts however long it waited, or when the guest gave up on it
    [Range(0f, 1f)] public float unitFloor = .25f;

    //Least a whole wave scores, its 1 star. Must stay above the unit floor and below 3 stars,
    //or the stars below it can never be reached
    [Range(0f, 1f)] public float waveFloor = .40f;

    //How much each service counts in the wave's score, 1 when not listed
    public NeedWeight[] needWeights = new NeedWeight[0];

    //Least score for 1 to 5 stars, rising. Reaching 1 (100 %) is a perfect stay
    public float[] starThresholds = { .40f, .55f, .70f, .80f, .90f };

    [Header("Rewards")]
    //Coins are counted by the rewards feature (RewardSettings), reputation here

    //Reputation the wave gives for each of its guests, by the wave's 1 to 5 stars, rounded at the end
    public float[] reputationPerGuestByStars = { .25f, .75f, 1.5f, 2.25f, 3f };

    //Share added to the 5 star reputation for a perfect stay
    [Min(0f)] public float perfectStayBonus = .25f;

    [System.Serializable]
    public struct NeedWeight
    {
        public BuildingCategory category;
        [Min(0f)] public float weight;
    }

    // Guests the given wave brings to an island.
    public int GuestsForWave(int waveNumber) =>
        Mathf.Min(maxGuests, baseGuests + guestsPerWave * Mathf.Max(0, waveNumber - 1));

    // Chance the given wave on an island brings any VIPs, 0 before the first VIP wave.
    public float VipChanceForWave(int waveNumber)
    {
        if (waveNumber < vipFirstWave) return 0f;
        int span = vipFullChanceWave - vipFirstWave;
        float t = span > 0 ? (waveNumber - vipFirstWave) / (float)span : 1f;
        return Mathf.Lerp(vipMinChance, vipMaxChance, Mathf.Clamp01(t));
    }

    // Most VIPs a wave of this many guests may bring.
    public int MaxVipsFor(int totalGuests) =>
        Mathf.Max(0, Mathf.FloorToInt(totalGuests * vipMaxShare + .0001f));

    // How much a need counts in the wave's score.
    public float WeightFor(BuildingCategory category)
    {
        if (needWeights != null)
            foreach (NeedWeight entry in needWeights)
                if (entry.category == category) return entry.weight;
        return 1f;
    }

    // Problems that make the settings unusable, empty when they are fine.
    public List<string> Validate()
    {
        var problems = new List<string>();
        if (baseGuests < 1) problems.Add("A wave must bring at least 1 guest.");
        if (maxGuests < baseGuests) problems.Add("Max guests must not be lower than base guests.");
        if (maxBreakSeconds < minBreakSeconds) problems.Add("Max break must not be shorter than min break.");
        if (serviceSeconds <= 0f) problems.Add("Service must take some time.");
        if (walkSpeed <= 0f) problems.Add("Guests must walk at some speed.");
        if (patienceLimitSeconds < patienceGraceSeconds) problems.Add("Patience limit must not be shorter than the grace.");
        if (vipMaxChance < vipMinChance) problems.Add("VIP max chance must not be lower than the min chance.");
        if (vipFullChanceWave < vipFirstWave) problems.Add("VIP full chance wave must not come before the first VIP wave.");
        if (vipCoinMultiplier < 1f) problems.Add("A VIP must bring at least the coins of a regular guest.");
        if (vipSpace < 1) problems.Add("A VIP must take at least the space of a regular guest.");
        if (starThresholds == null || starThresholds.Length != 5) problems.Add("Star thresholds need exactly 5 values, for 1 to 5 stars.");
        else
        {
            for (int i = 1; i < starThresholds.Length; i++)
                if (starThresholds[i] <= starThresholds[i - 1]) problems.Add("Star thresholds must rise from 1 to 5 stars.");
            // Spec rule, not a tuning choice: unit floor < wave floor < 3 stars.
            if (unitFloor >= waveFloor) problems.Add("The unit floor must stay below the wave floor, or the lowest stars can never be reached.");
            if (waveFloor >= starThresholds[2]) problems.Add("The wave floor must stay below 3 stars.");
        }
        if (reputationPerGuestByStars == null || reputationPerGuestByStars.Length != 5) problems.Add("Reputation per guest needs exactly 5 values, for 1 to 5 stars.");
        return problems;
    }

    private void OnValidate()
    {
        foreach (string problem in Validate()) Debug.LogWarning($"[GuestSettings] {problem}", this);
    }
}