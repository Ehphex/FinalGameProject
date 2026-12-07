using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneSpawnMover : MonoBehaviour
{
    [SerializeField] private Transform playerTransform;
    [SerializeField] private string spawnObjectName = "PlayerSpawn";

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive || playerTransform == null)
        {
            return;
        }

        GameObject spawn = GameObject.Find(spawnObjectName);
        if (spawn != null)
        {
            playerTransform.position = spawn.transform.position;

            Rigidbody2D rb = playerTransform.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
            }
        }

        else
        {
            Debug.LogWarning($"No spawn object named '{spawnObjectName}' found in scene '{scene.name}'.", this);
        }
    }
}