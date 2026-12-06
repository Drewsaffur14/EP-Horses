using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Logger = Jotunn.Logger;
using Object = UnityEngine.Object;

namespace EngagedProductions.Horses.Stables
{
    /// <summary>
    /// The Stable build piece. Press E to open the stable menu:
    ///   - stable a tamed horse that's nearby (it's healed and kept safe with your character)
    ///   - call any stabled horse out at this stable (or any other stable)
    ///   - courier ride to another stable you built, for Coins
    /// </summary>
    internal class Stable : MonoBehaviour, Interactable
    {
        internal const string KeyHorseOwner = "EPH_Owner";
        internal const string KeyHorseOwnerName = "EPH_OwnerName";
        internal const string KeyCoat = "EPH_Coat";
        internal const float NearbyRange = 25f;

        private ZNetView _nview;
        private Piece _piece;
        private float _nextRemember;

        public bool IsValid => _nview != null && _nview.IsValid();
        public long CreatorId => _piece != null ? _piece.GetCreator() : 0L;
        public ZDOID Id => IsValid ? _nview.GetZDO().m_uid : ZDOID.None;

        /// <summary>Where called horses appear and courier riders arrive: in front of the stall.</summary>
        public Vector3 ArrivalPoint => transform.position + transform.forward * 3.2f + Vector3.up * 0.3f;

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
            _piece = GetComponent<Piece>();
        }

        private void Update()
        {
            // The builder's character remembers this stable, so courier rides can reach it from anywhere.
            if (!IsValid || Time.time < _nextRemember) return;
            _nextRemember = Time.time + 10f;
            Player p = Player.m_localPlayer;
            if (p != null && p.GetPlayerID() == CreatorId) StableData.Remember(p, Id, transform.position);
        }

        // ---------------------------------------------------------------- hover / interact

        public string GetHoverText() => Localization.instance.Localize(
            "<b>Stable</b>\n[<color=yellow><b>$KEY_Use</b></color>] Open stable");

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !IsValid || !(user is Player p) || p != Player.m_localPlayer) return false;
            if (p.GetPlayerID() == CreatorId) StableData.Remember(p, Id, transform.position);
            Ui.StableMenu.Open(this);
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;

        // ---------------------------------------------------------------- horses

        public static long HorseOwner(Character horse) =>
            horse.GetComponent<ZNetView>().GetZDO().GetLong(KeyHorseOwner, 0L);

        public static string HorseName(Character horse)
        {
            string n = horse.GetComponent<ZNetView>().GetZDO().GetString("TamedName", "");
            return string.IsNullOrEmpty(n) ? "Horse" : n;
        }

        public static bool IsSaddled(Character horse) =>
            horse.GetComponent<ZNetView>().GetZDO().GetBool("HaveSaddle", false);

        /// <summary>Tamed EP horses near this stable that the player may stable (theirs, or unclaimed).</summary>
        public List<Character> NearbyHorses(Player p)
        {
            return Character.GetAllCharacters()
                .Where(c => c != null && !c.IsDead() && c.IsTamed() && c.GetComponent<HorseVisual>() != null
                            && c.GetComponent<ZNetView>().IsValid()
                            && Vector3.Distance(c.transform.position, transform.position) <= NearbyRange)
                .Where(c => { long o = HorseOwner(c); return o == 0L || o == p.GetPlayerID(); })
                .OrderBy(c => Vector3.Distance(c.transform.position, transform.position))
                .ToList();
        }

        public string StableHorse(Player p, Character horse)
        {
            List<StabledHorse> list = StableData.Horses(p);
            if (list.Count >= StableData.MaxStabled) return $"Your stable is full ({StableData.MaxStabled} horses).";
            if (Player.GetAllPlayers().Any(o => o.IsRiding() && Vector3.Distance(o.transform.position, horse.transform.position) < 3.5f))
                return "Someone is riding that horse.";

            ZNetView view = horse.GetComponent<ZNetView>();
            ZDO zdo = view.GetZDO();
            var record = new StabledHorse
            {
                Name = HorseName(horse),
                Coat = zdo.GetInt(KeyCoat, HorseVisual.DefaultCoat(zdo)),
                Saddled = IsSaddled(horse)
            };

            view.ClaimOwnership();
            ZNetScene.instance.Destroy(horse.gameObject);

            list.Add(record);
            StableData.SetHorses(p, list);
            return $"{record.Name} is resting in your stable.";
        }

        public string CallHorse(Player p, int index)
        {
            List<StabledHorse> list = StableData.Horses(p);
            if (index < 0 || index >= list.Count) return "That horse isn't in your stable.";
            GameObject prefab = ZNetScene.instance.GetPrefab(HorseContent.HorsePrefab);
            if (prefab == null) return "Horses aren't loaded (see the BepInEx log).";

            StabledHorse h = list[index];
            Quaternion facing = Quaternion.LookRotation(-transform.forward, Vector3.up);
            GameObject go = Object.Instantiate(prefab, ArrivalPoint, facing);
            try { SetUpCalledHorse(go, p, h); }
            catch (System.Exception e) { Logger.LogWarning($"Stable: couldn't restore every horse detail: {e.Message}"); }

            list.RemoveAt(index);
            StableData.SetHorses(p, list);
            return $"{h.Name} is ready outside the stable.";
        }

        private static void SetUpCalledHorse(GameObject go, Player p, StabledHorse h)
        {
            ZNetView view = go.GetComponent<ZNetView>();
            ZDO zdo = view.GetZDO();
            zdo.Set(KeyCoat, h.Coat);
            zdo.Set(KeyHorseOwner, p.GetPlayerID());
            zdo.Set(KeyHorseOwnerName, p.GetPlayerName());
            if (!string.IsNullOrEmpty(h.Name) && h.Name != "Horse") zdo.Set("TamedName", h.Name);
            go.GetComponent<Character>().SetTamed(true);
            if (h.Saddled)
            {
                zdo.Set("HaveSaddle", true);
                view.InvokeRPC(ZNetView.Everybody, "SetSaddle", true);
            }
            go.GetComponent<HorseVisual>()?.ApplyCoat();
        }

        /// <summary>Marks a horse as this player's (first come, first served).</summary>
        public static void Claim(Character horse, Player p)
        {
            ZNetView view = horse.GetComponent<ZNetView>();
            if (!view.IsValid() || HorseOwner(horse) != 0L) return;
            view.ClaimOwnership();
            view.GetZDO().Set(KeyHorseOwner, p.GetPlayerID());
            view.GetZDO().Set(KeyHorseOwnerName, p.GetPlayerName());
        }

        // ---------------------------------------------------------------- courier

        public string Courier(Player p, KnownStable target)
        {
            int cost = Plugin.CourierCost.Value;
            if (!p.IsTeleportable(false))
                return "Ore and metal can't travel by courier. Leave them behind or haul them by cart.";
            if ((target.Pos - transform.position).magnitude < 20f) return "You're already there.";
            if (Coins.Count(p) < cost) return $"The courier costs {cost} Coins.";
            Coins.Take(p, cost);

            Vector3 back = (transform.position - target.Pos);
            back.y = 0f;
            Vector3 arrive = target.Pos + (back.sqrMagnitude > 0.01f ? back.normalized : Vector3.forward) * 3.5f + Vector3.up * 0.5f;
            Quaternion facing = back.sqrMagnitude > 0.01f ? Quaternion.LookRotation(-back.normalized) : Quaternion.identity;
            p.TeleportTo(arrive, facing, true);
            return $"Riding to {target.Name}...";
        }
    }
}
