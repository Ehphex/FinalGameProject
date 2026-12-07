using UnityEngine;
using UnityEngine.SceneManagement;

public class EnterEntrance : MonoBehaviour
{
    [SerializeField] private LocksManager lockManager;
    [SerializeField] bool nextFloor;
    [SerializeField] private bool returnToFurthestFloor = false;

    [SerializeField] GameObject enemy;

    void Update()
    {
        if (lockManager != null)
        {
            bool unlocked = lockManager.CheckLocks();
            if (unlocked)
            {
                //Debug.Log("Unlocked");
                enemy.SetActive(true);
            }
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
                    EnterTargetFloor(other);
                }
            }

            else if (nextFloor == true)
            {
                EnterTargetFloor(other);
            }

        }
    }

    private void EnterTargetFloor(Collider2D playerCollider)
    {
        if (returnToFurthestFloor)
        {
            PlayerController playerController = playerCollider.GetComponent<PlayerController>();
            if (playerController == null)
            {
                playerController = FindAnyObjectByType<PlayerController>();
            }

            int targetBuildIndex = playerController != null
                ? playerController.FurthestDungeonBuildIndex
                : 11;

            SceneManager.LoadScene(targetBuildIndex);
            return;
        }

        SceneController.Instance.getNextFloor();
    }
}
