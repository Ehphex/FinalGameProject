using System;
using UnityEngine;
using Yarn.Unity;

public class TalktoNPC : MonoBehaviour
{
    [SerializeField] GameObject marker;

    [SerializeField] GameObject npc;
    
    [SerializeField] private DialogueRunner dialogueRunner;

    [SerializeField] private ShopCOntroll shopController;
    [SerializeField] private ShopCatalogSO merchantCatalog;

    [SerializeField] private string nodeFloors11To12;
    
    [SerializeField] private string nodeFloors13To14;
    
    [SerializeField] private string nodeFloors15To16;
    
    [SerializeField] private string nodeFloors17To18;
    private PlayerController playerController;
    private bool canTalk = false;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (shopController == null)
        {
            shopController = FindAnyObjectByType<ShopCOntroll>();
        }

        if (dialogueRunner == null)
        {
            dialogueRunner = FindAnyObjectByType<DialogueRunner>();
        }

        playerController = FindAnyObjectByType<PlayerController>();
    }

    // Update is called once per frame
    void Update()
    {
        if (!canTalk || npc == null)
        {
            return;
        }

        if ((shopController != null && shopController.IsOpen) ||
            (dialogueRunner != null && dialogueRunner.IsDialogueRunning))
        {
            return;
        }

        string myTag = npc.tag;

        if(myTag == "merchant" && Input.GetKeyDown(KeyCode.M))
        {
            ShopCOntroll activeShop = GetActiveShopController();
            Debug.Log($"[TalktoNPC] M pressed | canTalk={canTalk} | shop={activeShop != null} | isOpen={activeShop?.IsOpen}");
            if (activeShop != null && !activeShop.IsOpen)
            {
                activeShop.OpenShop(merchantCatalog);
            }
            return;
        }

        if ((Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKey(KeyCode.Return) ) && canTalk)
        {
            DialogueRunner activeRunner = GetActiveDialogueRunner();
            Debug.Log($"[TalktoNPC] Enter pressed | tag={myTag} | runner={activeRunner != null} | running={activeRunner?.IsDialogueRunning}");
            string baseNode = GetDefaultNodeForTag(myTag);
            if (string.IsNullOrEmpty(baseNode))
            {
                return;
            }

            int furthestFloor = GetPlayerFurthestFloor();
            string targetNode = GetDialogueNodeForFloor(baseNode, furthestFloor);
            
            if (dialogueRunner != null)
            {
                bool hasTargetNode = dialogueRunner.Dialogue != null &&
                                     dialogueRunner.Dialogue.NodeExists(targetNode);
                // Fall back to baseNode if the tier-specific node is not in the Yarn project
                if (hasTargetNode)
                {
                    Debug.Log($"Starting dialogue node '{targetNode}' (furthest floor: {furthestFloor})");
                    dialogueRunner.StartDialogue(targetNode);
                }
                else
                {
                    Debug.Log($"[TalktoNPC] Node '{targetNode}' not found; using '{baseNode}'.");
                    dialogueRunner.StartDialogue(baseNode);
                }
            }
        }
    }

    private DialogueRunner GetActiveDialogueRunner()
    {
        if (dialogueRunner == null || !dialogueRunner.isActiveAndEnabled)
        {
            dialogueRunner = FindAnyObjectByType<DialogueRunner>();
        }
        return dialogueRunner;
    }

    private ShopCOntroll GetActiveShopController()
    {
        if (shopController == null || !shopController.isActiveAndEnabled)
        {
            shopController = FindAnyObjectByType<ShopCOntroll>();
        }
        return shopController;
    }

    private int GetPlayerFurthestFloor()
    {
        if (playerController == null)
        {
            playerController = FindAnyObjectByType<PlayerController>();
        }

        return playerController != null ? playerController.FurthestDungeonBuildIndex : 11;
    }

    private string GetDefaultNodeForTag(string myTag)
    {
        switch (myTag)
        {
            case "merchant":
                return "TalkToMerchant";
            case "tutorial":
                return "Tutorial";
            case "door":
                return "NewDoor";
            case "guard1":
                return "guard1";
            case "guard2":
                return "guard2";
            case "guard3":
                return "guard3";
            default:
                return string.Empty;
        }
    }

    private string GetDialogueNodeForFloor(string baseNode, int furthestFloor)
    {
        if (furthestFloor >= 17)
        {
            return !string.IsNullOrWhiteSpace(nodeFloors17To18)
                ? nodeFloors17To18
                : $"{baseNode}_17_18";
        }

        if (furthestFloor >= 15)
        {
            return !string.IsNullOrWhiteSpace(nodeFloors15To16)
                ? nodeFloors15To16
                : $"{baseNode}_15_16";
        }

        if (furthestFloor >= 13)
        {
            return !string.IsNullOrWhiteSpace(nodeFloors13To14)
                ? nodeFloors13To14
                : $"{baseNode}_13_14";
        }

        return !string.IsNullOrWhiteSpace(nodeFloors11To12)
            ? nodeFloors11To12
            : baseNode;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            Debug.Log("Player talkable area!");
            if (marker != null)
            {
                marker.SetActive(true);
            }
            canTalk = true;

        }

    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            if (marker != null)
            {
                marker.SetActive(true);
            }
            canTalk = false;
            if (npc != null && npc.CompareTag("merchant") && shopController != null && shopController.IsOpen)
            {
                shopController.CloseShop();
            }
        }
    }
}
