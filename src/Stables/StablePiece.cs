using System.Linq;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using Logger = Jotunn.Logger;
using Object = UnityEngine.Object;

namespace EngagedProductions.Horses.Stables
{
    /// <summary>
    /// Builds the Stable piece: a roofed stall with a hitching rail and a feed trough, modelled in code
    /// on top of a vanilla wooden piece (for building, damage and repair behaviour).
    /// </summary>
    internal static class StablePiece
    {
        public const string PrefabName = "EP_Stable";

        public static void Register()
        {
            GameObject src = PrefabManager.Instance.GetPrefab("piece_bench01");
            if (src == null) { Logger.LogError("EP Horses: 'piece_bench01' not found; no stables."); return; }

            GameObject stable = PrefabManager.Instance.CreateClonedPrefab(PrefabName, src);
            Material wood = stable.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.sharedMaterial).FirstOrDefault(m => m != null);

            // Drop the bench: its seat, looks and colliders.
            foreach (Chair c in stable.GetComponentsInChildren<Chair>(true)) Object.DestroyImmediate(c);
            foreach (Transform child in stable.transform.Cast<Transform>().ToList()) Object.DestroyImmediate(child.gameObject);
            foreach (Collider c in stable.GetComponents<Collider>()) Object.DestroyImmediate(c);
            foreach (Renderer r in stable.GetComponents<Renderer>()) Object.DestroyImmediate(r);
            foreach (MeshFilter f in stable.GetComponents<MeshFilter>()) Object.DestroyImmediate(f);

            GameObject visual = BuildModel(stable.transform, wood);

            WearNTear wear = stable.GetComponent<WearNTear>();
            if (wear != null)
            {
                wear.m_new = visual;
                wear.m_worn = visual;
                wear.m_broken = visual;
                wear.m_health = 800f;
            }

            stable.AddComponent<Stable>();
            stable.AddComponent<HoverText>().m_text = "Stable";

            PieceManager.Instance.AddPiece(new CustomPiece(stable, false, new PieceConfig
            {
                Name = "Stable",
                Description = "Keep your horses safe and healed, call them out at any of your stables, and hire the courier to ride between them.",
                PieceTable = "Hammer",
                Category = "Misc",
                CraftingStation = "piece_workbench",
                Requirements = new[]
                {
                    new RequirementConfig("Wood", 30, 0, true),
                    new RequirementConfig("FineWood", 10, 0, true),
                    new RequirementConfig("LeatherScraps", 4, 0, true)
                }
            }));
        }

        /// <summary>Open-front stall, about 3 m wide, 2 m deep, 2.4 m tall. +Z is the open front.</summary>
        private static GameObject BuildModel(Transform root, Material wood)
        {
            var kit = new MeshKit(Vector3.zero);
            float w = 1.5f, d = 1.0f, front = 2.1f, back = 2.4f, post = 0.16f;

            foreach (float x in new[] { -w, w })
            {
                kit.Box(new Vector3(x, front / 2f, d), new Vector3(post, front, post));
                kit.Box(new Vector3(x, back / 2f, -d), new Vector3(post, back, post));
                kit.Box(new Vector3(x, 1.0f, 0f), new Vector3(0.06f, 1.9f, 2f * d));   // side wall boards
            }
            kit.Box(new Vector3(0f, 1.1f, -d), new Vector3(2f * w, 2.0f, 0.06f));       // back wall
            kit.Box(new Vector3(0f, 1.05f, d), new Vector3(2f * w, 0.1f, 0.1f));        // hitching rail
            kit.Box(new Vector3(0f, 0.25f, -d + 0.35f), new Vector3(2f * w - 0.4f, 0.4f, 0.5f)); // feed trough
            // Sloped roof, overhanging the front.
            Vector3 a = new Vector3(0f, front + 0.05f, d + 0.4f), b = new Vector3(0f, back + 0.05f, -d - 0.2f);
            Vector3 mid = (a + b) / 2f;
            float len = Vector3.Distance(a, b);
            var roof = new MeshKit(Vector3.zero).Box(Vector3.zero, new Vector3(2f * w + 0.5f, 0.08f, len)).Build("EP_StableRoof");
            Mesh body = kit.Build("EP_Stable");

            var visual = new GameObject("New");
            visual.layer = root.gameObject.layer;
            visual.transform.SetParent(root, false);
            visual.AddComponent<MeshFilter>().sharedMesh = body;
            visual.AddComponent<MeshRenderer>().sharedMaterial = wood;
            visual.AddComponent<MeshCollider>().sharedMesh = body;

            var roofGo = new GameObject("Roof");
            roofGo.layer = root.gameObject.layer;
            roofGo.transform.SetParent(visual.transform, false);
            roofGo.transform.localPosition = mid;
            roofGo.transform.localRotation = Quaternion.LookRotation(a - b, Vector3.up);
            roofGo.AddComponent<MeshFilter>().sharedMesh = roof;
            roofGo.AddComponent<MeshRenderer>().sharedMaterial = wood;
            roofGo.AddComponent<BoxCollider>().size = new Vector3(2f * w + 0.5f, 0.08f, len);
            return visual;
        }
    }

    [HarmonyPatch(typeof(HoverText), nameof(HoverText.GetHoverText))]
    internal static class StableHoverPatch
    {
        private static void Postfix(HoverText __instance, ref string __result)
        {
            Stable s = __instance.GetComponent<Stable>();
            if (s != null) __result = s.GetHoverText();
        }
    }
}
