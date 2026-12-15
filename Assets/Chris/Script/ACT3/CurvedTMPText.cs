using UnityEngine;
using TMPro;

[ExecuteAlways]
[RequireComponent(typeof(TMP_Text))]
public class CurvedTMPText : MonoBehaviour
{
    [Tooltip("Positive = arch upward like BOUM !, Negative = curve downward")]
    public float arcHeight = 30f;

    private TMP_Text textComponent;
    private float lastArcHeight;
    private string lastText;
    private bool needsUpdate = true;

    void OnEnable()
    {
        textComponent = GetComponent<TMP_Text>();
        needsUpdate = true;
    }

    void OnValidate()
    {
        needsUpdate = true;
    }

    void OnRectTransformDimensionsChange()
    {
        needsUpdate = true;
    }

    void LateUpdate()
    {
        if (textComponent == null)
            textComponent = GetComponent<TMP_Text>();

        if (!needsUpdate && !textComponent.havePropertiesChanged &&
            Mathf.Approximately(arcHeight, lastArcHeight) &&
            textComponent.text == lastText)
        {
            return;
        }

        ApplyCurve();
        lastArcHeight = arcHeight;
        lastText = textComponent.text;
        needsUpdate = false;
    }

    private void ApplyCurve()
    {
        textComponent.ForceMeshUpdate();
        TMP_TextInfo textInfo = textComponent.textInfo;

        int charCount = textInfo.characterCount;
        if (charCount == 0) return;

        float boundsMinX = textComponent.bounds.min.x;
        float boundsMaxX = textComponent.bounds.max.x;
        float width = boundsMaxX - boundsMinX;
        if (width < 0.001f) return;

        for (int i = 0; i < charCount; i++)
        {
            TMP_CharacterInfo charInfo = textInfo.characterInfo[i];
            if (!charInfo.isVisible) continue;

            int vertexIndex = charInfo.vertexIndex;
            int materialIndex = charInfo.materialReferenceIndex;
            Vector3[] vertices = textInfo.meshInfo[materialIndex].vertices;

            // Center of this character along the baseline
            Vector3 charCenter = new Vector3(
                (vertices[vertexIndex + 0].x + vertices[vertexIndex + 2].x) * 0.5f,
                charInfo.baseLine,
                0f
            );

            // Normalized position across the word from -1 (left) to +1 (right)
            float t = (charCenter.x - boundsMinX) / width;
            float u = (t * 2f) - 1f;

            // Smooth parabolic arch height and tilt angle
            float yOffset = (1f - u * u) * arcHeight;
            float slope = (-4f * u * arcHeight) / width;
            float angle = Mathf.Atan(slope) * Mathf.Rad2Deg;

            Matrix4x4 matrix = Matrix4x4.TRS(
                new Vector3(0f, yOffset, 0f),
                Quaternion.Euler(0f, 0f, angle),
                Vector3.one
            );

            for (int v = 0; v < 4; v++)
            {
                Vector3 pos = vertices[vertexIndex + v] - charCenter;
                vertices[vertexIndex + v] = matrix.MultiplyPoint3x4(pos) + charCenter;
            }
        }

        textComponent.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
    }
}