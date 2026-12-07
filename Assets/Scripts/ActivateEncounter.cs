using UnityEngine;

public class ActivateEncounter : MonoBehaviour
{
    [SerializeField] private GameObject encounter;
    [SerializeField] private bool triggerOnce = true;

    private bool hasTriggered;


    private void OnTriggerEnter2D(Collider2D other)
    {
        if (triggerOnce && hasTriggered)
        {
            return;
        }
        
        if (other.CompareTag("Player"))
        {
            if (encounter != null)
            {
                encounter.SetActive(true);
                hasTriggered = true;
            }
        }
    }
}
