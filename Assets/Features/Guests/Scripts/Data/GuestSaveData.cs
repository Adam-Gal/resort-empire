using System;
using System.Collections.Generic;

// The three basic needs every guest has. A guest can have any of them met.
[Flags]
public enum GuestNeeds
{
    None = 0,
    Accommodation = 1,
    Food = 2,
    Drinks = 4,
    All = Accommodation | Food | Drinks
}

public static class GuestNeedsInfo
{
    public static readonly GuestNeeds[] Basic = { GuestNeeds.Accommodation, GuestNeeds.Food, GuestNeeds.Drinks };

    // The need a service meets, None for extras like activities.
    public static GuestNeeds For(BuildingCategory category)
    {
        switch (category)
        {
            case BuildingCategory.Rooms: return GuestNeeds.Accommodation;
            case BuildingCategory.Food: return GuestNeeds.Food;
            case BuildingCategory.Drinks: return GuestNeeds.Drinks;
            default: return GuestNeeds.None;
        }
    }

    public static string DisplayName(GuestNeeds need)
    {
        switch (need)
        {
            case GuestNeeds.Accommodation: return "Ubytovanie";
            case GuestNeeds.Food: return "Jedlo";
            case GuestNeeds.Drinks: return "Nápoje";
            default: return need.ToString();
        }
    }

    // Name of what guests asked a service building for, as the wave results list it.
    public static string ServiceName(BuildingCategory category)
    {
        switch (category)
        {
            case BuildingCategory.Rooms: return "Ubytovanie";
            case BuildingCategory.Food: return "Jedlo";
            case BuildingCategory.Drinks: return "Nápoje";
            case BuildingCategory.Pool: return "Bazén";
            case BuildingCategory.Spa: return "Wellness";
            case BuildingCategory.Tennis: return "Tenis";
            case BuildingCategory.Activities: return "Aktivity";
            default: return category.ToString();
        }
    }

    // How many of the basic needs are missing.
    public static int CountMissing(GuestNeeds met)
    {
        int missing = 0;
        foreach (GuestNeeds need in Basic)
            if ((met & need) == 0) missing++;
        return missing;
    }
}

public enum GuestState
{
    // Arrived, no room was free yet.
    WaitingForRoom,

    // In their room between two requests.
    Resting,

    // Waiting at a building for a free spot.
    Queued,

    // Being served at a building.
    InService,

    // Checked out, happy or not.
    Left,

    // On the way to their room, from the harbor or after a service.
    GoingToRoom,

    // On the way to a service building, they join its queue on arrival.
    GoingToService,

    // Checked out and rated, walking back to the harbor.
    Leaving
}

// One party of a running wave, a single guest, a couple or a VIP. A couple counts as two guests:
// two beds, two places at a service and two ratings. A VIP is one guest who takes the places of several
// (GuestSettings.vipSpace) everywhere and brings more coins, but is rated once like any other guest.
[Serializable]
public class GuestData
{
    //Never reused within a wave, so the party keeps its look on screen
    public int id;

    //Guests in the party, 1 or 2. Saves from before couples have 0, read as 1
    public int size = 1;

    //Which figure is drawn for a single guest, 0 a man, 1 a woman
    public int look;

    //A VIP guest, always alone
    public bool vip;

    //Places each guest of the party takes at a building, beds included. Fixed on arrival, so changing
    //the settings mid wave does not move guests already there. Saves from before VIPs have 0, read as 1
    public int spaceEach = 1;

    //Order of arrival, then order of joining the current queue
    public int ticket;
    public GuestState state;

    //Building key of the room, empty until one was free
    public string room;

    //Building key of the service they wait for or are served at
    public string building;
    public BuildingCategory current;

    //Services still to ask for, in order
    public List<BuildingCategory> requests = new List<BuildingCategory>();

    //Seconds waited for the current need, rested, still to be served or still to walk, depending on the state
    public float timer;

    //Where the current walk started, a building key or the harbor, and how long the whole walk takes
    public string from;
    public float walkSeconds;

    //Basic needs met so far, a room on arrival, then food and drinks when served
    public GuestNeeds met;

    // Head count, what the guest counters and ratings use.
    public int People => size > 1 ? size : 1;

    // Places the party takes at a building, what capacity and loads use.
    public int Space => People * (spaceEach > 1 ? spaceEach : 1);
}

// Guests of the wave running on one island.
[Serializable]
public class GuestWaveData
{
    public string islandId;
    public int waveNumber;
    public int totalGuests;
    public int arrived;
    public int nextTicket;
    public int nextId;

    //VIPs among the total guests, rolled when the wave is made, and how many of them arrived.
    //Saves from before VIPs have 0, so their waves go on without any
    public int vipGuests;
    public int vipArrived;

    //State of the random numbers, so a loaded wave goes on the same way
    public uint random;

    public int servedRequests;

    //Requests served to VIPs, also counted in servedRequests
    public int vipServedRequests;

    //Guests who got a room, were served food and were served drinks, each counted once
    public int housedGuests;
    public int fedGuests;
    public int refreshedGuests;

    //Requests older versions already paid during the wave, the reward leaves them out. 0 for new waves
    public int paidRequests;

    public int happyGuests;
    public int unhappyGuests;

    //VIPs who left happy, also counted in happyGuests
    public int vipHappyGuests;

    //Satisfaction of every unit of need judged so far, weighted, and the weights. One served or given up
    //request of one guest is a unit, so a couple's meal is two
    public float satisfactionSum;
    public float satisfactionWeight;
    public int satisfactionUnits;

    //The same per need, for the wave results
    public List<NeedSatisfaction> needs = new List<NeedSatisfaction>();

    public List<GuestData> guests = new List<GuestData>();
}

// Satisfaction of one need over a wave: its units' scores summed and how many there were.
[Serializable]
public class NeedSatisfaction
{
    public BuildingCategory category;
    public float sum;
    public int units;

    public float Average => units > 0 ? sum / units : 0f;
}

// Guests of all running waves, written to application.persistentDataPath as json.
[Serializable]
public class GuestSaveData
{
    public int version = 1;
    public List<GuestWaveData> waves = new List<GuestWaveData>();
}