using System;
using System.Collections.Generic;

// What one finished wave earned, waiting until the player claims it.
// Keeps the wave's results too, so they can be shown again after the game was closed.
[Serializable]
public class WaveReward
{
    public string islandId;
    public int waveNumber;

    //Guests who came and requests served, what the coins are counted from
    public int guests;
    public int servedRequests;

    //How satisfied the guests were, as shown on the results
    public float satisfaction;
    public int stars;
    public bool perfectStay;
    public List<NeedSatisfaction> needs = new List<NeedSatisfaction>();

    //Coins the wave earned by its requests and stars, before the guaranteed minimum
    public long earnedCoins;

    //Coins paid on claim, never below the guaranteed minimum
    public long coins;

    //On when the guaranteed minimum paid more than the wave earned
    public bool guaranteed;

    public int reputation;

    //Energy paid on claim, by the wave's stars. Rewards saved before energy existed read 0
    public int energy;
}

// Rewards not claimed yet, written to application.persistentDataPath as json.
[Serializable]
public class RewardSaveData
{
    public int version = 1;
    public List<WaveReward> pending = new List<WaveReward>();
}
