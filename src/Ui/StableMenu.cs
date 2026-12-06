using System.Collections.Generic;
using System.Reflection;
using EngagedProductions.Horses.Stables;
using HarmonyLib;
using UnityEngine;
using Logger = Jotunn.Logger;

namespace EngagedProductions.Horses.Ui
{
    /// <summary>The stable window, in Engaged Productions colors.</summary>
    internal class StableMenu : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        private static StableMenu _instance;

        private const int WindowId = 0x45504853;
        private Rect _window = new Rect(0, 0, 560, 680);
        private bool _centered;
        private Stable _stable;
        private Vector2 _scroll;
        private string _status = "";
        private int _renaming = -1;
        private string _renameText = "";

        private void Awake() => _instance = this;

        public static void Open(Stable stable)
        {
            if (_instance == null) return;
            _instance._stable = stable;
            _instance._status = "";
            _instance._renaming = -1;
            IsOpen = true;
        }

        private void Close()
        {
            IsOpen = false;
            _stable = null;
            GUIUtility.keyboardControl = 0;
        }

        private void Update()
        {
            if (!IsOpen) return;
            Player p = Player.m_localPlayer;
            if (p == null || _stable == null || !_stable.IsValid ||
                Vector3.Distance(p.transform.position, _stable.transform.position) > 8f || Input.GetKeyDown(KeyCode.Escape))
                Close();
        }

