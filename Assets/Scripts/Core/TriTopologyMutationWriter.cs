namespace TriVoxel.Runtime
{
    public static class TriTopologyMutationWriter
    {
        public static void SetAnchored(TriangleCell cell, bool anchored)
        {
            if (cell == null)
                return;

            cell.anchored = anchored;
        }

        public static void SetAlive(TriangleCell cell, bool alive)
        {
            if (cell == null)
                return;

            cell.alive = alive;
        }

        public static void SetEdgeStrength(EdgeConnection edge, float strength)
        {
            if (edge == null)
                return;

            edge.strength = strength;
        }

        public static void BreakEdge(EdgeConnection edge)
        {
            if (edge == null)
                return;

            edge.strength = 0f;
            edge.broken = true;
        }
    }
}
