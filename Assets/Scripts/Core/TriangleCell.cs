using System.Collections.Generic;

namespace TriVoxel.Runtime
{
    public class TriangleCell
    {
        public int id;

        public int v0;
        public int v1;
        public int v2;

        public List<int> neighbors = new List<int>();

        // 新增：这个三角 incident 的边 id 列表
        public List<int> incidentEdges = new List<int>();

        public bool alive = true;
        public bool anchored = false;
        public int materialId = 0;
    }
}