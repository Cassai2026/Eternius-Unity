using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Eternius.EditorTools
{
    /// <summary>Puts the real files into the catalog for a build, and takes them out again after. See EterniusAssetCatalog.</summary>
    public class EterniusCatalogForBuild : UnityEditor.Build.IPreprocessBuildWithReport, UnityEditor.Build.IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            var c = Empty();
            foreach (var n in c.modelNames) c.prefabs.Add(new Core.EterniusAssetCatalog.PrefabEntry { key = n, prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Core.EterniusAssetCatalog.Folder + n) });
            foreach (var n in c.textureNames) c.textures.Add(new Core.EterniusAssetCatalog.TextureEntry { key = n, texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Core.EterniusAssetCatalog.Folder + n) });
            Save(c);
        }

        public void OnPostprocessBuild(BuildReport report) => Save(Empty());

        public static Core.EterniusAssetCatalog Empty()
        {
            var c = AssetDatabase.LoadAssetAtPath<Core.EterniusAssetCatalog>(EterniusSceneBuilder.CatalogPath);
            c.prefabs.Clear();
            c.textures.Clear();
            return c;
        }

        public static void Save(Core.EterniusAssetCatalog c)
        {
            c.InvalidateCache();
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssetIfDirty(c);
        }
    }

    public static class EterniusWindowsBuild
    {
        public const string Output = "C:/CassAI_Lab/Eternius-Unity-Export/Windows/Eternius.exe";

        [MenuItem("Eternius/Build Windows Game")]
        public static string Build()
        {
            KeepShaders();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/OpenWorld.unity", "Assets/Scenes/Level01_Janus.unity" },
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
            });
            EterniusCatalogForBuild.Save(EterniusCatalogForBuild.Empty()); // a failed build does not tidy up after itself
            var s = report.summary;
            string result = $"{s.result} errors={s.totalErrors} size={s.totalSize / (1024 * 1024)}MB minutes={s.totalTime.TotalMinutes:F1}";
            File.WriteAllText("Temp/build_result.txt", result);
            return result;
        }

        // Effects make their materials in code, so the built game only has these shader versions if something refers to them.
        private static void KeepShaders()
        {
            const string dir = "Assets/Eternius/Resources/ShaderKeep";
            Directory.CreateDirectory(dir);
            Keep(dir, "unlit", "Universal Render Pipeline/Unlit", false, false);
            Keep(dir, "unlit_clear", "Universal Render Pipeline/Unlit", true, false);
            Keep(dir, "particle", "Universal Render Pipeline/Particles/Unlit", false, false);
            Keep(dir, "particle_clear", "Universal Render Pipeline/Particles/Unlit", true, false);
            Keep(dir, "lit_glow", "Universal Render Pipeline/Lit", false, true);
            Keep(dir, "lit_clear_glow", "Universal Render Pipeline/Lit", true, true);
            Keep(dir, "sky", "Skybox/Panoramic", false, false);
            AssetDatabase.SaveAssets();
        }

        private static void Keep(string dir, string name, string shaderName, bool transparent, bool glow)
        {
            string path = $"{dir}/{name}.mat";
            var shader = Shader.Find(shaderName);
            if (shader == null || AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            var mat = new Material(shader);
            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            if (glow)
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            AssetDatabase.CreateAsset(mat, path);
        }
    }
}
