using System;
using System.Collections.Generic;
using System.Linq;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using Logger = Jotunn.Logger;
using Object = UnityEngine.Object;

namespace EngagedProductions.Horses
{
    /// <summary>
    /// Builds everything EP Horses adds once Valheim's prefabs are loaded:
    ///   EP_Horse       - a copy of the lox (so taming, saddling, riding and networking are Valheim's own,
    ///                    proven code) with the lox body swapped for the code-built horse
    ///   EP_SaddleHorse - Horse Saddle item (Workbench)
    ///   EP_HorseCart   - storage cart a horse pulls
    ///   EP_HorseWagon  - wagon with 4 passenger seats (plus a little storage) a horse pulls
    /// </summary>
    internal static class HorseContent
    {
        public const string HorsePrefab = "EP_Horse";
        public const string SaddleItem = "EP_SaddleHorse";
        public const string CartPiece = "EP_HorseCart";
        public const string WagonPiece = "EP_HorseWagon";

        private static Material _shaderSource;

        public static void Create()
        {
            try
            {
                ItemDrop saddle = CreateSaddle();
                CreateHorse(saddle);
                CreatePullable(CartPiece, wagon: false);
                CreatePullable(WagonPiece, wagon: true);
                Stables.StablePiece.Register();
            }
            catch (Exception e)
            {
                Logger.LogError($"EP Horses failed to build its content: {e}");
            }
            finally
            {
                PrefabManager.OnVanillaPrefabsAvailable -= Create;
            }
        }

        // ================================================================ saddle item

        private static ItemDrop CreateSaddle()
        {
            var item = new CustomItem(SaddleItem, "SaddleLox", new ItemConfig
            {
                Name = "Horse Saddle",
                Description = "A leather saddle for a tamed horse. Use it on your horse (hotbar key while looking at it), then press E on the saddle to ride.",
                CraftingStation = "piece_workbench",
                Requirements = new[]
                {
                    new RequirementConfig("LeatherScraps", 10, 0, true),
                    new RequirementConfig("DeerHide", 4, 0, true),
                    new RequirementConfig("Bronze", 2, 0, true)
                }
            });
            ItemManager.Instance.AddItem(item);
            return item.ItemDrop;
        }

        // ================================================================ horse

