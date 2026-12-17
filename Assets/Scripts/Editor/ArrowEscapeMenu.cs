using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ArrowEscape.EditorTools
{
    public static class ArrowEscapeMenu
    {
        const string LevelFolder = "Assets/Levels";

        /// <summary>Adds a playable board (grid + controller + a generated solvable level) to the open scene.</summary>
        [MenuItem("Tools/Arrow Escape/Set Up Demo Scene")]
        public static void SetUpDemoScene()
        {
            if (!AssetDatabase.IsValidFolder(LevelFolder)) AssetDatabase.CreateFolder("Assets", "Levels");
            var path = AssetDatabase.GenerateUniqueAssetPath(Path.Combine(LevelFolder, "Level_01.asset").Replace('\\', '/'));
            var level = ScriptableObject.CreateInstance<ArrowLevel>();
            var settings = ArrowEscapeSettings.Instance;
            level.CopyFrom(LevelGenerator.Generate(LevelGenerator.Settings.Default(8, 11, 1,
                settings.newLevelsAllowDiagonals, settings.generatedDiagonalChance)));
            AssetDatabase.CreateAsset(level, path);
            AssetDatabase.SaveAssets();

            var go = new GameObject("Arrow Board");
            Undo.RegisterCreatedObjectUndo(go, "Set Up Arrow Escape");
            var board = go.AddComponent<GridBoard>();
            board.level = level;
            var controller = go.AddComponent<ArrowGameController>();
            controller.board = board;
            controller.levels.Add(level);

            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera));
                camGo.tag = "MainCamera";
                Undo.RegisterCreatedObjectUndo(camGo, "Create Camera");
                cam = camGo.GetComponent<Camera>();
            }
            Undo.RecordObject(cam.transform, "Camera");
            Undo.RecordObject(cam, "Camera");
            cam.orthographic = true;
            cam.orthographicSize = 8;
            cam.transform.SetPositionAndRotation(new Vector3(0, 0, -10), Quaternion.identity);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = controller.backgroundColor;
            controller.cam = cam;
            if (!cam.TryGetComponent<CameraZoom>(out _)) Undo.AddComponent<CameraZoom>(cam.gameObject).controller = controller;

            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(go.scene);
            Debug.Log($"[Arrow Escape] Demo board created with {level.arrows.Count} arrows ({path}). Press Play, or select 'Arrow Board' to edit.");
        }

        /// <summary>Selects the project settings asset, creating Assets/Resources/ArrowEscapeSettings.asset if needed.</summary>
        [MenuItem("Tools/Arrow Escape/Settings")]
        public static void OpenSettings()
        {
            var settings = Resources.Load<ArrowEscapeSettings>(ArrowEscapeSettings.ResourceName);
            if (settings == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
                settings = ScriptableObject.CreateInstance<ArrowEscapeSettings>();
                AssetDatabase.CreateAsset(settings, $"Assets/Resources/{ArrowEscapeSettings.ResourceName}.asset");
                AssetDatabase.SaveAssets();
            }
            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
        }

        [MenuItem("Tools/Arrow Escape/Scan Selected Level")]
        static void ScanSelected()
        {
            var level = Selection.activeObject as ArrowLevel;
            if (level == null && Selection.activeGameObject != null && Selection.activeGameObject.TryGetComponent<GridBoard>(out var b))
                level = b.level;
            if (level == null) { Debug.LogWarning("Select an ArrowLevel asset or a GridBoard."); return; }
            var report = GridScanner.Scan(level.CreateGrid());
            if (report.IsSolvable) Debug.Log($"[GridScanner] {level.name}: {report.Summary()}", level);
            else Debug.LogError($"[GridScanner] {level.name}: {report.Summary()}", level);
        }
    }
}
