using System;
using System.Collections.Generic;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Experimental.Volume3D
{
    public static class TriTetraSurfaceExtractionService
    {
        struct FaceKey : IEquatable<FaceKey>
        {
            public readonly int a;
            public readonly int b;
            public readonly int c;

            public FaceKey(int i0, int i1, int i2)
            {
                if (i0 > i1)
                    Swap(ref i0, ref i1);
                if (i1 > i2)
                    Swap(ref i1, ref i2);
                if (i0 > i1)
                    Swap(ref i0, ref i1);

                a = i0;
                b = i1;
                c = i2;
            }

            public bool Equals(FaceKey other)
            {
                return a == other.a && b == other.b && c == other.c;
            }

            public override bool Equals(object obj)
            {
                return obj is FaceKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = a * 73856093;
                    h ^= b * 19349663;
                    h ^= c * 83492791;
                    return h;
                }
            }

            static void Swap(ref int x, ref int y)
            {
                int t = x;
                x = y;
                y = t;
            }
        }

        struct FaceEntry
        {
            public int a;
            public int b;
            public int c;
            public int count;
        }

        public static bool TryBuildBoundarySurface(
            Vector3[] tetraVertices,
            int[] tetrahedra,
            out Vector3[] surfaceVertices,
            out int[] surfaceTriangles,
            out Vector3[] surfaceNormals,
            out string error)
        {
            surfaceVertices = Array.Empty<Vector3>();
            surfaceTriangles = Array.Empty<int>();
            surfaceNormals = Array.Empty<Vector3>();
            error = null;

            if (tetraVertices == null || tetraVertices.Length < 4)
            {
                error = "Tetra surface extraction failed: tetraVertices is empty.";
                return false;
            }

            if (tetrahedra == null || tetrahedra.Length < 4 || tetrahedra.Length % 4 != 0)
            {
                error = "Tetra surface extraction failed: tetrahedra is invalid.";
                return false;
            }

            int tetraCount = tetrahedra.Length / 4;
            var faceMap = new Dictionary<FaceKey, FaceEntry>(Mathf.Max(16, tetraCount * 2));

            for (int t = 0; t < tetraCount; t++)
            {
                int baseIdx = t * 4;
                int i0 = tetrahedra[baseIdx + 0];
                int i1 = tetrahedra[baseIdx + 1];
                int i2 = tetrahedra[baseIdx + 2];
                int i3 = tetrahedra[baseIdx + 3];
                if (!IsValidVertexIndex(i0, tetraVertices.Length) ||
                    !IsValidVertexIndex(i1, tetraVertices.Length) ||
                    !IsValidVertexIndex(i2, tetraVertices.Length) ||
                    !IsValidVertexIndex(i3, tetraVertices.Length))
                {
                    continue;
                }

                AddFace(faceMap, tetraVertices, i0, i1, i2, i3);
                AddFace(faceMap, tetraVertices, i0, i3, i1, i2);
                AddFace(faceMap, tetraVertices, i0, i2, i3, i1);
                AddFace(faceMap, tetraVertices, i1, i3, i2, i0);
            }

            var triangles = new List<int>(faceMap.Count * 3);
            var vertices = new List<Vector3>(faceMap.Count);
            var vertexRemap = new Dictionary<int, int>(faceMap.Count);

            foreach (var kv in faceMap)
            {
                FaceEntry face = kv.Value;
                if (face.count != 1)
                    continue;

                triangles.Add(RemapVertex(face.a, tetraVertices, vertices, vertexRemap));
                triangles.Add(RemapVertex(face.b, tetraVertices, vertices, vertexRemap));
                triangles.Add(RemapVertex(face.c, tetraVertices, vertices, vertexRemap));
            }

            if (triangles.Count < 3 || vertices.Count < 3)
            {
                error = "Tetra surface extraction failed: no boundary surface faces found.";
                return false;
            }

            surfaceVertices = vertices.ToArray();
            surfaceTriangles = triangles.ToArray();
            surfaceNormals = BuildNormals(surfaceVertices, surfaceTriangles);
            return true;
        }

        static void AddFace(
            Dictionary<FaceKey, FaceEntry> faceMap,
            Vector3[] tetraVertices,
            int a,
            int b,
            int c,
            int opposite)
        {
            var key = new FaceKey(a, b, c);
            if (faceMap.TryGetValue(key, out FaceEntry existing))
            {
                existing.count++;
                faceMap[key] = existing;
                return;
            }

            Vector3 va = tetraVertices[a];
            Vector3 vb = tetraVertices[b];
            Vector3 vc = tetraVertices[c];
            Vector3 vd = tetraVertices[opposite];
            Vector3 n = Vector3.Cross(vb - va, vc - va);
            if (Vector3.Dot(n, vd - va) > 0f)
            {
                int tmp = b;
                b = c;
                c = tmp;
            }

            faceMap.Add(key, new FaceEntry
            {
                a = a,
                b = b,
                c = c,
                count = 1
            });
        }

        static Vector3[] BuildNormals(Vector3[] vertices, int[] triangles)
        {
            var normals = new Vector3[vertices.Length];
            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                int ia = triangles[i + 0];
                int ib = triangles[i + 1];
                int ic = triangles[i + 2];
                if (!IsValidVertexIndex(ia, vertices.Length) ||
                    !IsValidVertexIndex(ib, vertices.Length) ||
                    !IsValidVertexIndex(ic, vertices.Length))
                {
                    continue;
                }

                Vector3 n = Vector3.Cross(vertices[ib] - vertices[ia], vertices[ic] - vertices[ia]);
                normals[ia] += n;
                normals[ib] += n;
                normals[ic] += n;
            }

            for (int i = 0; i < normals.Length; i++)
            {
                if (normals[i].sqrMagnitude <= 0.000001f)
                    normals[i] = Vector3.up;
                else
                    normals[i].Normalize();
            }

            return normals;
        }

        static int RemapVertex(
            int sourceIndex,
            Vector3[] sourceVertices,
            List<Vector3> outVertices,
            Dictionary<int, int> vertexRemap)
        {
            if (vertexRemap.TryGetValue(sourceIndex, out int remapped))
                return remapped;

            int newIndex = outVertices.Count;
            outVertices.Add(sourceVertices[sourceIndex]);
            vertexRemap.Add(sourceIndex, newIndex);
            return newIndex;
        }

        static bool IsValidVertexIndex(int index, int length)
        {
            return index >= 0 && index < length;
        }
    }
}