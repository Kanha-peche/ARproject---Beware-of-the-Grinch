using UnityEngine;
using UnityEngine.UI;

public class WireMiniGameUI : MonoBehaviour
{
    [System.Serializable]
    public class WirePair
    {
        public string colorName;
        public Button leftButton;
        public Button rightButton;
        public RectTransform wireImage;
        [HideInInspector] public bool isConnected;
    }

    public BombController bombController;
    public WirePair[] pairs;

    private int selectedLeftIndex = -1;
    private int connectedCount = 0;

    void Start()
    {
        for (int i = 0; i < pairs.Length; i++)
        {
            int index = i;

            if (pairs[i].wireImage != null)
            {
                pairs[i].wireImage.gameObject.SetActive(false);

                // Prevent wires from blocking clicks on other sockets
                Image img = pairs[i].wireImage.GetComponent<Image>();
                if (img != null) img.raycastTarget = false;
            }

            if (pairs[i].leftButton != null)
                pairs[i].leftButton.onClick.AddListener(() => SelectLeft(index));

            if (pairs[i].rightButton != null)
                pairs[i].rightButton.onClick.AddListener(() => SelectRight(index));
        }
    }

    public void SelectLeft(int index)
    {
        if (pairs[index].isConnected) return;

        if (selectedLeftIndex != -1)
            pairs[selectedLeftIndex].leftButton.transform.localScale = Vector3.one;

        selectedLeftIndex = index;
        pairs[index].leftButton.transform.localScale = Vector3.one * 1.2f;
    }

    public void SelectRight(int rightIndex)
    {
        if (selectedLeftIndex == -1 || pairs[rightIndex].isConnected) return;

        if (selectedLeftIndex == rightIndex)
        {
            WirePair p = pairs[rightIndex];
            if (p.wireImage == null)
            {
                Debug.LogWarning($"WireImage missing on pair {rightIndex} ({p.colorName})!");
                return;
            }

            p.isConnected = true;

            // Find exact world centers of both socket buttons
            RectTransform leftRect = p.leftButton.GetComponent<RectTransform>();
            RectTransform rightRect = p.rightButton.GetComponent<RectTransform>();
            Vector3 startWorld = leftRect.TransformPoint(leftRect.rect.center);
            Vector3 endWorld = rightRect.TransformPoint(rightRect.rect.center);

            // Convert into the wire's parent space (safe for both Transform and RectTransform)
            Transform parent = p.wireImage.parent;
            Vector3 startLocal = parent.InverseTransformPoint(startWorld);
            Vector3 endLocal = parent.InverseTransformPoint(endWorld);
            Vector2 direction = new Vector2(endLocal.x - startLocal.x, endLocal.y - startLocal.y);

            p.wireImage.gameObject.SetActive(true);
            p.wireImage.anchorMin = new Vector2(0.5f, 0.5f);
            p.wireImage.anchorMax = new Vector2(0.5f, 0.5f);
            p.wireImage.pivot = new Vector2(0f, 0.5f);
            p.wireImage.position = startWorld;

            float scaleX = Mathf.Abs(p.wireImage.localScale.x);
            if (scaleX < 0.001f) scaleX = 1f;

            float height = p.wireImage.sizeDelta.y > 1f ? p.wireImage.sizeDelta.y : 30f;
            p.wireImage.sizeDelta = new Vector2(direction.magnitude / scaleX, height);

            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            p.wireImage.localRotation = Quaternion.Euler(0f, 0f, angle);

            p.leftButton.transform.localScale = Vector3.one;
            p.leftButton.interactable = false;
            p.rightButton.interactable = false;
            selectedLeftIndex = -1;

            connectedCount++;
            if (connectedCount >= pairs.Length && bombController != null)
            {
                bombController.OnWiresCompleted();
            }
        }
        else
        {
            Debug.Log($"Wrong match: Left[{selectedLeftIndex}] vs Right[{rightIndex}]");
            pairs[selectedLeftIndex].leftButton.transform.localScale = Vector3.one;
            selectedLeftIndex = -1;
        }
    }

    public void ClosePanel()
    {
        gameObject.SetActive(false);
    }
    public void ResetWires()
    {
        selectedLeftIndex = -1;
        connectedCount = 0;

        for (int i = 0; i < pairs.Length; i++)
        {
            pairs[i].isConnected = false;
            if (pairs[i].wireImage != null)
                pairs[i].wireImage.gameObject.SetActive(false);

            if (pairs[i].leftButton != null)
            {
                pairs[i].leftButton.interactable = true;
                pairs[i].leftButton.transform.localScale = Vector3.one;
            }
            if (pairs[i].rightButton != null)
                pairs[i].rightButton.interactable = true;
        }
    }
}