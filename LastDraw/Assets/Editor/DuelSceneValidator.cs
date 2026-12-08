using System;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace LastDraw.Editor
{
    public static class DuelSceneValidator
    {
        private const string ScenePath = "Assets/Scenes/DuelScene.unity";

        public static void Validate()
        {
            var report = new StringBuilder();
            int errors = 0;

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var manager = UnityEngine.Object.FindFirstObjectByType<DuelManager>();
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
            var enemy = UnityEngine.Object.FindFirstObjectByType<EnemyAI>();
            var ui = UnityEngine.Object.FindFirstObjectByType<DuelUI>();
            var audio = UnityEngine.Object.FindFirstObjectByType<AudioManager>();
            var camera = UnityEngine.Object.FindFirstObjectByType<Camera>();
            var light = UnityEngine.Object.FindFirstObjectByType<Light>();
            var ground = GameObject.Find("Ground");

            Check(manager != null, "DuelManager exists", report, ref errors);
            Check(player != null, "PlayerController exists", report, ref errors);
            Check(enemy != null, "EnemyAI exists", report, ref errors);
            Check(ui != null, "DuelUI exists", report, ref errors);
            Check(audio != null, "AudioManager exists", report, ref errors);
            Check(camera != null, "Main Camera exists", report, ref errors);
            Check(light != null, "Directional Light exists", report, ref errors);
            Check(ground != null, "Ground plane exists", report, ref errors);

            if (manager != null)
            {
                var so = new SerializedObject(manager);
                CheckRef(so, "player", "DuelManager.player wired", report, ref errors);
                CheckRef(so, "enemy", "DuelManager.enemy wired", report, ref errors);
                CheckRef(so, "ui", "DuelManager.ui wired", report, ref errors);
                CheckRef(so, "audioManager", "DuelManager.audioManager wired", report, ref errors);
            }

            if (player != null)
            {
                CheckRef(new SerializedObject(player), "duelManager", "PlayerController.duelManager wired", report, ref errors);
            }

            if (enemy != null)
            {
                CheckRef(new SerializedObject(enemy), "duelManager", "EnemyAI.duelManager wired", report, ref errors);
            }

            if (player != null && enemy != null)
            {
                float distance = Vector3.Distance(player.transform.position, enemy.transform.position);
                Check(distance >= 5f, "Player/Enemy distance >= 5 (" + distance.ToString("F1") + ")", report, ref errors);
            }

            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            Check(canvas != null, "Canvas exists", report, ref errors);
            if (canvas != null)
            {
                var scaler = canvas.GetComponent<CanvasScaler>();
                Check(scaler != null, "CanvasScaler exists", report, ref errors);
                if (scaler != null)
                {
                    Check(scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize, "Canvas scales with screen", report, ref errors);
                    Check(scaler.referenceResolution == new Vector2(1920f, 1080f), "Canvas reference resolution 1920x1080", report, ref errors);
                }
            }

            Check(UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null, "EventSystem exists", report, ref errors);

            var texts = UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Check(texts.Length >= 6, "TextMeshPro labels present (" + texts.Length + ")", report, ref errors);
            foreach (var text in texts)
            {
                Check(text.font != null, "TMP font assigned on '" + text.name + "'", report, ref errors);
            }

            var buttons = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Check(buttons.Length >= 2, "UI buttons present (" + buttons.Length + ")", report, ref errors);

            if (ui != null)
            {
                var uiSerialized = new SerializedObject(ui);
                CheckRef(uiSerialized, "titleLabel", "DuelUI.titleLabel wired", report, ref errors);
                CheckRef(uiSerialized, "statusLabel", "DuelUI.statusLabel wired", report, ref errors);
                CheckRef(uiSerialized, "countdownLabel", "DuelUI.countdownLabel wired", report, ref errors);
                CheckRef(uiSerialized, "drawLabel", "DuelUI.drawLabel wired", report, ref errors);
                CheckRef(uiSerialized, "resultLabel", "DuelUI.resultLabel wired", report, ref errors);
                CheckRef(uiSerialized, "shootButton", "DuelUI.shootButton wired", report, ref errors);
                CheckRef(uiSerialized, "restartButton", "DuelUI.restartButton wired", report, ref errors);
            }

            bool sceneInBuild = false;
            foreach (var scene in EditorBuildSettings.scenes)
            {
                if (scene.path == ScenePath && scene.enabled) sceneInBuild = true;
            }
            Check(sceneInBuild, "DuelScene enabled in Build Settings", report, ref errors);

            Check(GraphicsSettings.defaultRenderPipeline != null || QualitySettings.renderPipeline != null,
                "URP render pipeline asset assigned", report, ref errors);

            Check(PlayerSettings.defaultInterfaceOrientation == UIOrientation.LandscapeLeft,
                "Player orientation is Landscape Left", report, ref errors);

            bool androidSupported = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android);
            Check(androidSupported, "Android Build Support module installed", report, ref errors);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
            Check(prefab != null, "Player prefab exists", report, ref errors);
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Ground_Sand.mat");
            Check(material != null, "Ground material exists", report, ref errors);

            Debug.Log("[LastDrawValidation]\n" + report);

            if (errors > 0)
            {
                throw new Exception("LastDraw validation failed with " + errors + " error(s).");
            }
        }

        private static void CheckRef(SerializedObject serialized, string propertyName, string label, StringBuilder report, ref int errors)
        {
            var property = serialized.FindProperty(propertyName);
            Check(property != null && property.objectReferenceValue != null, label, report, ref errors);
        }

        private static void Check(bool condition, string label, StringBuilder report, ref int errors)
        {
            report.Append(condition ? "PASS  " : "FAIL  ").Append(label).AppendLine();
            if (!condition) errors++;
        }
    }
}
