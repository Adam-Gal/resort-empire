using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Turns every finished wave into a reward of coins, reputation and energy and keeps it until the player claims it.
// Nothing is paid before the claim. Unclaimed rewards are saved, so closing the game loses none.
// Runs early, so the results popup finds the saved rewards when it starts.
[DefaultExecutionOrder(-60)]
public class RewardManager : MonoBehaviour
{
    public static RewardManager Instance { get; private set; }

    [SerializeField] private RewardSettings settings;
    [SerializeField] private string saveFileName = "rewards_save.json";

    private readonly List<WaveReward> pending = new List<WaveReward>();

    // A wave finished and its reward waits to be claimed.
    public event Action<WaveReward> RewardAdded;

    // A reward was claimed and paid.
    public event Action<WaveReward> RewardClaimed;

    public RewardSettings Settings => settings;

    // Rewards waiting to be claimed, oldest first.
    public IReadOnlyList<WaveReward> Pending => pending;

    private string SavePath => Path.Combine(Application.persistentDataPath, saveFileName);
    private string TempSavePath => SavePath + ".tmp";

    private void Awake()
    {
        Instance = this;
        foreach (string problem in settings.Validate())
            Debug.LogError($"[RewardManager] Reward settings: {problem}", settings);
        Load();
    }

    private void Start()
    {
        if (GuestManager.Instance != null) GuestManager.Instance.GuestsFinished += OnGuestsFinished;
    }

    private void OnDestroy()
    {
        if (GuestManager.Instance != null) GuestManager.Instance.GuestsFinished -= OnGuestsFinished;
        if (Instance == this) Instance = null;
    }

    private void OnGuestsFinished(GuestSimulation guests)
    {
        WaveReward reward = WaveRewards.Create(settings, guests);
        pending.Add(reward);
        Save();
        RewardAdded?.Invoke(reward);
    }

    // Pays the reward's coins, reputation and the VIPs' energy tip. False when it was not waiting, so a double tap pays once.
    public bool Claim(WaveReward reward)
    {
        if (reward == null || !pending.Remove(reward)) return false;

        ResourceManager resources = ResourceManager.Instance;
        if (reward.coins > 0) resources.Add(ResourceType.Money, reward.coins);
        if (reward.reputation > 0) resources.Add(ResourceType.Reputation, reward.reputation);
        // Earned energy is never cut by a cap, like the starter gift. The wave's and the VIPs' tip are paid apart.
        if (reward.energy > 0) resources.Add(ResourceType.Energy, reward.energy, true);
        if (reward.vipTipEnergy > 0) resources.Add(ResourceType.Energy, reward.vipTipEnergy, true);

        Save();
        RewardClaimed?.Invoke(reward);
        return true;
    }

    private void Load()
    {
        string path = File.Exists(SavePath) ? SavePath : (File.Exists(TempSavePath) ? TempSavePath : null);
        if (path == null) return;

        try
        {
            RewardSaveData data = JsonUtility.FromJson<RewardSaveData>(File.ReadAllText(path));
            if (data?.pending == null) return;
            foreach (WaveReward reward in data.pending)
            {
                if (reward == null) continue;
                reward.needs ??= new List<NeedSatisfaction>();
                pending.Add(reward);
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[RewardManager] Save file is corrupt, starting without unclaimed rewards: {e.Message}");
        }
    }

    private void Save()
    {
        var data = new RewardSaveData();
        data.pending.AddRange(pending);

        try
        {
            // Written next to the old file first, so an interrupted save keeps a whole one.
            File.WriteAllText(TempSavePath, JsonUtility.ToJson(data));
            if (File.Exists(SavePath)) File.Delete(SavePath);
            File.Move(TempSavePath, SavePath);
        }
        catch (Exception e)
        {
            Debug.LogError($"[RewardManager] Failed to save rewards: {e.Message}");
        }
    }

    [ContextMenu("Debug/Delete Save File")]
    private void DebugDeleteSave()
    {
        if (File.Exists(SavePath)) File.Delete(SavePath);
        if (File.Exists(TempSavePath)) File.Delete(TempSavePath);
        Debug.Log($"[RewardManager] Deleted save at {SavePath}.");
    }
}