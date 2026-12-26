using System.Collections.Generic;
using System.IO;
using Eternius.Gameplay;
using Eternius.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace Eternius.EditorTools
{
    public static class EterniusStartMenuBuilder
    {
        public const string ScenePath = "Assets/Scenes/StartMenu.unity";
        private const string MediaFolder = "Assets/Eternius/Resources/UI/StartMenu";

        [MenuItem("Eternius/Build Start Menu")]
        public static string BuildStartMenuScene()
        {
            string previousScene = SceneManager.GetActiveScene().path;

            ConfigureSprites();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Main Camera + AudioListener
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ColorUtility.TryParseHtmlString("#0B0816", out var bg) ? bg : new Color(0.043f, 0.031f, 0.086f);
            cam.orthographic = true;
            camGo.AddComponent<AudioListener>();

            // Single EventSystem using InputSystemUIInputModule
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // Start Menu root + real CC0 audio controller
            var rootGo = new GameObject("StartMenuRoot");
            rootGo.AddComponent<EterniusAudio>();
            rootGo.AddComponent<EterniusStartMenu>();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterInBuildSettings();
            AssetDatabase.SaveAssets();

            // Reopen whatever scene the user had open before so we don't disrupt their Editor state
            if (!string.IsNullOrEmpty(previousScene) && File.Exists(previousScene) && previousScene != ScenePath)
                EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);

            return $"Saved {ScenePath} (previous={previousScene}, buildScenes={EditorBuildSettings.scenes.Length})";
        }

        private static void ConfigureSprites()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureOne($"{MediaFolder}/title_bg_1920x1080.png", Vector4.zero, false);
            ConfigureOne($"{MediaFolder}/eternius_logo.png", Vector4.zero, true);
            ConfigureOne($"{MediaFolder}/ui_button_normal.png", new Vector4(135f, 60f, 135f, 60f), true);
            ConfigureOne($"{MediaFolder}/ui_button_hover.png", new Vector4(135f, 60f, 135f, 60f), true);
            ConfigureOne($"{MediaFolder}/ui_panel_frame.png", new Vector4(165f, 170f, 165f, 170f), true);
        }

        private static void ConfigureOne(string assetPath, Vector4 border, bool alphaIsTransparency)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[EterniusStartMenuBuilder] Missing sprite asset: {assetPath}");
                return;
            }

            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                changed = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                changed = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                changed = true;
            }
            if (importer.alphaIsTransparency != alphaIsTransparency)
            {
                importer.alphaIsTransparency = alphaIsTransparency;
                changed = true;
            }
            if (importer.spriteBorder != border)
            {
                importer.spriteBorder = border;
                changed = true;
            }
            if (importer.maxTextureSize < 2048)
            {
                importer.maxTextureSize = 2048;
                changed = true;
            }

            if (changed) importer.SaveAndReimport();
        }

        private static void RegisterInBuildSettings()
        {
            var list = new List<EditorBuildSettingsScene>();
            list.Add(new EditorBuildSettingsScene(ScenePath, true));
            foreach (var s in EditorBuildSettings.scenes)
            {
                if (s == null || s.path == ScenePath) continue;
                list.Add(s);
            }
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
