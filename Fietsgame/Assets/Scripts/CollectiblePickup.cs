using UnityEngine;
using UnityEngine.UI;

public class CollectiblePickup : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            if (Counter.Instance != null)
            {
                Counter.Instance.AddItem();
            }

            string cleanName = gameObject.name.Replace("(Clone)", "").Trim();

            if (PopupManager.Instance != null)
                PopupManager.Instance.ShowCollectible(cleanName, gameObject);

            Destroy(gameObject);
        }
    }
}