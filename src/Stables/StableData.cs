using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace EngagedProductions.Horses.Stables
{
    /// <summary>A horse resting in a player's stable (saved with the character, so it follows you between worlds' stables).</summary>
    internal class StabledHorse
    {
        public string Name;
        public int Coat;
        public bool Saddled;

        public string Serialize() => $"{Clean(Name)},{Coat.ToString(CultureInfo.InvariantCulture)},{(Saddled ? 1 : 0)}";

        public static StabledHorse Parse(string s)
        {
            string[] p = s.Split(',');
            if (p.Length < 3) return null;
            int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int coat);
            return new StabledHorse { Name = p[0], Coat = coat, Saddled = p[2] == "1" };
        }

        private static string Clean(string s) => (s ?? "").Replace(",", " ").Replace(";", " ").Replace("|", " ");
    }

    /// <summary>A stable the player built, remembered for courier rides.</summary>
    internal class KnownStable
    {
        public ZDOID Id;
        public Vector3 Pos;
        public string Name;

        public string Serialize() => string.Join(",",
            Id.UserID.ToString(CultureInfo.InvariantCulture), Id.ID.ToString(CultureInfo.InvariantCulture),
            F(Pos.x), F(Pos.y), F(Pos.z), (Name ?? "Stable").Replace(",", " ").Replace(";", " "));

        public static KnownStable Parse(string s)
        {
            string[] p = s.Split(',');
            if (p.Length < 6) return null;
            if (!long.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out long u)) return null;
            if (!uint.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out uint i)) return null;
            return new KnownStable
            {
                Id = new ZDOID(u, i),
                Pos = new Vector3(P(p[2]), P(p[3]), P(p[4])),
                Name = p[5]
            };
        }

        private static string F(float f) => f.ToString("0.##", CultureInfo.InvariantCulture);
        private static float P(string s) { float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float f); return f; }
    }

    /// <summary>Reads and writes the stable lists in the player's saved custom data.</summary>
    internal static class StableData
    {
        public const int MaxStabled = 6;
        private const string HorsesKey = "EPH_StableHorses";
        private const string StablesKey = "EPH_Stables";

        // If a Valheim update removes Player.m_customData, keep things working for this session.
        private static readonly Dictionary<string, string> Fallback = new Dictionary<string, string>();

        private static Dictionary<string, string> Store(Player p) =>
            Reflect.Get<Dictionary<string, string>>(p, "m_customData") ?? Fallback;

        public static List<StabledHorse> Horses(Player p) =>
            Read(p, HorsesKey).Select(StabledHorse.Parse).Where(h => h != null).ToList();

        public static void SetHorses(Player p, List<StabledHorse> list) =>
            Write(p, HorsesKey, list.Select(h => h.Serialize()));

        public static List<KnownStable> Stables(Player p) =>
            Read(p, StablesKey).Select(KnownStable.Parse).Where(s => s != null).ToList();

        public static void SetStables(Player p, List<KnownStable> list) =>
            Write(p, StablesKey, list.Select(s => s.Serialize()));

        public static void Remember(Player p, ZDOID id, Vector3 pos)
        {
            List<KnownStable> list = Stables(p);
            KnownStable existing = list.FirstOrDefault(s => s.Id == id);
            if (existing != null)
            {
                if ((existing.Pos - pos).sqrMagnitude < 0.25f) return;
                existing.Pos = pos;
            }
            else list.Add(new KnownStable { Id = id, Pos = pos, Name = $"Stable {list.Count + 1}" });
            SetStables(p, list);
        }

        private static IEnumerable<string> Read(Player p, string key)
        {
            if (p == null || !Store(p).TryGetValue(key, out string raw) || string.IsNullOrEmpty(raw)) return Enumerable.Empty<string>();
            return raw.Split(';').Where(s => s.Length > 0);
        }

        private static void Write(Player p, string key, IEnumerable<string> items)
        {
            if (p == null) return;
            Store(p)[key] = string.Join(";", items);
        }
    }

    internal static class Coins
    {
        private static string _name;

        private static string SharedName
        {
            get
            {
                if (_name != null) return _name;
                GameObject coin = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab("Coins") : null;
                _name = coin != null ? coin.GetComponent<ItemDrop>().m_itemData.m_shared.m_name : "$item_coins";
                return _name;
            }
        }

        public static int Count(Player p) => p.GetInventory().CountItems(SharedName);

        public static bool Take(Player p, int amount)
        {
            if (amount <= 0) return true;
            if (Count(p) < amount) return false;
            p.GetInventory().RemoveItem(SharedName, amount);
            return true;
        }
    }
}
