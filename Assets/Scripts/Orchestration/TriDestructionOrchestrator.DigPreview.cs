using UnityEngine;

public partial class TriDestructionOrchestrator
{
    void TryDigCurrentTarget()
    {
        if (currentDigTriangleId < 0)
            return;
        if (!TriDigSelectionService.IsTriangleDiggable(context, currentDigTriangleId))
            return;

        float digDamage = Mathf.Max(0f, clickDamage);
        if (digDamage <= 0f)
            return;

        float scaledDigDamage = digDamage * GetTriangleDigDamageMultiplier(currentDigTriangleId);
        if (scaledDigDamage <= 0f)
            return;

        BeginDamageTouchedBatch();
        ApplyDamageToTriangle(currentDigTriangleId, scaledDigDamage);
        FinalizeFractureStep();
        TriggerDigCameraShake();

        currentDigTriangleId = -1;
        UpdateDigPreview(-1);
    }

    void UpdateDigTargetFromPlayer()
    {
        if (context == null || context.cells == null || context.vertices == null)
            return;

        TryResolveDigReference();
        if (!digReference)
        {
            currentDigTriangleId = -1;
            UpdateDigPreview(-1);
            return;
        }

        Vector3 mouseWorld = GetMouseWorldOnDigPlane(digReference.position);
        Vector2 aimDir2 = new Vector2(mouseWorld.x - digReference.position.x, mouseWorld.y - digReference.position.y);
        bool hasAimDir = aimDir2.sqrMagnitude > 0.000001f;
        if (hasAimDir)
            aimDir2.Normalize();

        int triId = TriDigSelectionService.FindBestDigTriangle(
            context,
            transform,
            digReference.position,
            aimDir2,
            hasAimDir,
            digRange,
            digConeAngle,
            digUseConeSelection,
            out float nearestDistance);
        if (triId < 0 || nearestDistance > Mathf.Max(0.01f, digRange))
        {
            currentDigTriangleId = -1;
            UpdateDigPreview(-1);
            return;
        }

        currentDigTriangleId = triId;
        UpdateDigPreview(currentDigTriangleId);
    }

    void TryResolveDigReference()
    {
        if (digReference)
            return;
        if (!autoFindDigReferenceByTag || string.IsNullOrEmpty(digReferenceTag))
            return;
        if (Time.time < nextDigReferenceSearchAt)
            return;

        nextDigReferenceSearchAt = Time.time + 0.35f;
        GameObject go = GameObject.FindGameObjectWithTag(digReferenceTag);
        if (go)
            digReference = go.transform;
    }

    Vector3 GetMouseWorldOnDigPlane(Vector3 fallback)
    {
        if (!cam)
            return fallback;

        float targetZ = fallback.z;
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        if (Mathf.Abs(ray.direction.z) > 0.0001f)
        {
            float t = (targetZ - ray.origin.z) / ray.direction.z;
            if (t >= 0f)
            {
                Vector3 worldOnPlane = ray.origin + ray.direction * t;
                worldOnPlane.z = targetZ;
                return worldOnPlane;
            }
        }

        float camDist = Mathf.Abs(cam.transform.position.z - targetZ);
        Vector3 fallbackMouse = cam.ScreenToWorldPoint(new Vector3(Input.mousePosition.x, Input.mousePosition.y, camDist));
        fallbackMouse.z = targetZ;
        return fallbackMouse;
    }

    void UpdateDigPreview(int triId)
    {
        if (!showDigPreview || !digPreviewEnabled || triId < 0 || context == null || context.cells == null || context.vertices == null)
        {
            if (digPreviewLine)
                digPreviewLine.enabled = false;
            return;
        }

        EnsureDigPreviewLine();
        if (!digPreviewLine)
            return;

        if (triId >= context.cells.Length)
        {
            digPreviewLine.enabled = false;
            return;
        }

        TriangleCell c = context.cells[triId];
        if (!c.alive)
        {
            digPreviewLine.enabled = false;
            return;
        }

        Vector3 offset = transform.forward * digPreviewDepthOffset;
        Vector3 a = transform.TransformPoint(context.vertices[c.v0]) + offset;
        Vector3 b = transform.TransformPoint(context.vertices[c.v1]) + offset;
        Vector3 d = transform.TransformPoint(context.vertices[c.v2]) + offset;

        digPreviewLine.startWidth = digPreviewLineWidth;
        digPreviewLine.endWidth = digPreviewLineWidth;
        digPreviewLine.startColor = digPreviewColor;
        digPreviewLine.endColor = digPreviewColor;
        digPreviewLine.positionCount = 4;
        digPreviewLine.SetPosition(0, a);
        digPreviewLine.SetPosition(1, b);
        digPreviewLine.SetPosition(2, d);
        digPreviewLine.SetPosition(3, a);
        digPreviewLine.enabled = true;
    }

    void EnsureDigPreviewLine()
    {
        if (digPreviewLine)
            return;

        Transform child = transform.Find("DigPreviewLine");
        GameObject go;
        if (child)
        {
            go = child.gameObject;
        }
        else
        {
            go = new GameObject("DigPreviewLine");
            go.transform.SetParent(transform, false);
        }

        digPreviewLine = go.GetComponent<LineRenderer>();
        if (!digPreviewLine)
            digPreviewLine = go.AddComponent<LineRenderer>();

        Shader shader = Shader.Find("Sprites/Default");
        if (!shader)
            shader = Shader.Find("Unlit/Color");
        if (shader && !digPreviewMaterial)
            digPreviewMaterial = new Material(shader);
        if (digPreviewMaterial)
            digPreviewLine.material = digPreviewMaterial;

        digPreviewLine.useWorldSpace = true;
        digPreviewLine.loop = false;
        digPreviewLine.positionCount = 4;
        digPreviewLine.numCornerVertices = 2;
        digPreviewLine.numCapVertices = 2;
        digPreviewLine.sortingOrder = 5000;
        digPreviewLine.enabled = false;
    }

    void OnDestroy()
    {
        if (digPreviewMaterial)
            Destroy(digPreviewMaterial);
        explosionPreviewOverlay.Dispose();
        DisposeCollapseChunkRuntime();
    }

    public void SetExplosionPreview(Vector3 worldPos, float radius, float totalDamage)
    {
        if (!showExplosionPreview || context == null || context.cells == null || context.vertices == null)
        {
            ClearExplosionPreview();
            return;
        }

        SyncStressSettings();
        explosionPreviewPrediction.BuildPreviewTriangles(
            context,
            transform,
            stressService,
            worldPos,
            Mathf.Max(0.0001f, radius),
            Mathf.Max(0f, totalDamage),
            explosionDamageMultiplier,
            explosionPreviewTriangles);
        explosionPreviewPrediction.FilterOutProtrudingTips(
            context,
            ResolveScaledThreshold(tipCleanupMinCenterY),
            1,
            explosionPreviewTriangles);

        if (explosionPreviewTriangles.Count == 0)
        {
            ClearExplosionPreview();
            return;
        }

        explosionPreviewOverlay.Show(
            transform,
            context,
            explosionPreviewTriangles,
            explosionPreviewDepthOffset,
            explosionPreviewColor);
    }

    public void ClearExplosionPreview()
    {
        explosionPreviewOverlay.Clear();
    }
}
