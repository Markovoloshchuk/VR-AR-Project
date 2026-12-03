
using UnityEngine;

public class ToggleInfoPanel : MonoBehaviour
{
    [SerializeField]
    private GameObject infoPanel;

    public void TogglePanel()
    {
        if (infoPanel == null)
        {
            Debug.LogWarning("Information panel is not assigned!", this);
            return;
        }

        infoPanel.SetActive(!infoPanel.activeSelf);
    }
}
