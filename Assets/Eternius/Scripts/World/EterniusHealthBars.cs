using Eternius.Gameplay;
using UnityEngine;

namespace Eternius.World
{
    /// <summary>Draws health and cast bars over living monsters near the hero, and the interrupt prompt.</summary>
    public class EterniusHealthBars : MonoBehaviour
    {
        public float maxDistance = 45f;

        private void OnGUI()
        {
            var cam = Camera.main;
            var hero = EterniusHeroController.Instance;
            var loop = EterniusGameLoop.Instance;
            if (Event.current.type != EventType.Repaint || cam == null || hero == null || (loop != null && loop.IsPaused) || EterniusTown.InTown) return;

            float k = Screen.height / 1080f;
            bool casting = false;
            foreach (var t in EterniusCombatTarget.ActiveTargets)
            {
                if (t == null || !t.IsAlive) continue;
                if ((t.transform.position - hero.transform.position).sqrMagnitude > maxDistance * maxDistance) continue;
                Vector3 p = cam.WorldToScreenPoint(t.transform.position + Vector3.up * (t.CenterHeight * 2f + 0.3f));
                if (p.z <= 0f) continue;
                casting |= t.IsCasting && (t.transform.position - hero.transform.position).sqrMagnitude < 256f;
                if (t.IsCasting) CastBar(t, p, k);
                if (t.IsBoss) continue; // bosses have the big health bar at the top

                if (p.x > Screen.width - 250f * k && Screen.height - p.y < 265f * k) continue; // keep off the minimap
                bool named = t is EterniusEnemy { IsGuardian: true };
                float w = (named ? 96f : 66f) * k, h = (named ? 9f : 7f) * k;
                var back = new Rect(p.x - w * 0.5f, Screen.height - p.y - h, w, h);
                Fill(new Rect(back.x - 3f, back.y - 3f, back.width + 6f, back.height + 6f), new Color(0.03f, 0.02f, 0.02f, 0.85f));
                Fill(new Rect(back.x - 2f, back.y - 2f, back.width + 4f, back.height + 4f), named ? new Color(0.78f, 0.6f, 0.24f) : new Color(0.42f, 0.33f, 0.2f));
                Fill(back, new Color(0.16f, 0.04f, 0.04f, 1f));
                back.width *= Mathf.Clamp01(t.Hp / Mathf.Max(1f, t.MaxHp));
                Fill(back, new Color(0.62f, 0.07f, 0.06f, 1f));
                Fill(new Rect(back.x, back.y, back.width, back.height * 0.42f), new Color(0.95f, 0.3f, 0.2f, 0.75f));
                Plate(t, p, k, h);
                if (t.IsStunned || t.SlowLeft > 0f)
                    Label(new Rect(p.x - 60f * k, Screen.height - p.y - 48f * k, 120f * k, 18f * k), t.IsStunned ? "STUNNED" : "SLOWED", k, t.IsStunned ? new Color(1f, 0.9f, 0.35f) : new Color(0.55f, 0.82f, 1f));
            }

            var prompt = new Rect(Screen.width * 0.5f - 95f * k, Screen.height - 185f * k, 190f * k, 26f * k);
            bool ready = hero.InterruptCd <= 0f;
            Fill(prompt, ready && casting ? new Color(0.75f, 0.52f, 0.08f, 0.95f) : new Color(0.08f, 0.06f, 0.1f, 0.75f));
            Label(prompt, (Eternius.Core.EterniusKeys.Label(Eternius.Core.EterniusKeys.Act.Interrupt) + "   Interrupt") + (ready ? "" : "  " + Mathf.CeilToInt(hero.InterruptCd)), k, ready ? Color.white : new Color(0.6f, 0.6f, 0.65f));
            GUI.color = Color.white;
        }

        private static GUIStyle _style, _name;
        private static readonly System.Collections.Generic.Dictionary<long, Vector2> _sizes = new System.Collections.Generic.Dictionary<long, Vector2>();

        // the name over the bar: carved serif lettering with a soft dark backing, gold for the named ones
        private static void Plate(EterniusCombatTarget t, Vector3 p, float k, float bar)
        {
            _name ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow,
                font = Font.CreateDynamicFontFromOSFont(new[] { "Palatino Linotype", "Book Antiqua", "Georgia" }, 18),
            };
            bool named = t is EterniusEnemy { IsGuardian: true };
            _name.fontSize = Mathf.RoundToInt((named ? 19f : 15f) * k);
            _name.fontStyle = FontStyle.Bold;
            long key = ((long)t.DisplayName.GetHashCode() << 8) ^ (uint)_name.fontSize; // measured once per name and size
            if (!_sizes.TryGetValue(key, out var size))
            {
                if (_sizes.Count > 400) _sizes.Clear();
                _sizes[key] = size = _name.CalcSize(new GUIContent(t.DisplayName));
            }
            float high = size.y, mid = Screen.height - p.y - bar - 5f * k - high * 0.5f;
            var plate = new Rect(p.x - size.x * 0.5f - 2f, mid - high * 0.5f, size.x + 4f, high);
            for (int i = 0; i < 2; i++) // fading edges instead of a hard box
                Fill(new Rect(plate.x - i * 12f * k, plate.y + 2f, plate.width + i * 24f * k, plate.height - 4f), new Color(0f, 0f, 0f, 0.24f));
            if (named) Fill(new Rect(plate.x, plate.yMax - 2f, plate.width, 1.5f), new Color(0.85f, 0.66f, 0.28f, 0.9f));
            for (int x = -1; x <= 1; x += 2) // two dark copies, not eight
                for (int y = 1; y <= 1; y++)
                    Text(new Rect(plate.x + x * 1.3f, plate.y + y * 1.3f, plate.width, plate.height), t.DisplayName, new Color(0.02f, 0.01f, 0.01f, 0.85f));
            Text(plate, t.DisplayName, named ? new Color(1f, 0.8f, 0.36f) : new Color(0.93f, 0.87f, 0.73f));
        }

        private static void Text(Rect r, string text, Color c)
        {
            _name.normal.textColor = _name.hover.textColor = c;
            GUI.color = Color.white;
            GUI.Label(r, text, _name);
        }

        private static void Label(Rect r, string text, float k, Color c)
        {
            _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _style.fontSize = Mathf.RoundToInt(14f * k);
            GUI.color = c;
            GUI.Label(r, text, _style);
        }

        private static void CastBar(EterniusCombatTarget t, Vector3 p, float k)
        {
            float w = (t.IsBoss ? 220f : 100f) * k, h = 15f * k;
            var back = new Rect(p.x - w * 0.5f, Screen.height - p.y + 3f * k, w, h);
            Fill(new Rect(back.x - 2f, back.y - 2f, back.width + 4f, back.height + 4f), new Color(0.05f, 0.03f, 0.02f, 0.95f));
            var done = back;
            done.width *= 1f - Mathf.Clamp01(t.CastLeft / Mathf.Max(0.01f, t.CastTotal));
            Fill(done, new Color(0.92f, 0.62f, 0.1f, 1f));
            Label(new Rect(back.x - 20f * k, back.y - 2f * k, back.width + 40f * k, h + 4f * k), t.CastName, k, Color.white);
        }

        private static void Fill(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
        }
    }
}
