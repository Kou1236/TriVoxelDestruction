using UnityEngine;

namespace TriVoxel.Runtime.Application.Support
{
    public sealed class TriSupportColliderRuntimeHandles
    {
        const string SupportRootName = "PlayerSupport2D";

        bool collisionMatrixConfigured;
        bool cleanedLegacySupportObjects;

        public Transform SupportRoot { get; private set; }
        public PolygonCollider2D PolygonCollider { get; private set; }
        public CompositeCollider2D CompositeCollider { get; private set; }

        public void ResetCollisionConfiguration()
        {
            collisionMatrixConfigured = false;
        }

        public bool Ensure(Transform owner, TriSupportCollider2DSettings settings)
        {
            if (owner == null)
                return false;
            if (SupportRoot && PolygonCollider)
                return true;

            CleanupLegacySupportObjects(owner);

            Transform child = owner.Find(SupportRootName);
            GameObject go = child ? child.gameObject : new GameObject(SupportRootName);
            if (!child)
                go.transform.SetParent(owner, false);

            for (int i = go.transform.childCount - 1; i >= 0; i--)
                Object.Destroy(go.transform.GetChild(i).gameObject);

            Rigidbody2D rb2D = go.GetComponent<Rigidbody2D>();
            if (!rb2D)
                rb2D = go.AddComponent<Rigidbody2D>();
            rb2D.bodyType = RigidbodyType2D.Static;
            rb2D.simulated = true;

            PolygonCollider = go.GetComponent<PolygonCollider2D>();
            if (!PolygonCollider)
                PolygonCollider = go.AddComponent<PolygonCollider2D>();
            PolygonCollider.usedByComposite = false;
            PolygonCollider.isTrigger = false;
            PolygonCollider.pathCount = 0;

            CompositeCollider = go.GetComponent<CompositeCollider2D>();
            if (!CompositeCollider)
                CompositeCollider = go.AddComponent<CompositeCollider2D>();
            CompositeCollider.generationType = CompositeCollider2D.GenerationType.Manual;
            CompositeCollider.geometryType = CompositeCollider2D.GeometryType.Polygons;
            CompositeCollider.isTrigger = false;

            go.layer = ResolveSupportLayer(settings);
            SupportRoot = go.transform;
            ConfigureLayerCollisions(settings);
            return true;
        }

        public void EnsureCollisionConfiguration(TriSupportCollider2DSettings settings)
        {
            if (!collisionMatrixConfigured)
                ConfigureLayerCollisions(settings);
        }

        public void ConfigureLayerCollisions(TriSupportCollider2DSettings settings)
        {
            if (!settings.isolateSupportLayerForPlayerOnly)
                return;

            int supportLayer = ResolveSupportLayer(settings);
            int playerLayer = TriLayerUtil.ResolveLayerOrFallback(settings.playerLayerName, settings.playerLayerFallback);
            int projectileLayer = TriLayerUtil.ResolveLayerOrFallback(settings.projectileLayerName, settings.projectileLayerFallback);

            if (SupportRoot)
                SupportRoot.gameObject.layer = supportLayer;

            for (int layer = 0; layer < 32; layer++)
            {
                bool allow =
                    layer == playerLayer ||
                    (settings.supportAlsoCollideWithSupport && layer == supportLayer) ||
                    (settings.supportAlsoCollideWithProjectile && layer == projectileLayer);
                Physics2D.IgnoreLayerCollision(supportLayer, layer, !allow);
            }

            collisionMatrixConfigured = true;
        }

        public void SetCompositeRuntimeEnabled(bool enabled)
        {
            if (PolygonCollider)
                PolygonCollider.usedByComposite = false;
            if (CompositeCollider)
                CompositeCollider.enabled = false;
        }

        public void ApplyEnabledStateFromPathCount()
        {
            bool hasPath = PolygonCollider && PolygonCollider.pathCount > 0;
            if (!PolygonCollider)
                return;

            PolygonCollider.enabled = hasPath;
            PolygonCollider.usedByComposite = false;
            if (CompositeCollider)
                CompositeCollider.enabled = false;
        }

        static int ResolveSupportLayer(TriSupportCollider2DSettings settings)
        {
            return TriLayerUtil.ResolveLayerOrFallback(settings.supportLayerName, settings.supportLayerFallback);
        }

        void CleanupLegacySupportObjects(Transform owner)
        {
            if (cleanedLegacySupportObjects)
                return;

            Transform oldMeshSupport = owner.Find("PlayerSupportCollider");
            if (oldMeshSupport)
                Object.Destroy(oldMeshSupport.gameObject);

            Transform oldEdgeSupport = owner.Find("PlayerSupportEdges");
            if (oldEdgeSupport)
                Object.Destroy(oldEdgeSupport.gameObject);

            cleanedLegacySupportObjects = true;
        }
    }
}
