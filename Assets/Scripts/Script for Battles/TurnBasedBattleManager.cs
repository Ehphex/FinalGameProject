using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Inventory.Model;

public class TurnBasedBattleManager : MonoBehaviour
{
    [Header("Equipment")]
    [SerializeField] private AgentWeapon playerWeapon;

    [Header("Combatants")]
    [SerializeField] private AttackScript player;
    [SerializeField] private AttackScript enemy;

    [Header("Buttons")]
    [SerializeField] private Button meleeButton;
    [SerializeField] private Button rangeButton;
    [SerializeField] private Button guardButton;

    [Header("Rewards")]
    [SerializeField] private int killGoldReward = 100;
    [SerializeField] private int captureGoldReward = 50;
    [SerializeField] private int bossGoldBonus = 25;

    [SerializeField] private int[] bossSceneBuildIndices;

    [Header("Battle UI")]
    [SerializeField] private Text battleText;
    [SerializeField] private float enemyTurnDelay = 1.2f;
    [SerializeField] private float defeatMessageDelay = 1.0f;

    private bool playerTurn = true;

    private void Start()
    {
        if (player != null && enemy != null)
        {
            player.SetTarget(enemy);
            enemy.SetTarget(player);
        }

        if (player != null)
        {
            if (playerWeapon == null)
            {
                playerWeapon = FindAnyObjectByType<AgentWeapon>();
            }

            SyncWeaponBonus();

            if (playerWeapon != null && playerWeapon.OnWeaponChanged != null)
            {
                playerWeapon.OnWeaponChanged.AddListener(HandleWeaponChanged);
            }
        }

        if (meleeButton != null)
        {
            meleeButton.onClick.AddListener(PlayerMeleeAttack);
        }

        if (rangeButton != null)
        {
            rangeButton.onClick.AddListener(PlayerRangeAttack);
        }

        if (guardButton != null)
        {
            guardButton.onClick.AddListener(PlayerGuard);
        }

        RefreshButtons();
        if (battleText != null)
        {
            battleText.text = "Your turn";
        }
    }

    private void HandleWeaponChanged(Equiippa arg0)
    {
        SyncWeaponBonus();
    }

    private void SyncWeaponBonus()
    {
        if (player == null)
        {
            return;
        }

        int strength = playerWeapon != null ? playerWeapon.WeaponStrength : 0;
        player.SetBonusDamage(strength);
    }

    private void OnDestroy()
    {
        if (playerWeapon != null && playerWeapon.OnWeaponChanged != null)
        {
            playerWeapon.OnWeaponChanged.RemoveListener(HandleWeaponChanged);
        }
    }

    public void PlayerMeleeAttack()
    {
        if (!playerTurn || player == null || enemy == null)
        {
            return;
        }

        if (!player.CanAct() || !enemy.IsAlive)
        {
            return;
        }

        player.UseMeleeAttack();
        FinishPlayerTurn();
    }

    public void PlayerRangeAttack()
    {
        if (!playerTurn || player == null || enemy == null)
        {
            return;
        }

        if (!player.CanAct() || !enemy.IsAlive)
        {
            return;
        }

        player.UseRangedAttack();
        FinishPlayerTurn();
    }

    public void PlayerGuard()
    {
        if (!playerTurn || player == null || enemy == null)
        {
            return;
        }

        if (!player.CanAct() || !enemy.IsAlive)
        {
            return;
        }

        player.Guard();
        FinishPlayerTurn();
    }

    private void FinishPlayerTurn()
    {
        Scene currentScene = gameObject.scene;

        if (enemy != null && !enemy.IsAlive)
        {
            int goldEarned = 0;
            bool isBossScene = IsBossEncounterScene(currentScene);
            
            if (enemy.WasKilled)
            {
                goldEarned = killGoldReward;
            }
            else if (enemy.WasCaptured)
            {
                goldEarned = captureGoldReward;
            }

            if (goldEarned > 0 && isBossScene)
            {
                goldEarned += bossGoldBonus;
            }

            if (battleText != null)
            {
                if (enemy.WasKilled)
                {
                    battleText.text = $"Enemy was killed! +{goldEarned} Gold";
                }
                else if (enemy.WasCaptured)
                {
                    battleText.text = $"Enemy was captured! +{goldEarned} Gold";
                }
                else
                {
                    battleText.text = "Victory!";
                }
            }

            AwardVictoryGold(goldEarned);
            RestorePlayerStamina();
            
            playerTurn = false;
            RefreshButtons();

            if (SceneManager.sceneCount > 1 && currentScene.isLoaded)
            {
                SceneManager.UnloadSceneAsync(currentScene);
            }

            else
            {
                int fallbackFloor = player != null ? player.GetComponent<PlayerController>()?.FurthestDungeonBuildIndex ?? 11 : 11;
                if (fallbackFloor <= 0)
                {
                    PlayerController pc = FindAnyObjectByType<PlayerController>();
                    fallbackFloor = pc != null ? pc.FurthestDungeonBuildIndex : 11;
                }
                SceneManager.LoadScene(fallbackFloor);
            }
            return;
        }

        playerTurn = false;
        RefreshButtons();
        StartCoroutine(EnemyTurnRoutine());
    }

