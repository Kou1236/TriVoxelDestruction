using UnityEngine;
using TriVoxel.Runtime.Application.Presentation;

namespace TriVoxel.Runtime
{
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
            if (!showDigPreview)
            {
                digPreviewPresenter.Clear();
                return;
            }

            digPreviewPresenter.Show(
                transform,
                context,
                triId,
                digPreviewLineWidth,
                digPreviewColor,
                digPreviewDepthOffset);
        }

        void OnDestroy()
        {
            digPreviewPresenter.Dispose();
            explosionPreviewPresenter.Dispose();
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
            explosionPreviewPresenter.Show(
                transform,
                context,
                stressService,
                worldPos,
                radius,
                totalDamage,
                explosionDamageMultiplier,
                disableConnectivityCollapseResolve,
                ResolveScaledThreshold(tipCleanupMinCenterY),
                explosionPreviewDepthOffset,
                explosionPreviewColor);
        }

        public void ClearExplosionPreview()
        {
            explosionPreviewPresenter.Clear();
        }
    }
}
