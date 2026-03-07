using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    public partial class TriContourTerrainAuthoringEditor
    {
        void DrawPointHandles(Transform tr, List<Vector2> points, float z)
        {
            Handles.color = new Color(1f, 0.85f, 0.1f, 1f);
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 world = tr.TransformPoint(new Vector3(points[i].x, points[i].y, z));
                float size = HandleUtility.GetHandleSize(world) * 0.08f;

                EditorGUI.BeginChangeCheck();
                Vector3 moved = Handles.FreeMoveHandle(world, size, Vector3.zero, Handles.CircleHandleCap);
                if (!EditorGUI.EndChangeCheck())
                    continue;

                Undo.RecordObject(authoring, "Move Contour Point");
                Vector3 local = tr.InverseTransformPoint(moved);
                points[i] = new Vector2(local.x, local.y);
                RequestMeshRebuild(MeshRebuildRequestMode.DragDebounced);
            }
        }

        void HandleAddRemoveShortcut(Transform tr, List<Vector2> points, float z)
        {
            Event e = Event.current;
            if (e == null || e.type != EventType.MouseDown || e.button != 0)
                return;

            Vector3 world;
            if (!TryGetMouseWorldOnPlane(tr, z, e.mousePosition, out world))
                return;
            Vector3 local3 = tr.InverseTransformPoint(world);
            Vector2 local2 = new Vector2(local3.x, local3.y);

            if (e.control || e.command)
            {
                Undo.RecordObject(authoring, "Add Contour Point");
                int insertAt = FindInsertIndex(points, local2, authoring.closedContour);
                points.Insert(insertAt, local2);
                RequestMeshRebuild(MeshRebuildRequestMode.Immediate);
                e.Use();
                return;
            }

            if (!e.shift)
                return;
            if (points.Count <= 3)
                return;

            int nearest = FindNearestPoint(points, tr, z, world);
            if (nearest < 0)
                return;

            float handleSize = HandleUtility.GetHandleSize(world);
            float removeDistance = Mathf.Max(0.25f, handleSize * 0.35f);
            Vector3 nearestWorld = tr.TransformPoint(new Vector3(points[nearest].x, points[nearest].y, z));
            if (Vector3.Distance(world, nearestWorld) > removeDistance)
                return;

            Undo.RecordObject(authoring, "Remove Contour Point");
            points.RemoveAt(nearest);
            RequestMeshRebuild(MeshRebuildRequestMode.Immediate);
            e.Use();
        }

        void FlushPendingRebuild()
        {
            if (!pendingRebuild)
                return;

            Event e = Event.current;
            bool mouseUp = e != null && e.type == EventType.MouseUp;
            if (!mouseUp && EditorApplication.timeSinceStartup < nextRebuildAt)
                return;

            pendingRebuild = false;
            nextRebuildAt = 0d;
            ExecuteMeshRebuild();
        }

        static bool TryGetMouseWorldOnPlane(Transform tr, float z, Vector2 guiPos, out Vector3 world)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(guiPos);
            Vector3 planePoint = tr.TransformPoint(new Vector3(0f, 0f, z));
            Plane plane = new Plane(tr.forward, planePoint);
            float t;
            if (!plane.Raycast(ray, out t))
            {
                world = Vector3.zero;
                return false;
            }

            world = ray.origin + ray.direction * t;
            return true;
        }

        static int FindInsertIndex(List<Vector2> points, Vector2 p, bool closed)
        {
            if (points.Count < 2)
                return points.Count;

            int segmentCount = closed ? points.Count : points.Count - 1;
            float best = float.MaxValue;
            int bestIndex = points.Count;

            for (int i = 0; i < segmentCount; i++)
            {
                int a = i;
                int b = (i + 1) % points.Count;
                float d = DistancePointToSegmentSqr(p, points[a], points[b]);
                if (d >= best)
                    continue;

                best = d;
                bestIndex = b;
            }

            return bestIndex;
        }

        static float DistancePointToSegmentSqr(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq <= 0.000001f)
                return (p - a).sqrMagnitude;

            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            Vector2 proj = a + ab * t;
            return (p - proj).sqrMagnitude;
        }

        static int FindNearestPoint(List<Vector2> points, Transform tr, float z, Vector3 world)
        {
            int idx = -1;
            float best = float.MaxValue;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 w = tr.TransformPoint(new Vector3(points[i].x, points[i].y, z));
                float d = (world - w).sqrMagnitude;
                if (d >= best)
                    continue;
                best = d;
                idx = i;
            }

            return idx;
        }
    }
}