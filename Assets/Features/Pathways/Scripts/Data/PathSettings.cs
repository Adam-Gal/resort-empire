using System.Collections.Generic;
using UnityEngine;

// Tuning of the paths the game lays for the player: the route it offers after a building goes up,
// and the one-time layout an older save gets.
[CreateAssetMenu(menuName = "Resort Empire/Pathways/Path Settings", fileName = "PathSettings")]
public class PathSettings : ScriptableObject
{
    [Header("Harbors")]
    //How many cells from the end of a pier its first path piece may lie, past water or rocks
    [Min(1)] public int harborReach = 8;

    [Header("Suggested routes")]
    //Cost of one path piece on open ground
    [Min(1)] public int stepCost = 2;

    //Added for each turn, so suggested paths run straight instead of in steps
    [Min(0)] public int turnCost = 2;

    //Added for a piece on the shore, so paths keep off it unless there is no other way
    [Min(0)] public int shoreCost = 3;

    //Longest route offered, in pieces. A building further from any path gets no offer
    [Min(1)] public int maxSuggestedPieces = 80;

    [Header("Effects")]
    //How far a new piece starts shrunk and swells past its size before it settles, 0 turns the hop off
    [Range(0f, .5f)] public float layBounce = .25f;
    [Min(0f)] public float layBounceDuration = .4f;

    //Seconds between the hops of a route's pieces, so they land one after another from where it starts
    [Min(0f)] public float layStagger = .03f;

    // The cost limit the search stops at, a straight run of the longest route plus a few turns.
    public int MaxRouteCost => maxSuggestedPieces * (stepCost + shoreCost) + turnCost * 8;

    // Problems that make the values unusable, empty when they are fine.
    public List<string> Validate()
    {
        var problems = new List<string>();
        if (stepCost < 1) problems.Add("stepCost must be at least 1, or every route would be free.");
        if (turnCost > stepCost * 4) problems.Add("turnCost is so high that routes take long detours to avoid a single turn.");
        if (maxSuggestedPieces < harborReach) problems.Add("maxSuggestedPieces is below harborReach, a building beside the harbor might get no offer.");
        return problems;
    }

    private void OnValidate()
    {
        foreach (string problem in Validate()) Debug.LogWarning($"[PathSettings] {problem}", this);
    }
}
