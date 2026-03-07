namespace TriVoxel.Runtime
{
    public class EdgeConnection
    {
        public int id;

        public int tA;
        public int tB; // 如果是边界边，tB = -1

        public int vA;
        public int vB;

        public float strength;
        public float maxStrength;

        public bool broken;
    }
}