        private void OnGUI()
        {
            if (!IsOpen) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            EpStyle.Ensure();
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), EpStyle.DimTex);
            if (!_centered)
            {
                _window.x = (Screen.width - _window.width) / 2f;
                _window.y = (Screen.height - _window.height) / 2f;
                _centered = true;
            }
            _window = GUILayout.Window(WindowId, _window, Draw, GUIContent.none, EpStyle.Window);
        }

        private void Draw(int id)
        {
            Player p = Player.m_localPlayer;
            if (p == null || _stable == null) return;

            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label("ENGAGED PRODUCTIONS", EpStyle.Brand);
            GUILayout.Label("STABLE", EpStyle.Title);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("X", EpStyle.Secondary, GUILayout.Width(40), GUILayout.Height(36))) Close();
            GUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_status))
            {
                GUILayout.Space(6);
                GUILayout.Label(_status, EpStyle.Status);
            }

            _scroll = GUILayout.BeginScrollView(_scroll, GUIStyle.none, GUIStyle.none, GUILayout.ExpandHeight(true));

            // ------------------------------------------------ horses outside
            List<Character> nearby = _stable.NearbyHorses(p);
            GUILayout.Label("HORSES NEARBY", EpStyle.Section);
            if (nearby.Count == 0)
                GUILayout.Label("Bring a tamed horse within 25 m of the stable to put it up.", EpStyle.Small);
            foreach (Character horse in nearby)
            {
                GUILayout.BeginHorizontal(EpStyle.Row);
                GUILayout.BeginVertical();
                GUILayout.Label(Stable.HorseName(horse), Bold());
                long owner = Stable.HorseOwner(horse);
                GUILayout.Label($"{(Stable.IsSaddled(horse) ? "Saddled" : "No saddle")}  -  {(owner == 0L ? "unclaimed" : "yours")}  -  " +
                                $"{Vector3.Distance(horse.transform.position, _stable.transform.position):0} m", EpStyle.Small);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                if (owner == 0L && GUILayout.Button("Claim", EpStyle.Secondary, GUILayout.Width(80), GUILayout.Height(38)))
                {
                    Stable.Claim(horse, p);
                    _status = $"{Stable.HorseName(horse)} is now yours.";
                }
                if (GUILayout.Button("Stable", EpStyle.ChoiceOn, GUILayout.Width(90), GUILayout.Height(38)))
                {
                    Stable.Claim(horse, p);
                    _status = _stable.StableHorse(p, horse);
                }
                GUILayout.EndHorizontal();
            }

            // ------------------------------------------------ horses inside
            List<StabledHorse> kept = StableData.Horses(p);
            GUILayout.Label($"IN YOUR STABLE  ({kept.Count}/{StableData.MaxStabled})", EpStyle.Section);
            if (kept.Count == 0)
                GUILayout.Label("Stabled horses are safe and healed, and can be called out at any of your stables.", EpStyle.Small);
            for (int i = 0; i < kept.Count; i++)
            {
                StabledHorse h = kept[i];
                GUILayout.BeginHorizontal(EpStyle.Row);
                if (_renaming == i)
                {
                    _renameText = GUILayout.TextField(_renameText, 20, EpStyle.Field, GUILayout.Height(36));
                    if (GUILayout.Button("Save", EpStyle.ChoiceOn, GUILayout.Width(70), GUILayout.Height(38)))
                    {
                        h.Name = string.IsNullOrWhiteSpace(_renameText) ? "Horse" : _renameText.Trim();
                        StableData.SetHorses(p, kept);
                        _renaming = -1;
                    }
                }
                else
                {
                    GUILayout.BeginVertical();
                    GUILayout.Label(h.Name, Bold());
                    GUILayout.Label(h.Saddled ? "Saddled" : "No saddle", EpStyle.Small);
                    GUILayout.EndVertical();
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Rename", EpStyle.Secondary, GUILayout.Width(90), GUILayout.Height(38)))
                    {
                        _renaming = i;
                        _renameText = h.Name;
                    }
                    if (GUILayout.Button("Call out", EpStyle.ChoiceOn, GUILayout.Width(100), GUILayout.Height(38)))
                    {
                        _status = _stable.CallHorse(p, i);
                        GUILayout.EndHorizontal();
                        break;
                    }
                }
                GUILayout.EndHorizontal();
            }

            // ------------------------------------------------ courier
            int cost = Plugin.CourierCost.Value;
            List<KnownStable> stables = StableData.Stables(p);
            stables.RemoveAll(s => s.Id == _stable.Id);
            GUILayout.Label($"COURIER  -  {cost} COINS A RIDE  (YOU HAVE {Coins.Count(p)})", EpStyle.Section);
            if (stables.Count == 0)
                GUILayout.Label("Build a second stable somewhere else, open it once, and the courier can ride you between them.", EpStyle.Small);
            foreach (KnownStable s in stables)
            {
                float km = Vector3.Distance(s.Pos, _stable.transform.position) / 1000f;
                GUILayout.BeginHorizontal(EpStyle.Row);
                GUILayout.BeginVertical();
                GUILayout.Label(s.Name, Bold());
                GUILayout.Label($"{km:0.0} km away", EpStyle.Small);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Forget", EpStyle.Danger, GUILayout.Width(80), GUILayout.Height(38)))
                {
                    List<KnownStable> all = StableData.Stables(p);
                    all.RemoveAll(x => x.Id == s.Id);
                    StableData.SetStables(p, all);
                    GUILayout.EndHorizontal();
                    break;
                }
                bool canPay = Coins.Count(p) >= cost;
                if (GUILayout.Button("Ride there", canPay ? EpStyle.Primary : EpStyle.Disabled, GUILayout.Width(120), GUILayout.Height(38)) && canPay)
                {
                    _status = _stable.Courier(p, s);
                    if (_status.StartsWith("Riding")) { Close(); GUILayout.EndHorizontal(); break; }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Label("Ore and metal can't travel by courier, same as portals.", EpStyle.Small);

            GUILayout.EndScrollView();
            GUILayout.Space(6);
            GUILayout.Label("Esc to close", new GUIStyle(EpStyle.Small) { alignment = TextAnchor.MiddleCenter });
            GUI.DragWindow(new Rect(0, 0, 10000, 70));
        }

        private static GUIStyle _bold;
        private static GUIStyle Bold() => _bold ?? (_bold = new GUIStyle(EpStyle.Value) { fontStyle = FontStyle.Bold });
    }

    /// <summary>While an EP Horses menu is open, the player and camera ignore input and the mouse is free.</summary>
    internal static class MenuInput
    {
        public static void Apply(Harmony harmony)
        {
            Patch(harmony, AccessTools.Method(typeof(PlayerController), "TakeInput"), null, nameof(BlockInput));
            Patch(harmony, AccessTools.Method(typeof(GameCamera), "UpdateMouseCapture"), nameof(MouseCapture), null);
        }

        private static void Patch(Harmony h, MethodInfo target, string prefix, string postfix)
        {
            if (target == null) { Logger.LogWarning("EP Horses: menu input patch target missing."); return; }
            h.Patch(target,
                prefix != null ? new HarmonyMethod(typeof(MenuInput), prefix) : null,
                postfix != null ? new HarmonyMethod(typeof(MenuInput), postfix) : null);
        }

        private static void BlockInput(ref bool __result)
        {
            if (StableMenu.IsOpen) __result = false;
        }

        private static bool MouseCapture()
        {
            if (!StableMenu.IsOpen) return true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return false;
        }
    }
}
