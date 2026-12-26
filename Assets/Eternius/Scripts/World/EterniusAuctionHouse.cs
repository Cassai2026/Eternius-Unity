using System.Collections.Generic;
using Eternius.Core;
using Eternius.Gameplay;
using Eternius.UI;
using UnityEngine;

namespace Eternius.World
{
    /// <summary>Gear under the hammer: bid against the townsfolk or buy outright, and sell what you no
    /// longer want. All of it is in-game coin.</summary>
    public class EterniusAuctionHouse : MonoBehaviour
    {
        private class Lot
        {
            public string Id, Name, Rarity, Icon, Slot, Seller, Leader;
            public int Worth, Bid, Buyout, Ceiling; // Ceiling: the most a rival will pay
            public float Ends, RivalAt;
        }

        public bool IsOpen { get; private set; }
        private readonly List<Lot> _lots = new List<Lot>();
        private System.Action _closed;
        private bool _selling;
        private string _note = "";
        private Vector2 _scroll;

        private static readonly string[] Sellers = { "Borin", "Old Wenna", "Tobin", "a hooded stranger", "Lysa", "a sea captain" };
        private static readonly string[] Rivals = { "Tobin", "Lysa", "Sergeant Mira", "a masked bidder" };

        public void Open(System.Action closed)
        {
            _closed = closed;
            IsOpen = true;
            _selling = false;
            _note = "";
            Refill();
        }

        public void Close() => IsOpen = false;

        private IEnumerable<(string id, string name, string rarity, string icon, string slot, int cost)> Goods()
        {
            var db = EterniusGameLoop.Instance?.ItemsDb;
            if (db == null) yield break;
            if (db.shopWeapons != null)
                foreach (var w in db.shopWeapons) if (!w.reward) yield return (w.id, w.name, w.rarity, w.svgIconPath, null, w.costCoins);
            if (db.shopGear != null)
                foreach (var g in db.shopGear) if (!g.found) yield return (g.id, g.name, g.rarity, g.svgIconPath, g.slot, g.costCoins);
        }

        private void Refill()
        {
            var wanted = new List<(string id, string name, string rarity, string icon, string slot, int cost)>();
            foreach (var g in Goods())
                if (g.cost > 0 && !EterniusSaveSystem.IsOwned(g.id) && !_lots.Exists(l => l.Id == g.id)) wanted.Add(g);
            while (_lots.Count < 5 && wanted.Count > 0)
            {
                int i = Random.Range(0, wanted.Count);
                var g = wanted[i];
                wanted.RemoveAt(i);
                _lots.Add(new Lot
                {
                    Id = g.id, Name = g.name, Rarity = g.rarity, Icon = g.icon, Slot = g.slot,
                    Seller = Sellers[Random.Range(0, Sellers.Length)], Worth = g.cost,
                    Bid = Mathf.Max(5, Mathf.RoundToInt(g.cost * 0.5f)), Buyout = Mathf.RoundToInt(g.cost * Random.Range(0.95f, 1.2f)),
                    Ceiling = Mathf.RoundToInt(g.cost * Random.Range(0.55f, 0.95f)), Ends = Time.unscaledTime + Random.Range(40f, 100f),
                });
            }
        }

        private static int Step(Lot lot) => Mathf.Max(5, Mathf.RoundToInt(lot.Worth * 0.08f));
        private static int NextBid(Lot lot) => lot.Leader == null ? lot.Bid : lot.Bid + Step(lot);

        // The clock runs whether or not the window is open. Coins are taken when you bid and handed back if beaten.
        private void Update()
        {
            for (int i = _lots.Count - 1; i >= 0; i--)
            {
                var lot = _lots[i];
                if (lot.RivalAt > 0f && Time.unscaledTime >= lot.RivalAt)
                {
                    lot.RivalAt = 0f;
                    int next = NextBid(lot);
                    if (next <= lot.Ceiling)
                    {
                        if (lot.Leader == "You") Pay(-lot.Bid);
                        lot.Bid = next;
                        lot.Leader = Rivals[Random.Range(0, Rivals.Length)];
                        lot.Ends = Mathf.Max(lot.Ends, Time.unscaledTime + 12f);
                        Say($"{lot.Leader} outbid you on {lot.Name}. Your coins are back.");
                    }
                }
                if (Time.unscaledTime < lot.Ends) continue;
                if (lot.Leader == "You")
                {
                    Award(lot);
                    Say($"Sold to you: {lot.Name} for {lot.Bid}c.");
                }
                _lots.RemoveAt(i);
            }
            if (IsOpen && _lots.Count < 3) Refill();
        }

