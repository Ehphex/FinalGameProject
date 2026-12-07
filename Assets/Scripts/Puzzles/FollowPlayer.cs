using UnityEngine;

public class FollowPlayer : MonoBehaviour
{
    [SerializeField] private float speed = 1.5f;
    [SerializeField] private GameObject player;

    public bool isCollected = false;

    private void Update()
    {
        if (!isCollected)
        {
            return;
        }

        if (player == null)
        {
            player = GameObject.FindWithTag("Player");
        }

        if (player == null)
        {
            return;
        }

        transform.position = Vector2.MoveTowards(
            transform.position,
            player.transform.position,
            speed * Time.deltaTime
        );
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            player = other.gameObject;
            isCollected = true;
        }
    }
}