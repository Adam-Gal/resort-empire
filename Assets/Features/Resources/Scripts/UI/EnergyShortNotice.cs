using ResortEmpire.Presentation;
using UnityEngine;

// Tells the player they are short on energy and how to earn it, whenever an action asks for more than they have.
// One for the whole scene, every energy action goes through ResourceManager.CheckEnergy.
public class EnergyShortNotice : MonoBehaviour
{
    [SerializeField] private NoticeStack notices;

    //{0} energy needed, {1} energy owned
    [SerializeField] private string message = "Málo energie ({1}/{0}). Získaš ju za dokončené vlny.";

    private void Start()
    {
        if (ResourceManager.Instance != null) ResourceManager.Instance.EnergyShort += OnEnergyShort;
    }

    private void OnDestroy()
    {
        if (ResourceManager.Instance != null) ResourceManager.Instance.EnergyShort -= OnEnergyShort;
    }

    private void OnEnergyShort(long needed, long owned)
    {
        if (notices != null) notices.Show(string.Format(message, needed, owned), NoticeLevel.Warning);
    }
}
