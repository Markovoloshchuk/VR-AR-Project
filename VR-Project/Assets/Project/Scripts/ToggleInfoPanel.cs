
using UnityEngine;

public class ToggleInfoPanel : MonoBehaviour
{
    [SerializeField]
    private GameObject infoPanel;

    private void Awake()
    {
        if (infoPanel == null)
        {
            Debug.LogWarning("Information panel is not assigned!", this);
            return;
        }

        infoPanel.SetActive(false);
    }

    public void ShowPanel()
    {
        if (infoPanel != null)
        {
            infoPanel.SetActive(true);
        }
    }

    public void HidePanel()
    {
        if (infoPanel != null)
        {
            infoPanel.SetActive(false);
        }
    }

    public void TogglePanel()
    {
        if (infoPanel != null)
        {
            infoPanel.SetActive(!infoPanel.activeSelf);
        }
    }
}
