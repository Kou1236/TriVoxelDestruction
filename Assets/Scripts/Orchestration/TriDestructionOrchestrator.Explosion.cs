using UnityEngine;

public partial class TriDestructionOrchestrator
{
    public void ApplyExplosionAtPoint(Vector3 worldPos, float radius, float totalDamage)
    {
        if (context.cells == null) return;
        SyncStressSettings();
        TriggerExplosionCameraShake(radius, totalDamage);

        var cells = context.cells;
        var verts = context.vertices;
        Vector3 localPos = transform.InverseTransformPoint(worldPos);
        Vector2 local2 = new Vector2(localPos.x, localPos.y);
        float safeRadius = Mathf.Max(0.0001f, radius);
        float baseDamage = totalDamage * explosionDamageMultiplier;

        bool explosionHandledByStress = stressService.QueueExplosion(
            cells,
            verts,
            local2,
            safeRadius,
            baseDamage,
            Time.time,
            context.HasIntactEdgeBetween,
            context.triangleSpatialHash2D);

        if (explosionHandledByStress)
        {
            if (stressService.stressDelayPerHop <= 0f)
                ProcessPendingStressHits();

            return;
        }

        if (context.triangleSpatialHash2D != null)
        {
            BeginDamageTouchedBatch();
            context.triangleSpatialHash2D.QueryCircle(local2, safeRadius, explosionCandidateTriangles);
            for (int cId = 0; cId < explosionCandidateTriangles.Count; cId++)
                ApplyFallbackExplosionDamage(explosionCandidateTriangles[cId]);
        }
        else
        {
            BeginDamageTouchedBatch();
            for (int i = 0; i < cells.Length; i++)
                ApplyFallbackExplosionDamage(i);
        }

        FinalizeFractureStep();

        void ApplyFallbackExplosionDamage(int triId)
        {
            if (triId < 0 || triId >= cells.Length)
                return;

            TriangleCell c = cells[triId];
            if (!c.alive)
                return;
            if (!GetTriangleExplosionDestructible(triId))
                return;

            Vector2 a = new Vector2(verts[c.v0].x, verts[c.v0].y);
            Vector2 b = new Vector2(verts[c.v1].x, verts[c.v1].y);
            Vector2 d = new Vector2(verts[c.v2].x, verts[c.v2].y);
            float dist = TriGeometry2DUtil.ExplosionDistanceHybrid(local2, a, b, d);
            if (dist > safeRadius)
                return;

            float damage = baseDamage * (1f - dist / safeRadius);
            float scaledDamage = damage * GetTriangleExplosionDamageMultiplier(triId);
            if (scaledDamage <= 0f)
                return;

            ApplyDamageToTriangle(triId, scaledDamage);
        }
    }

    void TriggerDigCameraShake()
    {
        if (!enableCameraShake)
            return;
        if (digShakeAmplitude <= 0f || digShakeDuration <= 0f)
            return;

        CameraShake2D.ShakeMain(
            digShakeAmplitude,
            digShakeDuration,
            Mathf.Max(1f, cameraShakeFrequency));
    }

    void TriggerExplosionCameraShake(float radius, float totalDamage)
    {
        if (!enableCameraShake)
            return;
        if (explosionShakeDuration <= 0f)
            return;

        float amplitude = explosionShakeBaseAmplitude +
                          Mathf.Max(0f, radius) * explosionShakeRadiusFactor +
                          Mathf.Max(0f, totalDamage) * explosionShakeDamageFactor;
        amplitude = Mathf.Min(amplitude, Mathf.Max(0f, explosionShakeMaxAmplitude));
        if (amplitude <= 0f)
            return;

        CameraShake2D.ShakeMain(
            amplitude,
            explosionShakeDuration,
            Mathf.Max(1f, cameraShakeFrequency));
    }
}
