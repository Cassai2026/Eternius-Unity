using System;
using System.Collections.Generic;
using UnityEngine;

namespace Eternius.Core
{
    /// <summary>Every model and picture the levels can ask for by name.
    /// In the editor it holds only the names and fetches each file when asked: holding the files themselves made every
    /// scene load all of them, 12 GB and most of a minute. A built game has no files to fetch, so the build fills in
    /// <see cref="prefabs"/> and <see cref="textures"/> first and empties them again after.</summary>
    [CreateAssetMenu(menuName = "Eternius/Asset Catalog", fileName = "EterniusAssetCatalog")]
    public class EterniusAssetCatalog : ScriptableObject
    {
        public const string Folder = "Assets/Eternius/"; // a name is the file's place inside this folder

        [Serializable]
        public struct PrefabEntry
        {
            public string key;
            public GameObject prefab;
        }

        [Serializable]
        public struct TextureEntry
        {
            public string key;
            public Texture2D texture;
        }

        public List<string> modelNames = new List<string>();
        public List<string> textureNames = new List<string>();
        [HideInInspector] public List<PrefabEntry> prefabs = new List<PrefabEntry>();   // only while building
        [HideInInspector] public List<TextureEntry> textures = new List<TextureEntry>(); // only while building

        private Dictionary<string, string> _models, _pictures;             // any spelling of a name -> the name
        private Dictionary<string, UnityEngine.Object> _files;             // in a built game

        private void EnsureMaps()
        {
            if (_models != null) return;
            _models = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _pictures = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _files = new Dictionary<string, UnityEngine.Object>(StringComparer.OrdinalIgnoreCase);
            foreach (var n in modelNames) _models[Normalize(n)] = n;
            foreach (var n in textureNames) _pictures[Normalize(n)] = n;
            foreach (var e in prefabs) if (e.prefab != null) _files[Normalize(e.key)] = e.prefab;
            foreach (var e in textures) if (e.texture != null) _files[Normalize(e.key)] = e.texture;
        }

        public void InvalidateCache()
        {
            _models = null;
        }

        private T Fetch<T>(string name) where T : UnityEngine.Object
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(Folder + name);
#else
            return _files.TryGetValue(Normalize(name), out var file) ? file as T : null;
#endif
        }

        public static string Normalize(string path)
        {
            return (path ?? string.Empty).Replace('\\', '/').TrimStart('/');
        }

        public GameObject GetPrefab(string relPath)
        {
            if (string.IsNullOrEmpty(relPath)) return null;
            EnsureMaps();
            string key = Normalize(relPath);
            if (_models.TryGetValue(key, out var name)) return Fetch<GameObject>(name);
            // Fallback for single-variant procedural props/landmarks (e.g. lm_janus_v1.glb -> lm_janus_v0.glb)
            int vIdx = key.LastIndexOf("_v", StringComparison.OrdinalIgnoreCase);
            if (vIdx > 0 && key.EndsWith(".glb", StringComparison.OrdinalIgnoreCase)
                && _models.TryGetValue(key.Substring(0, vIdx) + "_v0.glb", out var first)) return Fetch<GameObject>(first);
            return null;
        }

        public Texture2D GetTexture(string relPath)
        {
            if (string.IsNullOrEmpty(relPath)) return null;
            EnsureMaps();
            return _pictures.TryGetValue(Normalize(relPath), out var name) ? Fetch<Texture2D>(name) : null;
        }
    }
}
