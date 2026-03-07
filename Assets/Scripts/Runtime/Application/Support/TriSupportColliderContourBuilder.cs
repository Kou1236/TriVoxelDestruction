using System.Collections.Generic;
using UnityEngine;

namespace TriVoxel.Runtime.Application.Support
{
    public sealed class TriSupportColliderContourBuilder
    {
        const float PositionQuantize = 1024f;
        const float CollinearEpsilon = 0.00001f;

        struct EdgeKey
        {
            public readonly ulong A;
            public readonly ulong B;

            public EdgeKey(ulong a, ulong b)
            {
                if (a <= b)
                {
                    A = a;
                    B = b;
                }
                else
                {
                    A = b;
                    B = a;
                }
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return ((int)A * 397) ^ (int)(A >> 32) ^ (int)B ^ (int)(B >> 32);
                }
            }

            public override bool Equals(object obj)
            {
                if (!(obj is EdgeKey))
                    return false;

                EdgeKey other = (EdgeKey)obj;
                return A == other.A && B == other.B;
            }
        }

        struct BoundaryEdge
        {
            public ulong StartKey;
            public ulong EndKey;
            public Vector2 Start;
            public Vector2 End;
            public int Count;
        }

        readonly Dictionary<EdgeKey, BoundaryEdge> boundaryMap = new Dictionary<EdgeKey, BoundaryEdge>(4096);
        readonly Dictionary<ulong, List<int>> outgoingByStart = new Dictionary<ulong, List<int>>(4096);
        readonly List<BoundaryEdge> directedEdges = new List<BoundaryEdge>(4096);
        readonly List<List<Vector2>> paths = new List<List<Vector2>>(64);
        readonly List<Vector2> pathBuffer = new List<Vector2>(256);

        public int BuildPaths(PolygonCollider2D polygon, TriangleCell[] cells, TriSupportColliderGeometryCache geometryCache)
        {
            if (!polygon)
                return 0;

            boundaryMap.Clear();
            outgoingByStart.Clear();
            directedEdges.Clear();
            paths.Clear();
            pathBuffer.Clear();

            if (cells == null || geometryCache == null)
            {
                polygon.pathCount = 0;
                return 0;
            }

            for (int i = 0; i < cells.Length; i++)
            {
                TriangleCell cell = cells[i];
                if (cell == null || !cell.alive)
                    continue;
                if (!geometryCache.TryGetTrianglePoints(i, out Vector2 a, out Vector2 b, out Vector2 c))
                    continue;

                EnsureCounterClockwise(ref a, ref b, ref c);
                AccumulateBoundaryEdge(a, b);
                AccumulateBoundaryEdge(b, c);
                AccumulateBoundaryEdge(c, a);
            }

            foreach (KeyValuePair<EdgeKey, BoundaryEdge> entry in boundaryMap)
            {
                if (entry.Value.Count != 1)
                    continue;

                int edgeIndex = directedEdges.Count;
                directedEdges.Add(entry.Value);
                if (!outgoingByStart.TryGetValue(entry.Value.StartKey, out List<int> outgoing))
                {
                    outgoing = new List<int>(2);
                    outgoingByStart.Add(entry.Value.StartKey, outgoing);
                }
                outgoing.Add(edgeIndex);
            }

            if (directedEdges.Count == 0)
            {
                polygon.pathCount = 0;
                return 0;
            }

            bool[] used = new bool[directedEdges.Count];
            for (int i = 0; i < directedEdges.Count; i++)
            {
                if (used[i])
                    continue;
                if (!TryBuildClosedPath(i, used))
                    continue;

                SimplifyCollinear(pathBuffer);
                if (pathBuffer.Count < 3)
                    continue;

                float area = SignedArea(pathBuffer);
                if (Mathf.Abs(area) <= CollinearEpsilon)
                    continue;

                paths.Add(new List<Vector2>(pathBuffer));
            }

            polygon.pathCount = paths.Count;
            for (int i = 0; i < paths.Count; i++)
                polygon.SetPath(i, paths[i]);
            return paths.Count;
        }

