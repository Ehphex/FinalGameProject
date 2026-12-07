using UnityEngine;

using TMPro;
using UnityEngine;
using Version2;

public class GoldUI : MonoBehaviour
{
    [SerializeField] private TMP_Text countText;
    [SerializeField] private Gold gold;

    private void OnEnable()
    {
        if (gold != null)
        {
            gold.OnGoldChange.AddListener(UpdateGoldUI);
            UpdateGoldUI(gold.CurrentGold);
        }
    }

    private void Start()
    {
        if (gold != null)
        {
            UpdateGoldUI(gold.CurrentGold);
        }
    }

    private void OnDisable()
    {
        if (gold != null)
        {
            gold.OnGoldChange.RemoveListener(UpdateGoldUI);
        }
    }

    public void UpdateGoldUI(int current)
    {
        if (countText != null)
        {
            countText.text = current.ToString();
        }
    }
}
