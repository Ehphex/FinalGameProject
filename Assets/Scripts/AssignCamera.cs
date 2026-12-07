using Unity.Cinemachine; // Use "using Cinemachine;" if on Cinemachine 2.x
using UnityEngine;

public class CinemachineFollowPersistentPlayer : MonoBehaviour
{
    [SerializeField] private CinemachineCamera virtualCamera; // Or CinemachineVirtualCamera on 2.x
    [SerializeField] private string playerTag = "Player";

    private void Start()
    {
        if (virtualCamera == null)
        {
            virtualCamera = GetComponent<CinemachineCamera>();
        }

        GameObject playerObj = GameObject.FindWithTag(playerTag);
        if (playerObj != null && virtualCamera != null)
        {
            Vector3 delta = playerObj.transform.position - virtualCamera.transform.position;
            virtualCamera.Follow = playerObj.transform;
            virtualCamera.OnTargetObjectWarped(playerObj.transform, delta);
        }
        else if (playerObj == null)
        {
            Debug.LogWarning($"Could not find GameObject with tag '{playerTag}' for Cinemachine follow.", this);
        }
    }
}