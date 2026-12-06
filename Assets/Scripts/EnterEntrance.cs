using UnityEngine;

public class EnterEntrance : MonoBehaviour
{
    [SerializeField] private LocksManager lockManager;
    [SerializeField] bool nextFloor;

    [SerializeField] GameObject enemy;

    void Update()
    {
        
        bool unlocked = lockManager.CheckLocks();
        if (unlocked)
        {
            //Debug.Log("Unlocked");
            enemy.SetActive(true);
        }
    }
    private void OnTriggerEnter2D(Collider2D other)
    {
            // Go to next floor
            Debug.Log("On door");
        if (other.gameObject.CompareTag("Player"))
        {
            if (lockManager != null)
            {
                bool allLocksUnlocked = lockManager.CheckLocks();
                //Debug.Log("Locks checked: " + allLocksUnlocked);
                if (allLocksUnlocked)
                {
                    SceneController.Instance.getNextFloor();
                }
            }

            else if (nextFloor)
            {
                SceneController.Instance.getNextFloor();
            }

        }
    }
}
