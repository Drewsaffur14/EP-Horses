using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace EngagedProductions.Horses
{
    /// <summary>
    /// Lets a tamed horse pull a cart/wagon. Uses Valheim's own cart physics (Vagon) but hooks it
    /// to the horse instead of the player. The hitched horse is stored on the cart so the hitch
    /// survives relogs and follows whoever owns (rides) the horse.
    /// </summary>
    internal class HorseHitch : MonoBehaviour
    {
        public string m_displayName = "Horse Cart";
        public Vector3 m_hitchOffset = new Vector3(0f, 0.8f, -1.75f);

        private const string KeyU = "EPH_HorseU", KeyI = "EPH_HorseI";
        private const float HitchRange = 7f;

        private static readonly List<HorseHitch> Instances = new List<HorseHitch>();
        private static readonly System.Reflection.MethodInfo AttachTo = AccessTools.Method(typeof(Vagon), "AttachTo");
        private static readonly System.Reflection.MethodInfo Detach = AccessTools.Method(typeof(Vagon), "Detach");
        private static readonly System.Reflection.FieldInfo JoinField = AccessTools.Field(typeof(Vagon), "m_attachJoin");

        private ZNetView _nview;
        private Vagon _vagon;

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
            _vagon = GetComponent<Vagon>();
            Instances.Add(this);
        }

        private void OnDestroy() => Instances.Remove(this);

        // ------------------------------------------------------------ state

        private ZDOID HorseId
        {
            get
            {
                if (_nview == null || !_nview.IsValid()) return ZDOID.None;
                long u = _nview.GetZDO().GetLong(KeyU, 0L);
                long i = _nview.GetZDO().GetLong(KeyI, 0L);
                return u == 0L && i == 0L ? ZDOID.None : new ZDOID(u, (uint)i);
            }
            set
            {
                _nview.GetZDO().Set(KeyU, value.UserID);
                _nview.GetZDO().Set(KeyI, (long)value.ID);
            }
        }

        public bool IsHitched => HorseId != ZDOID.None;

        private ConfigurableJoint Joint => JoinField?.GetValue(_vagon) as ConfigurableJoint;

        // ------------------------------------------------------------ player interaction (routed here from Vagon by VagonPatches)

        public bool Interact(Humanoid user)
        {
            if (_nview == null || !_nview.IsValid() || !(user is Player player)) return false;

            if (IsHitched)
            {
                _nview.ClaimOwnership();
                HorseId = ZDOID.None;
                DetachNow();
                player.Message(MessageHud.MessageType.Center, $"{m_displayName} unhitched");
                return true;
            }

            Character horse = FindHorse();
            if (horse == null)
            {
                player.Message(MessageHud.MessageType.Center, "Bring a tamed horse close to hitch it");
                return true;
            }

            _nview.ClaimOwnership();
            ZNetView horseView = horse.GetComponent<ZNetView>();
            HorseId = horseView.GetZDO().m_uid;
            player.Message(MessageHud.MessageType.Center, $"{m_displayName} hitched");
            return true;
        }

        public string GetHoverText()
        {
            string action = IsHitched ? "Unhitch horse" : "Hitch horse";
            return $"{m_displayName}\n[<color=yellow><b>$KEY_Use</b></color>] {action}";
        }

        public string GetHoverName() => m_displayName;

        private Character FindHorse()
        {
            Character best = null;
            float bestDist = HitchRange;
            foreach (Character c in Character.GetAllCharacters())
            {
                if (c == null || c.IsDead() || !c.IsTamed() || c.GetComponent<HorseVisual>() == null) continue;
                float d = Vector3.Distance(c.transform.position, transform.position);
                if (d >= bestDist) continue;
                ZDOID id = c.GetComponent<ZNetView>().GetZDO().m_uid;
                if (Instances.Exists(h => h != this && h.HorseId == id)) continue; // already pulling something
                best = c; bestDist = d;
            }
            return best;
        }

        // ------------------------------------------------------------ keeping the joint in sync

        private void FixedUpdate()
        {
            if (_nview == null || !_nview.IsValid() || _vagon == null) return;

            if (!_nview.IsOwner())
            {
                if (Joint != null) DetachNow();
                return;
            }

            ZDOID id = HorseId;
            if (id == ZDOID.None)
            {
                if (Joint != null && Joint.connectedBody != null && Joint.connectedBody.GetComponent<HorseVisual>() != null) DetachNow();
                return;
            }

            GameObject horse = ZNetScene.instance != null ? ZNetScene.instance.FindInstance(id) : null;
            if (horse == null)
            {
                if (Joint != null) DetachNow();
                if (ZDOMan.instance != null && ZDOMan.instance.GetZDO(id) == null) HorseId = ZDOID.None; // horse stabled or dead
                return;
            }

            // Whoever controls the horse (usually its rider) must also simulate the cart.
            long horseOwner = horse.GetComponent<ZNetView>().GetZDO().GetOwner();
            if (horseOwner != 0L && horseOwner != ZDOMan.GetSessionID())
            {
                DetachNow();
                _nview.GetZDO().SetOwner(horseOwner);
                return;
            }

            ConfigurableJoint joint = Joint;
            if (joint != null && joint.connectedBody != null && joint.connectedBody.gameObject == horse) return;

            Vector3 hitchPoint = horse.transform.TransformPoint(m_hitchOffset);
            Transform handle = Reflect.Get<Transform>(_vagon, "m_attachPoint");
            if (handle != null && Vector3.Distance(hitchPoint, handle.position) > 6f)
            {
                HorseId = ZDOID.None; // horse wandered off / joint snapped far away
                return;
            }

            if (joint != null) DetachNow();
            AttachTo?.Invoke(_vagon, new object[] { horse });
            joint = Joint;
            if (joint != null)
            {
                joint.autoConfigureConnectedAnchor = false;
                joint.connectedAnchor = m_hitchOffset;
            }
        }

        private void DetachNow()
        {
            if (Joint != null) Detach?.Invoke(_vagon, null);
        }
    }

    /// <summary>Horse carts use the vanilla cart component; send its E-press and hover text to the hitch.</summary>
    [HarmonyPatch(typeof(Vagon))]
    internal static class VagonPatches
    {
        [HarmonyPrefix, HarmonyPatch(nameof(Vagon.Interact))]
        private static bool Interact(Vagon __instance, Humanoid __0, bool __1, ref bool __result)
        {
            HorseHitch hitch = __instance.GetComponent<HorseHitch>();
            if (hitch == null) return true;
            __result = !__1 && hitch.Interact(__0);
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(nameof(Vagon.GetHoverText))]
        private static bool HoverText(Vagon __instance, ref string __result)
        {
            HorseHitch hitch = __instance.GetComponent<HorseHitch>();
            if (hitch == null) return true;
            __result = Localization.instance.Localize(hitch.GetHoverText());
            return false;
        }
    }
}
