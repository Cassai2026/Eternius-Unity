using UnityEngine;
using UnityEngine.UI;

namespace Eternius.UI
{
    /// <summary>A hero's face at the left of their row in a list.</summary>
    public static class EterniusPortraits
    {
        /// <summary>Adds the picture if there is one, and returns how far along the row the text should now start.</summary>
        public static float Add(Transform row, string heroId, float size, float textLeft)
        {
            if (heroId.StartsWith("class_"))
            {
                bool both = true;
                foreach (var figure in new[] { "_male", "_female" })
                {
                    var face = Resources.Load<Texture2D>("Portraits/portrait_" + heroId + figure);
                    if (face == null) { both = false; break; }
                    Put(row, face, size, figure == "_male" ? 6f : 12f + size);
                }
                if (both) return textLeft + 0.18f;
            }
            var texture = Resources.Load<Texture2D>("Portraits/portrait_" + heroId);
            if (texture == null) texture = Eternius.Gameplay.EterniusClasses.BadgePicture(heroId);
            if (texture == null) return textLeft;
            Put(row, texture, size, 6f);
            return textLeft + 0.1f;
        }

        private static void Put(Transform row, Texture2D texture, float size, float x)
        {
            var go = new GameObject("Portrait", typeof(RectTransform));
            go.transform.SetParent(row, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(x, 0f);
            rect.sizeDelta = new Vector2(size, size);
            var image = go.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
        }
    }
}
