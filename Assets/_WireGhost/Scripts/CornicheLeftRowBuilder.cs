using UnityEngine;

public class CornicheLeftRowBuilder : MonoBehaviour
{
    [Header("Row Layout (Left Side = -X)")]
    public Transform rowParent;
    public GameObject buildingPrefabOrCube;
    public int buildingCount = 6;
    public float startZ = -20f;
    public float spacingZ = 22f;
    public float rowX = -20f;
    public float baseY = 12f;
    public Vector2 heightRange = new Vector2(20f, 34f);
    public Vector2 widthDepthRange = new Vector2(10f, 14f);

    [Header("Materials & Billboards")]
    public Material buildingMaterial;
    public Texture2D[] billboardTextures;
    public Renderer[] extraBuildingsIncludingLeftBuilding;
    public Vector3 billboardLocalPos = new Vector3(0.55f, 0.2f, 0f);
    public Vector3 billboardLocalScale = new Vector3(1.2f, 0.45f, 1f);
    public float billboardYaw = 90f;

    [ContextMenu("Build Left Row & Billboards")]
    public void BuildRow()
    {
        if (rowParent == null) rowParent = transform;

        for (int i = 0; i < buildingCount; i++)
        {
            GameObject b = buildingPrefabOrCube != null
                ? Instantiate(buildingPrefabOrCube, rowParent)
                : GameObject.CreatePrimitive(PrimitiveType.Cube);

            b.transform.SetParent(rowParent, false);
            b.name = $"LeftRow_Building_{i:00}";

            float h = Random.Range(heightRange.x, heightRange.y);
            float w = Random.Range(widthDepthRange.x, widthDepthRange.y);
            float d = Random.Range(widthDepthRange.x, widthDepthRange.y);

            b.transform.localPosition = new Vector3(rowX, baseY + (h * 0.5f) - 12f, startZ + (i * spacingZ));
            b.transform.localScale = new Vector3(w, h, d);

            ApplyMaterial(b.GetComponent<Renderer>(), buildingMaterial);
            AttachBillboard(b.transform, i);
        }

        if (extraBuildingsIncludingLeftBuilding != null)
        {
            for (int i = 0; i < extraBuildingsIncludingLeftBuilding.Length; i++)
            {
                Renderer r = extraBuildingsIncludingLeftBuilding[i];
                if (r == null) continue;
                ApplyMaterial(r, buildingMaterial);
                AttachBillboard(r.transform, i);
            }
        }
    }

    private void ApplyMaterial(Renderer r, Material mat)
    {
        if (r != null && mat != null) r.sharedMaterial = mat;
    }

    private void AttachBillboard(Transform target, int index)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Billboard_Quad";
        quad.transform.SetParent(target, false);

        Collider col = quad.GetComponent<Collider>();
        if (col != null) DestroyImmediate(col);

        quad.transform.localPosition = billboardLocalPos;
        quad.transform.localRotation = Quaternion.Euler(0f, billboardYaw, 0f);
        quad.transform.localScale = billboardLocalScale;

        Renderer qr = quad.GetComponent<Renderer>();
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
        Material m = new Material(shader);
        if (billboardTextures != null && billboardTextures.Length > 0)
        {
            m.mainTexture = billboardTextures[index % billboardTextures.Length];
        }
        qr.sharedMaterial = m;
    }
}