        private static void CreateHorse(ItemDrop saddleItem)
        {
            if (PrefabManager.Instance.GetPrefab("Lox") == null) { Logger.LogError("EP Horses: vanilla 'Lox' not found."); return; }

            GameObject horse = PrefabManager.Instance.CreateClonedPrefab(HorsePrefab, "Lox");

            // Grab the lox's creature shader before removing the lox body.
            SkinnedMeshRenderer loxSkin = horse.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault();
            _shaderSource = loxSkin != null ? loxSkin.sharedMaterial : null;
            var mats = MakeMaterials();

            // --- remove the lox's looks and hitboxes (its skeleton keeps running invisibly for Valheim's animation code)
            foreach (LODGroup lod in horse.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(lod);
            foreach (Renderer r in horse.GetComponentsInChildren<Renderer>(true)) Object.DestroyImmediate(r);
            foreach (Collider c in horse.GetComponentsInChildren<Collider>(true))
                if (c.gameObject != horse) Object.DestroyImmediate(c);

            // --- our horse
            Transform model = HorseModel.Build(horse.transform, mats);
            horse.AddComponent<HorseVisual>();

            var capsule = horse.GetComponent<CapsuleCollider>();
            if (capsule != null)
            {
                capsule.direction = 1;
                capsule.radius = 0.55f;
                capsule.height = 2.1f;
                capsule.center = new Vector3(0f, 1.05f, 0f);
            }

            // --- body & stats
            Character body = horse.GetComponent<Character>();
            body.m_name = "Horse";
            body.m_faction = Character.Faction.AnimalsVeg;
            body.m_health = Plugin.HorseHealth.Value;
            body.m_walkSpeed = Plugin.WalkSpeed.Value;
            body.m_speed = Plugin.TrotSpeed.Value;
            body.m_runSpeed = Plugin.GallopSpeed.Value;
            body.m_eye = model.Find("Body/Neck/Head/Eye");
            RemoveRagdoll(body.m_deathEffects);
            GameObject deer = PrefabManager.Instance.GetPrefab("Deer");
            Character deerChar = deer != null ? deer.GetComponent<Character>() : null;
            if (deerChar != null) body.m_hitEffects = deerChar.m_hitEffects; // no lox bellowing

            // --- brain: lox AI (calm, tameable); eats horse food, runs when hurt
            MonsterAI ai = horse.GetComponent<MonsterAI>();
            ai.m_enableHuntPlayer = false;
            ai.m_consumeItems = HorseFood();
            Reflect.Set(ai, "m_idleSound", new EffectList());
            Reflect.Set(ai, "m_alertedEffects", new EffectList());
            Reflect.Set(ai, "m_fleeIfLowHealth", 0.5f);

            // --- taming
            Tameable tame = horse.GetComponent<Tameable>();
            tame.m_tamingTime = Plugin.TamingMinutes.Value * 60f;
            tame.m_commandable = true;
            Reflect.Set(tame, "m_saddleItem", saddleItem);

            // --- saddle: move the lox's saddle logic onto our horse's back and give it our saddle model
            Sadle sadle = horse.GetComponentInChildren<Sadle>(true);
            if (sadle != null)
            {
                Transform s = sadle.transform;
                bool wasActive = s.gameObject.activeSelf;
                foreach (Transform child in s.Cast<Transform>().ToList()) Object.DestroyImmediate(child.gameObject);
                s.SetParent(model.Find("Body"), false);
                s.localPosition = new Vector3(0f, 1.57f, 0.05f) - new Vector3(0f, 1.22f, 0f);
                s.localRotation = Quaternion.identity;
                s.localScale = Vector3.one;

                Reflect.Set(sadle, "m_attachPoint", HorseModel.BuildSaddle(s, mats));
                var grab = s.gameObject.AddComponent<BoxCollider>();
                grab.center = new Vector3(0f, 0.05f, 0f);
                grab.size = new Vector3(0.8f, 0.3f, 0.8f);
                s.gameObject.SetActive(wasActive);
            }
            else Logger.LogWarning("EP Horses: lox saddle not found; horses can't be ridden.");

            // --- drops: a horse, not a lox
            CharacterDrop drops = horse.GetComponent<CharacterDrop>();
            if (drops != null)
            {
                drops.m_drops = new List<CharacterDrop.Drop>();
                AddDrop(drops, "RawMeat", 2, 4);
                AddDrop(drops, "DeerHide", 2, 3);
                AddDrop(drops, "LeatherScraps", 1, 3);
            }

            var creature = new CustomCreature(horse, false, new CreatureConfig
            {
                SpawnConfigs = new[]
                {
                    new SpawnConfig
                    {
                        Name = "EP_HorseWild",
                        Biome = Heightmap.Biome.Meadows | Heightmap.Biome.Plains,
                        SpawnChance = 25f,
                        SpawnInterval = 500f,
                        MaxSpawned = Plugin.MaxWildPerArea.Value,
                        MinGroupSize = 1,
                        MaxGroupSize = 3,
                        MinAltitude = 1f
                    }
                }
            });
            CreatureManager.Instance.AddCreature(creature);
            Logger.LogInfo("EP Horses: horse registered.");
        }

        private static HorseModel.Mats MakeMaterials()
        {
            var m = new HorseModel.Mats
            {
                Coat = Solid("EP_HorseCoat", new Color(.45f, .26f, .13f)),
                Mane = Solid("EP_HorseMane", new Color(.06f, .05f, .05f)),
                Hoof = Solid("EP_HorseHoof", new Color(.12f, .11f, .10f)),
                Dark = Solid("EP_HorseDark", new Color(.05f, .04f, .04f)),
                Leather = Solid("EP_HorseLeather", new Color(.30f, .18f, .09f)),
                Blanket = Solid("EP_HorseBlanket", new Color(.40f, .85f, .10f)), // EP toxic green
                Metal = Solid("EP_HorseMetal", new Color(.35f, .35f, .37f))
            };
            HorseVisual.BaseCoat = m.Coat;
            HorseVisual.BaseMane = m.Mane;
            return m;
        }

        private static Material Solid(string name, Color color)
        {
            Material m = _shaderSource != null ? new Material(_shaderSource) : new Material(Shader.Find("Standard"));
            m.name = name;
            foreach (string prop in m.GetTexturePropertyNames()) m.SetTexture(prop, null);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            HorseVisual.Tint(m, color);
            return m;
        }

        private static void RemoveRagdoll(EffectList list)
        {
            if (list?.m_effectPrefabs == null) return;
            list.m_effectPrefabs = list.m_effectPrefabs
                .Where(e => e?.m_prefab == null || e.m_prefab.GetComponent<Ragdoll>() == null)
                .ToArray();
        }

        private static void AddDrop(CharacterDrop drops, string prefab, int min, int max)
        {
            GameObject go = PrefabManager.Instance.GetPrefab(prefab);
            if (go == null) return;
            drops.m_drops.Add(new CharacterDrop.Drop { m_prefab = go, m_amountMin = min, m_amountMax = max, m_chance = 1f, m_levelMultiplier = false });
        }

        private static List<ItemDrop> HorseFood()
        {
            var food = new List<ItemDrop>();
            foreach (string name in new[] { "Carrot", "Turnip", "Barley", "Raspberry", "Blueberries", "Cloudberry" })
            {
                GameObject go = PrefabManager.Instance.GetPrefab(name);
                ItemDrop drop = go != null ? go.GetComponent<ItemDrop>() : null;
                if (drop != null) food.Add(drop);
            }
            return food;
        }

        // ================================================================ cart & wagon

        private static void CreatePullable(string name, bool wagon)
        {
            if (PrefabManager.Instance.GetPrefab("Cart") == null) { Logger.LogError("EP Horses: vanilla 'Cart' not found."); return; }
            GameObject cart = PrefabManager.Instance.CreateClonedPrefab(name, "Cart");

            Vagon vagon = cart.GetComponent<Vagon>();
            Reflect.Set(vagon, "m_detachDistance", 4.5f);
            string display = wagon ? "Horse Wagon" : "Horse Cart";
            Reflect.Set(vagon, "m_name", display);

            HorseHitch hitch = cart.AddComponent<HorseHitch>();
            hitch.m_displayName = display;
            Vector3 handleOffset = Reflect.GetValue(vagon, "m_attachOffset", new Vector3(0f, 0.8f, 0f));
            hitch.m_hitchOffset = new Vector3(0f, Mathf.Max(0.6f, handleOffset.y), -1.75f);

            foreach (Container c in cart.GetComponentsInChildren<Container>(true))
            {
                c.m_name = display;
                if (wagon) { c.m_width = 4; c.m_height = 2; }
            }

            if (wagon) AddSeats(cart);

            var config = new PieceConfig
            {
                Name = display,
                Description = wagon
                    ? "Four seats for passengers. Stand by your tamed horse and press E on the wagon to hitch or unhitch."
                    : "A big storage cart. Stand by your tamed horse and press E on the cart to hitch or unhitch.",
                PieceTable = "Hammer",
                Category = "Misc",
                CraftingStation = "piece_workbench",
                Requirements = wagon
                    ? new[] { new RequirementConfig("FineWood", 30, 0, true), new RequirementConfig("BronzeNails", 15, 0, true),
                              new RequirementConfig("LeatherScraps", 6, 0, true) }
                    : new[] { new RequirementConfig("FineWood", 20, 0, true), new RequirementConfig("BronzeNails", 10, 0, true) }
            };
            PieceManager.Instance.AddPiece(new CustomPiece(cart, false, config));
        }

        /// <summary>Two benches and four seats (Valheim chairs: press E to sit) in the cart bed.</summary>
        private static void AddSeats(GameObject wagon)
        {
            Chair chairSrc = PrefabManager.Instance.GetPrefab("piece_chair")?.GetComponentInChildren<Chair>(true);
            Renderer wood = wagon.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault();

            // The cargo box collider tells us where the bed is.
            Container box = wagon.GetComponentInChildren<Container>(true);
            Collider boxCol = box != null ? box.GetComponent<Collider>() : null;
            Bounds bed = boxCol is BoxCollider bc
                ? new Bounds(wagon.transform.InverseTransformPoint(bc.transform.TransformPoint(bc.center)), Vector3.Scale(bc.size, bc.transform.lossyScale))
                : new Bounds(new Vector3(0f, 0.9f, -0.2f), new Vector3(1.3f, 0.6f, 1.8f));

            float seatY = bed.min.y + 0.35f;
            float sideX = bed.extents.x * 0.55f;
            float[] rows = { bed.center.z + bed.extents.z * 0.35f, bed.center.z - bed.extents.z * 0.35f };

            var benches = new MeshKit(Vector3.zero);
            foreach (float sx in new[] { -sideX, sideX })
                benches.Box(new Vector3(sx, seatY - 0.04f, bed.center.z), new Vector3(0.35f, 0.08f, bed.size.z * 0.9f));
            GameObject benchGo = MeshKit.Part(wagon.transform, Vector3.zero, "EP_Benches", benches.Build("EP_WagonBenches"),
                wood != null ? wood.sharedMaterial : null, Vector3.zero);

            int n = 0;
            foreach (float z in rows)
                foreach (float sx in new[] { -sideX, sideX })
                {
                    var seat = new GameObject("Seat" + (++n));
                    seat.layer = wagon.layer;
                    seat.transform.SetParent(wagon.transform, false);
                    seat.transform.localPosition = new Vector3(sx, seatY, z);
                    seat.transform.localRotation = Quaternion.Euler(0f, sx < 0 ? 90f : -90f, 0f); // face inward
                    var col = seat.AddComponent<BoxCollider>();
                    col.size = new Vector3(0.4f, 0.25f, 0.4f);
                    col.center = new Vector3(0f, 0.12f, 0f);

                    Chair chair = seat.AddComponent<Chair>();
                    if (chairSrc != null) Reflect.CopyComponent(chairSrc, chair, chairSrc.transform.root.gameObject, seat);
                    chair.m_name = "Wagon seat";
                    chair.m_attachPoint = seat.transform;
                }
        }
    }
}
