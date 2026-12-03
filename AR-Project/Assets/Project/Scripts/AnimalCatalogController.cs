using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class AnimalCatalogController : MonoBehaviour
{
    [Serializable]
    private class CatalogEntry
    {
        public string displayName;
        public GameObject prefab;
    }

    [Header("AR Controllers")]
    [SerializeField] private AnimalPlacementController placementController;
    [SerializeField] private ARPlacementGuideController placementGuide;

    [Header("Catalog UI")]
    [SerializeField] private GameObject catalogPanel;
    [SerializeField] private Transform catalogContent;
    [SerializeField] private Button catalogItemButtonPrefab;

    [Header("Main Screen Buttons")]
    [SerializeField] private Button openCatalogButton;
    [SerializeField] private Button closeCatalogButton;
    [SerializeField] private Button placeObjectButton;

    [Header("Selected Object UI")]
    [SerializeField] private TMP_Text selectedObjectText;

    [Header("Catalog Entries")]
    [SerializeField] private CatalogEntry[] catalogEntries = new CatalogEntry[8];

    private GameObject selectedPrefab;
    private string selectedObjectName;

    private void Awake()
    {
        if (placementController == null)
            placementController = FindFirstObjectByType<AnimalPlacementController>();

        if (placementGuide == null)
            placementGuide = FindFirstObjectByType<ARPlacementGuideController>();

        if (catalogPanel != null)
            catalogPanel.SetActive(false);
    }

    private void OnEnable()
    {
        if (openCatalogButton != null)
        {
            openCatalogButton.onClick.RemoveListener(OpenCatalog);
            openCatalogButton.onClick.AddListener(OpenCatalog);
        }

        if (closeCatalogButton != null)
        {
            closeCatalogButton.onClick.RemoveListener(CloseCatalog);
            closeCatalogButton.onClick.AddListener(CloseCatalog);
        }

        if (placeObjectButton != null)
        {
            placeObjectButton.onClick.RemoveListener(PlaceSelectedObject);
            placeObjectButton.onClick.AddListener(PlaceSelectedObject);
        }
    }

    private void Start()
    {
        BuildCatalog();

        // The user must choose a model from the catalog first.
        selectedPrefab = null;
        selectedObjectName = null;

        if (placementController != null)
            placementController.SetAnimalPrefab(null);

        UpdateSelectedObjectLabel();
        UpdatePlaceButtonState();
    }

    private void Update()
    {
        UpdatePlaceButtonState();
    }

    private void OnDisable()
    {
        if (openCatalogButton != null)
            openCatalogButton.onClick.RemoveListener(OpenCatalog);

        if (closeCatalogButton != null)
            closeCatalogButton.onClick.RemoveListener(CloseCatalog);

        if (placeObjectButton != null)
            placeObjectButton.onClick.RemoveListener(PlaceSelectedObject);
    }

    // --------------------------------------------------
    // BUILD CATALOG
    // --------------------------------------------------

    private void BuildCatalog()
    {
        if (catalogContent == null || catalogItemButtonPrefab == null)
        {
            Debug.LogError(
                "Catalog Content or Catalog Item Button Prefab is missing.",
                this);
            return;
        }

        // Remove cards left from a previous build, if any.
        foreach (Transform child in catalogContent)
            Destroy(child.gameObject);

        if (catalogEntries == null)
            return;

        for (int i = 0; i < catalogEntries.Length; i++)
        {
            CatalogEntry entry = catalogEntries[i];
            if (entry == null)
                continue;

            Button itemButton = Instantiate(
                catalogItemButtonPrefab,
                catalogContent);

            TMP_Text buttonLabel =
                itemButton.GetComponentInChildren<TMP_Text>(true);

            bool hasPrefab = entry.prefab != null;

            if (buttonLabel != null)
            {
                string objectName = string.IsNullOrWhiteSpace(entry.displayName)
                    ? "Об'єкт без назви"
                    : entry.displayName;

                buttonLabel.text = hasPrefab
                    ? objectName
                    : objectName + "\n(модель ще не додана)";
            }

            itemButton.interactable = hasPrefab;

            int entryIndex = i;
            itemButton.onClick.AddListener(
                () => SelectCatalogEntry(entryIndex));
        }
    }

    // --------------------------------------------------
    // SELECT OBJECT
    // --------------------------------------------------

    private void SelectCatalogEntry(int index)
    {
        if (catalogEntries == null ||
            index < 0 ||
            index >= catalogEntries.Length)
        {
            return;
        }

        CatalogEntry entry = catalogEntries[index];
        if (entry == null || entry.prefab == null)
            return;

        selectedPrefab = entry.prefab;
        selectedObjectName = entry.displayName;

        if (placementController != null)
            placementController.SetAnimalPrefab(selectedPrefab);
        else
            Debug.LogError("AnimalPlacementController is missing.", this);

        UpdateSelectedObjectLabel();
        CloseCatalog();

        Debug.Log("Selected catalog object: " + selectedObjectName, this);
    }

    // --------------------------------------------------
    // CATALOG SCREEN
    // --------------------------------------------------

    private void OpenCatalog()
    {
        if (catalogPanel == null)
            return;

        catalogPanel.SetActive(true);
        UpdatePlaceButtonState();
    }

    private void CloseCatalog()
    {
        if (catalogPanel != null)
            catalogPanel.SetActive(false);

        UpdatePlaceButtonState();
    }

    // --------------------------------------------------
    // PLACE SELECTED OBJECT
    // --------------------------------------------------

    private void PlaceSelectedObject()
    {
        if (selectedPrefab == null)
        {
            Debug.LogWarning("Select an object from the catalog first.", this);
            return;
        }

        if (placementController == null)
        {
            Debug.LogError("AnimalPlacementController is missing.", this);
            return;
        }

        if (placementGuide == null || !placementGuide.HasCurrentPlacementPose)
        {
            Debug.LogWarning("Point the reticle at a detected plane first.", this);
            return;
        }

        placementController.PlaceSelectedAnimal();
    }

    private void UpdatePlaceButtonState()
    {
        if (placeObjectButton == null)
            return;

        bool catalogIsClosed = catalogPanel == null || !catalogPanel.activeSelf;
        bool hasValidPlacementPoint =
            placementGuide != null && placementGuide.HasCurrentPlacementPose;

        placeObjectButton.interactable =
            catalogIsClosed &&
            selectedPrefab != null &&
            hasValidPlacementPoint;
    }

    // --------------------------------------------------
    // SELECTED OBJECT LABEL
    // --------------------------------------------------

    private void UpdateSelectedObjectLabel()
    {
        if (selectedObjectText == null)
            return;

        if (selectedPrefab == null)
        {
            selectedObjectText.text = "Об'єкт не вибрано";
            return;
        }

        selectedObjectText.text = "Вибрано: " + selectedObjectName;
    }
}
 