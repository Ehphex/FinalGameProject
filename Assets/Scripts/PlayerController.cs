using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    [SerializeField] GameObject spawnPoint;
    public float movementSpeed = 5f;

    public bool canMove = true;

    private Rigidbody2D rb; 


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Awake()
    {
        rb = GetComponent<Rigidbody2D>(); // Get the Rigidbody2D component attached to the player
    }  

    // Update is called once per frame
    void FixedUpdate()
    {
        // Get input from the player for horizontal and vertical movement 
        float moveX = Input.GetAxis("Horizontal");
        float moveY = Input.GetAxis("Vertical");
        float sprintMultiplier = Input.GetKey(KeyCode.LeftShift) ? 2f : 1f; // Sprint multiplier when Left Shift is held down

        Vector2 moveInput = new Vector2(moveX, moveY);
        moveInput.Normalize();
        Vector2 moveVelocity = moveInput * movementSpeed * Time.fixedDeltaTime * sprintMultiplier;
        rb.linearVelocity = moveVelocity;

        // Flip the player left or right based on horizontal arrow/key input.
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
            transform.position = spawnPoint.transform.position;
            if (other.gameObject.CompareTag("Arrow"))
            {
                 Destroy(other.gameObject);
            }
             // Move the player to the spawn point
        }
    }

}
