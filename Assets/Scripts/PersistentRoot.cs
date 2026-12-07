using UnityEngine;

public class PersistentSystemsRoot : MonoBehaviour
{
    private static PersistentSystemsRoot instance;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
    }
}