        private void Say(string text)
        {
            _note = text;
            if (!IsOpen) EterniusGameLoop.Instance?.ShowBanner(text, 4f);
        }

        private static void Pay(int coins)
        {
            EterniusSaveSystem.Current.coins -= coins;
            EterniusSaveSystem.Save();
            EterniusGameLoop.Instance?.NotifyGearChanged();
        }

        private static void Award(Lot lot)
        {
            if (!EterniusSaveSystem.IsOwned(lot.Id)) EterniusSaveSystem.Current.ownedIds.Add(lot.Id);
            if (lot.Slot == null) EterniusSaveSystem.EquipWeapon(lot.Id);
            else EterniusSaveSystem.EquipGear(lot.Slot, lot.Id);
            EterniusSaveSystem.Save();
            EterniusGameLoop.Instance?.NotifyGearChanged();
        }

        private void Bid(Lot lot)
        {
            int next = NextBid(lot);
            if (lot.Leader == "You" || EterniusSaveSystem.Current.coins < next) return;
            Pay(next);
            lot.Bid = next;
            lot.Leader = "You";
            lot.RivalAt = Time.unscaledTime + Random.Range(2f, 6f);
            lot.Ends = Mathf.Max(lot.Ends, Time.unscaledTime + 10f);
            Say($"Your bid of {next}c on {lot.Name} leads.");
        }

        private void BuyOut(Lot lot)
        {
            int price = lot.Buyout - (lot.Leader == "You" ? lot.Bid : 0); // what is already down counts
            if (EterniusSaveSystem.Current.coins < price) return;
            Pay(price);
            Award(lot);
            _lots.Remove(lot);
            Say($"Bought: {lot.Name}. You are wearing it.");
        }

        private static bool InUse(string id)
        {
            var save = EterniusSaveSystem.Current;
            return save.equippedWeaponId == id || (save.equippedGearBySlot != null && save.equippedGearBySlot.ContainsValue(id));
        }

        private void Sell(string id, string name, int price)
        {
            if (InUse(id) || !EterniusSaveSystem.Current.ownedIds.Remove(id)) return;
            Pay(-price);
            Say($"{name} went under the hammer for {price}c.");
        }

        // ---------------------------------------------------------------- the window

        private GUIStyle _title, _text, _small, _button;

        private void OnGUI()
        {
            if (!IsOpen) return;
            float k = Screen.height / 1080f;
            _title ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _text ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, wordWrap = false };
            _small ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft };
            _button ??= new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
            _title.fontSize = Mathf.RoundToInt(30f * k);
            _text.fontSize = Mathf.RoundToInt(19f * k);
            _small.fontSize = Mathf.RoundToInt(15f * k);
            _button.fontSize = Mathf.RoundToInt(16f * k);
            var gold = new Color(1f, 0.83f, 0.35f);

            var win = new Rect(Screen.width * 0.5f - 480f * k, Screen.height * 0.5f - 370f * k, 960f * k, 740f * k);
            Fill(new Rect(win.x - 3f, win.y - 3f, win.width + 6f, win.height + 6f), new Color(0.72f, 0.55f, 0.2f));
            Fill(win, new Color(0.08f, 0.05f, 0.09f, 0.98f));
            Text(new Rect(win.x, win.y + 12f * k, win.width, 40f * k), "THE AURELHOLD AUCTION HOUSE", _title, gold);
            Text(new Rect(win.x + 30f * k, win.y + 62f * k, 300f * k, 30f * k), $"Your coins: {EterniusSaveSystem.Current.coins}", _text, gold);
            if (GUI.Button(new Rect(win.x + 520f * k, win.y + 60f * k, 130f * k, 36f * k), "Buy", _button)) { _selling = false; _scroll = Vector2.zero; }
            if (GUI.Button(new Rect(win.x + 660f * k, win.y + 60f * k, 130f * k, 36f * k), "Sell", _button)) { _selling = true; _scroll = Vector2.zero; }
            if (GUI.Button(new Rect(win.x + 800f * k, win.y + 60f * k, 130f * k, 36f * k), "Close (X)", _button)) { _closed?.Invoke(); return; }

