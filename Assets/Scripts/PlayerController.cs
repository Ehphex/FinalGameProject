using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Yarn.Unity;

public class PlayerController : MonoBehaviour
{
    [SerializeField] private string spawnObjectName = "PlayerSpawn";

    [SerializeField] private int minDungeonBuildIndex = 11;
    [SerializeField] private int maxDungeonBuildIndex = 18;

    [SerializeField] private ShopCOntroll shopController;
    [SerializeField] private DialogueRunner dialogueRunner;

    [SerializeField] private int hazardDamage = 5;
    [SerializeField] private Version2.Health playerHealth;

    public Animator animator;

    private bool IsShopOpen()
    {
        if (shopController == null || !shopController.isActiveAndEnabled)
        {
            shopController = FindAnyObjectByType<ShopCOntroll>();
        }

        return shopController != null && shopController.isActiveAndEnabled && shopController.IsOpen;
    }

    private bool IsAnyDialogueRunning()
    {
        if (dialogueRunner != null && dialogueRunner.isActiveAndEnabled && dialogueRunner.IsDialogueRunning)
        {
            return true;
        }

        DialogueRunner[] runners = FindObjectsByType<DialogueRunner>();
        for (int i = 0; i < runners.Length; i++)
        {
            if (runners[i] != null && runners[i].isActiveAndEnabled && runners[i].IsDialogueRunning)
            {
                dialogueRunner = runners[i];
                return true;
            }
        }

        return false;
    }

    public bool IsMovementBlockedByUI => IsShopOpen() || IsAnyDialogueRunning();

    private int furthestDungeonBuildIndex;

    public int FurthestDungeonBuildIndex =>
        Mathf.Clamp(furthestDungeonBuildIndex, minDungeonBuildIndex, maxDungeonBuildIndex);

    public float movementSpeed = 5f;

    public bool canMove = true;

    private static PlayerController instance;

    private Rigidbody2D rb;
    private Transform spawnPoint;
    private SpriteRenderer spriteRenderer;


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        furthestDungeonBuildIndex = minDungeonBuildIndex;
        rb = GetComponent<Rigidbody2D>(); // Get the Rigidbody2D component attached to the player
        FindSpawnPoint();
        ResolveUIReferences();
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }
        RecordDungeonProgress(SceneManager.GetActiveScene().buildIndex);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        FindSpawnPoint();
        ResolveUIReferences();
        RecordDungeonProgress(scene.buildIndex);
    }



    private void RecordDungeonProgress(int buildIndex)
    {
       if (buildIndex >= minDungeonBuildIndex && buildIndex <= maxDungeonBuildIndex)
        {
            if (buildIndex > furthestDungeonBuildIndex)
            {
                furthestDungeonBuildIndex = buildIndex;
                Debug.Log($"[PlayerController] Updated furthest dungeon build index to {furthestDungeonBuildIndex}");
            }
        }
    }

    private void ResolveUIReferences()
    {
        if (playerHealth == null)
        {
            playerHealth = GetComponent<Version2.Health>();
            if (playerHealth == null)
            {
                playerHealth = FindAnyObjectByType<Version2.Health>();
            }
        }

        if (shopController == null)
        {
            shopController = FindAnyObjectByType<ShopCOntroll>();
        }

        if (dialogueRunner == null)
        {
            dialogueRunner = FindAnyObjectByType<DialogueRunner>();
        }
    }

    private void FindSpawnPoint()
    {
        GameObject spawnObject = GameObject.Find(spawnObjectName);
        if (spawnObject != null)
        {
            spawnPoint = spawnObject.transform;
        }
        else
        {
            spawnPoint = null;
            Debug.LogWarning($"Could not find spawn object '{spawnObjectName}' in scene '{SceneManager.GetActiveScene().name}'.", this);
        }
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        if (!canMove || IsMovementBlockedByUI || rb == null)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return;
        }
        // Get input from the player for horizontal and vertical movement 
        float moveX = Input.GetAxisRaw("Horizontal");
        float moveY = Input.GetAxisRaw("Vertical");
        float sprintMultiplier = Input.GetKey(KeyCode.LeftShift) ? 2f : 1f; // Sprint multiplier when Left Shift is held down

        Vector2 moveInput = new Vector2(moveX, moveY);
        if (moveInput.sqrMagnitude > 1f)
        {
            moveInput.Normalize();
        }
        rb.linearVelocity = moveInput * (movementSpeed * sprintMultiplier);

        animator.SetFloat("Speed",moveInput.magnitude);
    

        // Flip the player's sprite based on the horizontal movement direction
          if (moveX < 0f)
        {
            transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x), transform.localScale.y, transform.localScale.z);
        }
        else if (moveX > 0f)
        {
            transform.localScale = new Vector3(-Mathf.Abs(transform.localScale.x), transform.localScale.y, transform.localScale.z);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Arrow") || other.CompareTag("redtile"))
        {
            Debug.Log("Touched");
            if (playerHealth == null)
            {
                playerHealth = GetComponent<Version2.Health>() ?? FindAnyObjectByType<Version2.Health>();
            }

            if (playerHealth != null)
            {
                playerHealth.Reduce(hazardDamage);
            }
            
            if (spawnPoint != null && rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.position = spawnPoint.position;
                transform.position = spawnPoint.position;
            }

            if (other.gameObject.CompareTag("Arrow"))
            {
                 Destroy(other.gameObject);
            }
             // Move the player to the spawn point
        }
    }

}
