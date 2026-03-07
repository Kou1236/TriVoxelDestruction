using UnityEngine;

namespace TriVoxel.Runtime
{
    public static class TriLayerUtil
    {
        public static int ResolveLayerOrFallback(string layerName, int fallbackLayer)
        {
            if (!string.IsNullOrEmpty(layerName))
            {
                int namedLayer = LayerMask.NameToLayer(layerName);
                if (namedLayer >= 0)
                    return namedLayer;
            }

            return Mathf.Clamp(fallbackLayer, 0, 31);
        }

        public static void SetLayerRecursively(Transform root, int layer)
        {
            if (!root)
                return;

            root.gameObject.layer = layer;
            for (int i = 0; i < root.childCount; i++)
                SetLayerRecursively(root.GetChild(i), layer);
        }
    }
}