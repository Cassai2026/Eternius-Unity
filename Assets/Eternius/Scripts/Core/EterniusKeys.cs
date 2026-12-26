using UnityEngine;
using UnityEngine.InputSystem;

namespace Eternius.Core
{
    /// <summary>Which key does what. The player's changes are remembered in PlayerPrefs.</summary>
    public static class EterniusKeys
    {
        public enum Act
        {
            Forward, Back, Left, Right, Jump, Dash, Attack, Target, Interrupt,
            Ability1, Ability2, Ability3, Form, Chain, Frost, Meteor, Mend, HealthPotion, ManaPotion
        }

        public static readonly string[] Names =
        {
            "Move forward", "Move back", "Move left", "Move right", "Jump", "Dash", "Attack", "Next target", "Interrupt",
            "First power", "Second power", "Third power", "Awakened form", "Chain lightning", "Frost ring", "Meteor", "Mend",
            "Health potion", "Mana potion"
        };

        private static readonly Key[] Defaults =
        {
            Key.W, Key.S, Key.A, Key.D, Key.Space, Key.LeftShift, Key.F, Key.Tab, Key.G,
            Key.Q, Key.E, Key.R, Key.T, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6
        };

        // keys the game already uses for menus, the map, the town and leaving a dungeon
        private static readonly Key[] Reserved = { Key.Escape, Key.Enter, Key.NumpadEnter, Key.Backspace, Key.C, Key.K, Key.M, Key.B, Key.H, Key.X, Key.F8, Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow };

        /// <summary>True while the key screen is open: the hero ignores the keyboard then.</summary>
        public static bool PanelOpen;

        private static Key[] _keys;

        private static Key[] Keys
        {
            get
            {
                if (_keys != null) return _keys;
                _keys = new Key[Defaults.Length];
                for (int i = 0; i < _keys.Length; i++)
                    _keys[i] = (Key)PlayerPrefs.GetInt("eternius_key_" + (Act)i, (int)Defaults[i]);
                return _keys;
            }
        }

        public static Key Of(Act act) => Keys[(int)act];

        /// <summary>True if the player has put this key on something themselves.</summary>
        public static bool Uses(Key key) => System.Array.IndexOf(Keys, key) >= 0;

        public static bool Pressed(Act act)
        {
            var kb = Keyboard.current;
            return !PanelOpen && kb != null && Of(act) != Key.None && kb[Of(act)].wasPressedThisFrame;
        }

        public static bool Held(Act act)
        {
            var kb = Keyboard.current;
            return !PanelOpen && kb != null && Of(act) != Key.None && kb[Of(act)].isPressed;
        }

        /// <summary>Gives the key to this action; whatever had it takes the old one. False if the key is taken by the game.</summary>
        public static bool Set(Act act, Key key)
        {
            if (System.Array.IndexOf(Reserved, key) >= 0) return false;
            var old = Keys[(int)act];
            for (int i = 0; i < Keys.Length; i++)
                if (Keys[i] == key && i != (int)act) Store(i, old);
            Store((int)act, key);
            PlayerPrefs.Save();
            return true;
        }

        public static void ResetAll()
        {
            for (int i = 0; i < Keys.Length; i++) Store(i, Defaults[i]);
            PlayerPrefs.Save();
        }

        private static void Store(int i, Key key)
        {
            Keys[i] = key;
            PlayerPrefs.SetInt("eternius_key_" + (Act)i, (int)key);
        }

        public static string Label(Act act)
        {
            var k = Of(act);
            if (k >= Key.Digit1 && k <= Key.Digit0) return k == Key.Digit0 ? "0" : ((int)k - (int)Key.Digit1 + 1).ToString();
            switch (k)
            {
                case Key.LeftShift: return "SHIFT";
                case Key.RightShift: return "RSHIFT";
                case Key.LeftCtrl: return "CTRL";
                case Key.LeftAlt: return "ALT";
                case Key.Space: return "SPACE";
                case Key.None: return "-";
                default: return k.ToString().ToUpperInvariant();
            }
        }
    }
}