            var list = new Rect(win.x + 20f * k, win.y + 112f * k, win.width - 40f * k, win.height - 170f * k);
            if (_selling) SellList(list, k);
            else BuyList(list, k, gold);
            Text(new Rect(win.x + 30f * k, win.yMax - 46f * k, win.width - 60f * k, 30f * k), _note, _small, Color.white);
            GUI.color = Color.white;
        }

        private void BuyList(Rect list, float k, Color gold)
        {
            if (_lots.Count == 0) Text(new Rect(list.x + 10f, list.y, list.width, 40f * k), "Nothing under the hammer that you do not already own.", _text, Color.white);
            float y = list.y;
            foreach (var lot in _lots.ToArray())
            {
                var row = new Rect(list.x, y, list.width, 100f * k);
                y += 108f * k;
                Fill(row, lot.Leader == "You" ? new Color(0.14f, 0.22f, 0.14f) : new Color(0.15f, 0.11f, 0.2f));
                Icon(new Rect(row.x + 10f * k, row.y + 12f * k, 76f * k, 76f * k), lot.Id, lot.Icon, lot.Rarity);
                Text(new Rect(row.x + 100f * k, row.y + 8f * k, 440f * k, 30f * k), $"{lot.Name}  ({lot.Rarity})", _text, Rarity(lot.Rarity));
                Text(new Rect(row.x + 100f * k, row.y + 38f * k, 420f * k, 26f * k), $"Sold by {lot.Seller}  -  {Mathf.Max(0, Mathf.CeilToInt(lot.Ends - Time.unscaledTime))}s left", _small, new Color(0.8f, 0.78f, 0.9f));
                Text(new Rect(row.x + 100f * k, row.y + 64f * k, 420f * k, 26f * k), lot.Leader == null ? $"Opening bid {lot.Bid}c" : $"{lot.Leader} leads at {lot.Bid}c", _small, gold);
                GUI.color = Color.white;
                GUI.enabled = lot.Leader != "You" && EterniusSaveSystem.Current.coins >= NextBid(lot);
                if (GUI.Button(new Rect(row.x + 540f * k, row.y + 28f * k, 160f * k, 44f * k), lot.Leader == "You" ? "Leading" : $"Bid {NextBid(lot)}c", _button)) Bid(lot);
                GUI.enabled = EterniusSaveSystem.Current.coins >= lot.Buyout - (lot.Leader == "You" ? lot.Bid : 0);
                if (GUI.Button(new Rect(row.x + 715f * k, row.y + 28f * k, 190f * k, 44f * k), $"Buy now {lot.Buyout}c", _button)) BuyOut(lot);
                GUI.enabled = true;
            }
        }

        private void SellList(Rect list, float k)
        {
            var owned = new List<(string id, string name, string rarity, string icon, string slot, int cost)>();
            foreach (var g in Goods())
                if (g.cost > 0 && EterniusSaveSystem.IsOwned(g.id)) owned.Add(g);
            if (owned.Count == 0) { Text(new Rect(list.x + 10f, list.y, list.width, 40f * k), "You have no gear to sell.", _text, Color.white); return; }

            GUI.color = Color.white;
            _scroll = GUI.BeginScrollView(list, _scroll, new Rect(0f, 0f, list.width - 24f, owned.Count * 72f * k));
            for (int i = 0; i < owned.Count; i++)
            {
                var g = owned[i];
                var row = new Rect(0f, i * 72f * k, list.width - 24f, 66f * k);
                Fill(row, new Color(0.15f, 0.11f, 0.2f));
                Icon(new Rect(row.x + 8f * k, row.y + 6f * k, 54f * k, 54f * k), g.id, g.icon, g.rarity);
                Text(new Rect(row.x + 76f * k, row.y, 520f * k, row.height), $"{g.name}  ({g.rarity})", _text, Rarity(g.rarity));
                GUI.color = Color.white;
                int price = Mathf.RoundToInt(g.cost * 0.6f);
                GUI.enabled = !InUse(g.id);
                if (GUI.Button(new Rect(row.x + 690f * k, row.y + 12f * k, 200f * k, 42f * k), InUse(g.id) ? "Wearing it" : $"Sell for {price}c", _button)) Sell(g.id, g.name, price);
                GUI.enabled = true;
            }
            GUI.EndScrollView();
        }

        private static void Icon(Rect r, string id, string path, string rarity)
        {
            var sprite = EterniusItemIcons.Get(id, path, rarity);
            if (sprite == null) return;
            GUI.color = Color.white;
            GUI.DrawTexture(r, sprite.texture, ScaleMode.ScaleToFit);
        }

        private static Color Rarity(string rarity) => (rarity ?? "").ToLowerInvariant() switch
        {
            "legendary" => new Color(1f, 0.6f, 0.2f),
            "epic" => new Color(0.75f, 0.5f, 1f),
            "rare" => new Color(0.4f, 0.7f, 1f),
            "uncommon" => new Color(0.45f, 0.9f, 0.5f),
            _ => new Color(0.92f, 0.92f, 0.92f),
        };

        private static void Fill(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
        }

        private static void Text(Rect r, string text, GUIStyle style, Color colour)
        {
            GUI.color = colour;
            GUI.Label(r, text, style);
        }
    }
}