        void AccumulateBoundaryEdge(Vector2 start, Vector2 end)
        {
            ulong startKey = QuantizePoint(start);
            ulong endKey = QuantizePoint(end);
            EdgeKey key = new EdgeKey(startKey, endKey);
            if (boundaryMap.TryGetValue(key, out BoundaryEdge existing))
            {
                existing.Count++;
                boundaryMap[key] = existing;
                return;
            }

            boundaryMap[key] = new BoundaryEdge
            {
                StartKey = startKey,
                EndKey = endKey,
                Start = start,
                End = end,
                Count = 1
            };
        }

        bool TryBuildClosedPath(int seedEdgeIndex, bool[] used)
        {
            pathBuffer.Clear();

            BoundaryEdge firstEdge = directedEdges[seedEdgeIndex];
            ulong loopStartKey = firstEdge.StartKey;
            ulong currentKey = loopStartKey;
            int currentEdgeIndex = seedEdgeIndex;
            int safety = directedEdges.Count + 4;

            while (currentEdgeIndex >= 0 && safety-- > 0)
            {
                if (used[currentEdgeIndex])
                    break;

                BoundaryEdge edge = directedEdges[currentEdgeIndex];
                if (pathBuffer.Count == 0)
                    pathBuffer.Add(edge.Start);
                pathBuffer.Add(edge.End);
                used[currentEdgeIndex] = true;
                currentKey = edge.EndKey;

                if (currentKey == loopStartKey)
                {
                    if (pathBuffer.Count > 1 && Approximately(pathBuffer[0], pathBuffer[pathBuffer.Count - 1]))
                        pathBuffer.RemoveAt(pathBuffer.Count - 1);
                    return true;
                }

                currentEdgeIndex = FindNextUnusedOutgoing(currentKey, used);
            }

            pathBuffer.Clear();
            return false;
        }

        int FindNextUnusedOutgoing(ulong startKey, bool[] used)
        {
            if (!outgoingByStart.TryGetValue(startKey, out List<int> outgoing))
                return -1;

            for (int i = 0; i < outgoing.Count; i++)
            {
                int edgeIndex = outgoing[i];
                if (edgeIndex >= 0 && edgeIndex < used.Length && !used[edgeIndex])
                    return edgeIndex;
            }

            return -1;
        }

        static void EnsureCounterClockwise(ref Vector2 a, ref Vector2 b, ref Vector2 c)
        {
            if (SignedArea(a, b, c) >= 0f)
                return;

            Vector2 temp = b;
            b = c;
            c = temp;
        }

        static void SimplifyCollinear(List<Vector2> path)
        {
            if (path == null || path.Count < 3)
                return;

            bool removed;
            do
            {
                removed = false;
                for (int i = 0; i < path.Count && path.Count >= 3; i++)
                {
                    int prev = (i - 1 + path.Count) % path.Count;
                    int next = (i + 1) % path.Count;
                    Vector2 a = path[prev];
                    Vector2 b = path[i];
                    Vector2 c = path[next];
                    Vector2 ab = b - a;
                    Vector2 bc = c - b;
                    float cross = ab.x * bc.y - ab.y * bc.x;
                    if (Mathf.Abs(cross) > CollinearEpsilon)
                        continue;
                    if (Vector2.Dot(ab, bc) < 0f)
                        continue;

                    path.RemoveAt(i);
                    removed = true;
                    break;
                }
            } while (removed);
        }

        static float SignedArea(List<Vector2> path)
        {
            float area = 0f;
            for (int i = 0; i < path.Count; i++)
            {
                Vector2 a = path[i];
                Vector2 b = path[(i + 1) % path.Count];
                area += (a.x * b.y) - (b.x * a.y);
            }

            return area * 0.5f;
        }

        static float SignedArea(Vector2 a, Vector2 b, Vector2 c)
        {
            return (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
        }

        static bool Approximately(Vector2 a, Vector2 b)
        {
            return (a - b).sqrMagnitude <= CollinearEpsilon * CollinearEpsilon;
        }

        static ulong QuantizePoint(Vector2 point)
        {
            int qx = Mathf.RoundToInt(point.x * PositionQuantize);
            int qy = Mathf.RoundToInt(point.y * PositionQuantize);
            return ((ulong)(uint)qx << 32) | (uint)qy;
        }
    }
}
