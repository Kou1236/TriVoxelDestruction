using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    static class TriContourTerrainCreationMenu
    {
        const string TriGroundPrefabPath = "Assets/Prefabs/TriGround.prefab";

        [MenuItem("GameObject/TriVoxel/Create TriGround", false, 10)]
        static void CreateTriGround(MenuCommand command)
        {
            CreateNewTriGround(command);
        }

        internal static GameObject CreateNewTriGround(MenuCommand command = null)
        {
            GameObject go = CreateFromPrefabOrFallback(command ?? new MenuCommand(null));
            if (!go)
                return null;

            PrepareAsNewEditableTerrain(go);
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
            return go;
        }

        static GameObject CreateFromPrefabOrFallback(MenuCommand command)
        {
            GameObject parent = command.context as GameObject;
            if (!parent && command.context is Component component)
                parent = component.gameObject;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TriGroundPrefabPath);
            GameObject go = null;
            if (prefab)
            {
                go = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
                if (go)
                {
                    Undo.RegisterCreatedObjectUndo(go, "Create TriGround");
                    GameObjectUtility.SetParentAndAlign(go, parent);
                    go.name = "TriGround";
                    return go;
                }
            }

            go = new GameObject("TriGround");
            GameObjectUtility.SetParentAndAlign(go, parent);
            Undo.RegisterCreatedObjectUndo(go, "Create TriGround");

            EnsureComponent<TriContourTerrainAuthoring>(go);
            EnsureComponent<MeshRenderer>(go);
            EnsureComponent<TriVoxelMeshContext>(go);
            EnsureComponent<TriFractureSystem>(go);
            EnsureComponent<TriDestructionOrchestrator>(go);
            EnsureComponent<TriTerrainRuntimeRoot>(go);
            EnsureComponent<TriMeshWireGizmos>(go);
            EnsureComponent<TriEdgeDebugGizmos>(go);
            EnsureComponent<TriContourTerrainLoader>(go);
            return go;
        }

        static void PrepareAsNewEditableTerrain(GameObject go)
        {
            if (!go)
                return;

            TriContourTerrainLoader loader = go.GetComponent<TriContourTerrainLoader>();
            if (loader)
            {
                loader.terrainAsset = null;
                loader.applyOnAwake = false;
                loader.disableTriGridGenerator = true;
                loader.rebuildMeshContextAfterApply = true;
            }

            TriTerrainRuntimeRoot runtimeRoot = go.GetComponent<TriTerrainRuntimeRoot>();
            if (runtimeRoot)
                runtimeRoot.BindRuntimeDependencies();

            TriContourTerrainAuthoring authoring = go.GetComponent<TriContourTerrainAuthoring>();
            if (!authoring)
                return;

            ResetAuthoringShape(authoring);
            authoring.exportAsset = null;
            authoring.silhouetteSource = null;
            authoring.enableMaterialBrush = false;
            authoring.RebuildMesh();
        }

        static void ResetAuthoringShape(TriContourTerrainAuthoring authoring)
        {
            if (authoring.controlPoints == null)
                authoring.controlPoints = new List<Vector2>();
            else
                authoring.controlPoints.Clear();

            authoring.controlPoints.Add(new Vector2(-8f, -3f));
            authoring.controlPoints.Add(new Vector2(8f, -3f));
            authoring.controlPoints.Add(new Vector2(8f, 0f));
            authoring.controlPoints.Add(new Vector2(6f, 1.8f));
            authoring.controlPoints.Add(new Vector2(3f, 4f));
            authoring.controlPoints.Add(new Vector2(0f, 6f));
            authoring.controlPoints.Add(new Vector2(-3f, 4f));
            authoring.controlPoints.Add(new Vector2(-6f, 1.8f));
            authoring.controlPoints.Add(new Vector2(-8f, 0f));
        }

        static T EnsureComponent<T>(GameObject go) where T : Component
        {
            T existing = go.GetComponent<T>();
            if (existing)
                return existing;
            return go.AddComponent<T>();
        }
    }
}