    private bool IsBossEncounterScene(Scene encounterScene)
    {
        if (!encounterScene.IsValid() || bossSceneBuildIndices == null || bossSceneBuildIndices.Length == 0)
        {
            return false;
        }
  
        for (int i = 0; i < bossSceneBuildIndices.Length; i++)
        {
            if (encounterScene.buildIndex == bossSceneBuildIndices[i])
            {
                return true;
            }
        }

        return false;
    }

    private void AwardVictoryGold(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        Version2.Gold playerGold = FindAnyObjectByType<Version2.Gold>();
        if (playerGold != null)
        {
            playerGold.AddGold(amount);
        }
        else
        {
            Debug.LogWarning("[TurnBasedBattleManager] Could not find Version2.Gold to award victory gold.", this);
        }
    }

    private IEnumerator EnemyTurnRoutine()
    {
        int currentBuild = SceneManager.GetActiveScene().buildIndex;
        Scene currentScene = gameObject.scene;

        if (battleText != null)
        {
            battleText.text = "Enemy turn";
        }

        yield return new WaitForSeconds(enemyTurnDelay);

        if (player == null || enemy == null || !player.IsAlive)
        {
            yield return StartCoroutine(HandlePlayerDefeated(currentScene, currentBuild));
            yield break;
        }

        int move = Random.Range(0, 3);

        if (move == 0)
        {
            enemy.UseMeleeAttack();
        }
        else if (move == 1)
        {
            enemy.UseRangedAttack();
        }
        else
        {
            enemy.Guard();
        }

        if (!player.IsAlive)
        {
            playerTurn = false;
            RefreshButtons();
            yield return StartCoroutine(HandlePlayerDefeated(currentScene, currentBuild));
            yield break;
        }

        playerTurn = true;
        if (battleText != null)
        {
            battleText.text = "Your turn";
        }
        RefreshButtons();
    }

    private IEnumerator HandlePlayerDefeated(Scene currentScene, int currentBuild)
    {
        bool killed = player != null && player.WasKilled;
        bool captured = player != null && player.WasCaptured;

        if (killed)
        {
            if (battleText != null)
            {
                battleText.text = "You were killed!";
            }

            yield return new WaitForSeconds(defeatMessageDelay);
            RestorePlayerHealthAndStaminaOnRespawn();
            SceneManager.LoadScene("Entrance");
        }
        else if (captured)
        {
            if (battleText != null)
            {
                battleText.text = "You were captured!";
            }

            yield return new WaitForSeconds(defeatMessageDelay);
            RestorePlayerHealthAndStaminaOnRespawn();
            SceneManager.LoadScene(currentBuild);
        }
        else
        {
            if (battleText != null)
            {
                battleText.text = "Defeat";
            }

            yield return new WaitForSeconds(defeatMessageDelay);
            RestorePlayerHealthAndStaminaOnRespawn();
            SceneManager.LoadScene("Entrance");
        }
    }

    private void RestorePlayerStamina()
    {
        Version2.Stamina playerStamina = FindAnyObjectByType<Version2.Stamina>();
        if (playerStamina != null)
        {
            playerStamina.RestoreFullStamina();
        }
    }

    private void RestorePlayerHealthAndStaminaOnRespawn()
    {
        Version2.Health playerHealth = FindAnyObjectByType<Version2.Health>();
        if (playerHealth != null)
        {
            playerHealth.RestoreFullHealth();
        }

        RestorePlayerStamina();
    }

    private void RefreshButtons()
    {
        bool canUseButtons = playerTurn && player != null && enemy != null && player.IsAlive && enemy.IsAlive;

        if (meleeButton != null)
        {
            meleeButton.interactable = canUseButtons;
        }

        if (rangeButton != null)
        {
            rangeButton.interactable = canUseButtons;
        }

        if (guardButton != null)
        {
            guardButton.interactable = canUseButtons;
        }
    }
}
