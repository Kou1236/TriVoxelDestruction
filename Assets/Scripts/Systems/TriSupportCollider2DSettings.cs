namespace TriVoxel.Runtime
{
    public struct TriSupportCollider2DSettings
    {
        public bool generatePlayerSupportCollider;
        public bool supportCompactionEnableFullRebuild;
        public float supportCompactionRebuildCooldown;
        public int supportDirtyProcessBudgetPerRebuild;
        public bool isolateSupportLayerForPlayerOnly;
        public string playerLayerName;
        public string supportLayerName;
        public bool supportAlsoCollideWithSupport;
        public bool supportAlsoCollideWithProjectile;
        public string projectileLayerName;
        public int supportCompactionCollapsedThreshold;
        public int playerLayerFallback;
        public int supportLayerFallback;
        public int projectileLayerFallback;
    }
}