using System;
using UnityEngine;
using UnityEngine.UI;

public class ItemActionPanel : MonoBehaviour
{
    [SerializeField] private GameObject buttonPrefab;

    public void AddButton(string name, Action onCLickAction)
    {
        GameObject button = Instantiate(buttonPrefab, transform);
        button.GetComponent<Button>().onClick.AddListener(() => onCLickAction());
        button.GetComponent<Button>().onClick.AddListener(() =>
        {
        Debug.Log($"Action button clicked: {name}");
        onCLickAction?.Invoke();
        });
        button.GetComponentInChildren<TMPro.TMP_Text>().text = name;
    }

    internal void Toggle(bool val)
    {
        if (val == true)
        {
            RemoveOldButtons();
        }
        gameObject.SetActive(val);
        
    }

    private void RemoveOldButtons()
    {
       foreach (Transform transformChildObjects in transform)
        {
            Destroy(transformChildObjects.gameObject);
        }
    }
}
