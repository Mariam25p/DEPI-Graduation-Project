using System;
using System.Collections.Generic;
using UnityEngine;

namespace ForestEscape
{
    public class ItemData
    {
        public string id, name, description, icon;
        public bool usable;
        public bool supply; // part of the camp supplies checklist
        public ItemData(string id, string name, string icon, string description, bool usable, bool supply)
        { this.id = id; this.name = name; this.icon = icon; this.description = description; this.usable = usable; this.supply = supply; }
    }

    public static class ItemDB
    {
        public static readonly List<ItemData> All = new List<ItemData>
        {
            new ItemData("map", "Ancient Map", "icon_map",
                "A weathered map of the woods. A faded trail leads north to a strange gate. Shows how far you are from your destination.\n<i>Use: open the map (M).</i>", true, true),
            new ItemData("compass", "Brass Compass", "icon_compass",
                "Its needle trembles, as if something in the forest pulls at it.\n<i>Use: show or hide the compass bar.</i>", true, true),
            new ItemData("lantern", "Oil Lantern", "icon_lantern",
                "A sturdy camp lantern, still half full of oil. Lights the darker corners of the woods.\n<i>Use: toggle the light (F).</i>", true, true),
            new ItemData("backpack", "Traveler's Backpack", "icon_backpack",
                "Someone left in a hurry. Now you can carry everything you find.", false, true),
            new ItemData("tent", "Folding Tent", "icon_tent",
                "A light tent for the long journey ahead.", false, true),
            new ItemData("key", "Key of the Four Guardians", "icon_key",
                "Forged from wind, water, earth and fire. One of the keys that will open the final door.", false, false),
        };

        public static ItemData Get(string id) => All.Find(i => i.id == id);
        public static int SupplyCount { get { int c = 0; foreach (var i in All) if (i.supply) c++; return c; } }
    }

    public class Inventory : MonoBehaviour
    {
        public static Inventory I { get; private set; }
        public readonly List<string> Items = new List<string>();
        public event Action<ItemData> OnItemAdded;
        public event Action<ItemData> OnItemUsed;

        [Tooltip("Items the player already carries when this scene starts (no pop-up), e.g. map and compass on the trail.")]
        public string[] startingItems = new string[0];

        void Awake()
        {
            I = this;
            foreach (var id in startingItems)
                if (!string.IsNullOrEmpty(id) && !Has(id) && ItemDB.Get(id) != null) Items.Add(id);
        }

        public bool Has(string id) => Items.Contains(id);

        public int SuppliesCollected
        {
            get { int c = 0; foreach (var id in Items) { var d = ItemDB.Get(id); if (d != null && d.supply) c++; } return c; }
        }

        public bool AllSuppliesCollected => SuppliesCollected >= ItemDB.SupplyCount;

        public void Add(string id)
        {
            if (Has(id)) return;
            var data = ItemDB.Get(id);
            if (data == null) { Debug.LogWarning("Unknown item " + id); return; }
            Items.Add(id);
            OnItemAdded?.Invoke(data);
            QuestManager.I?.Notify("item:" + id);
        }

        public void Use(string id)
        {
            if (!Has(id)) return;
            var data = ItemDB.Get(id);
            switch (id)
            {
                case "lantern":
                    var lantern = FindFirstObjectByType<PlayerLantern>();
                    if (lantern) lantern.Toggle();
                    break;
                case "map":
                    GameUI.I?.OpenMap();
                    break;
                case "compass":
                    GameUI.I?.ToggleCompass();
                    break;
            }
            OnItemUsed?.Invoke(data);
        }
    }
}
