using UnityEngine;

// How satisfied a wave's guests were, built up quietly during the wave and judged once it is complete.
// The unit is a need, not a guest: every food, drink, room or activity served is one unit with its own wait.
//
//   wave score = max(wave floor, sum of unit score × need weight / sum of need weights)
//
// A unit waited for up to the grace scores 100 %, then falls in a straight line to the unit floor at the limit
// and stays there. A unit the guest gave up on scores the unit floor. Nothing of this is shown during the wave,
// the player sees lines and warnings; the score appears on the wave results.
public static class WaveSatisfaction
{
    //Loads are sums of fractions, so 100 % can come out a hair below 1
    private const float PerfectMargin = .0001f;

    // Score of one unit of need after waiting this long, from the unit floor to 1.
    public static float UnitScore(GuestSettings settings, float waitedSeconds)
    {
        float grace = settings.patienceGraceSeconds;
        float limit = Mathf.Max(grace, settings.patienceLimitSeconds);
        if (waitedSeconds <= grace) return 1f;
        if (waitedSeconds >= limit) return settings.unitFloor;
        float t = (waitedSeconds - grace) / (limit - grace);
        return Mathf.Lerp(1f, settings.unitFloor, t);
    }

    // Score of the whole wave from its units, never below the wave floor. Before any unit counted, the floor.
    public static float WaveScore(GuestSettings settings, float weightedSum, float weights)
    {
        float average = weights > 0f ? weightedSum / weights : 0f;
        return Mathf.Clamp(Mathf.Max(settings.waveFloor, average), 0f, 1f);
    }

    // Stars for a wave score, 1 to 5. The wave floor is 1 star, so no wave ends with none.
    public static int Stars(GuestSettings settings, float score)
    {
        int stars = 1;
        for (int i = 0; i < settings.starThresholds.Length; i++)
            if (score >= settings.starThresholds[i] - PerfectMargin) stars = i + 1;
        return Mathf.Clamp(stars, 1, 5);
    }

    // Every unit served within the grace.
    public static bool IsPerfect(float score) => score >= 1f - PerfectMargin;

    // Reputation the wave gives: per guest by its stars, a perfect stay adds a bonus on top.
    public static int Reputation(GuestSettings settings, int guests, float score)
    {
        if (guests <= 0) return 0;
        float perGuest = settings.reputationPerGuestByStars[Stars(settings, score) - 1];
        if (IsPerfect(score)) perGuest *= 1f + settings.perfectStayBonus;
        return Mathf.RoundToInt(guests * perGuest);
    }
}
