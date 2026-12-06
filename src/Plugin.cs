using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn;
using Jotunn.Configs;
using Jotunn.Managers;
using Jotunn.Utils;

namespace EngagedProductions.Horses
{
    /// <summary>
    /// EP Horses: tame wild horses, saddle and ride them, hitch a storage cart or a passenger wagon.
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(Main.ModGuid)]
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Patch)]
    internal class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.engagedproductions.ephorses";
        public const string PluginName = "EPHorses";
        public const string PluginVersion = "0.1.0";

        internal static ConfigEntry<float> TamingMinutes;
        internal static ConfigEntry<float> HorseHealth;
        internal static ConfigEntry<float> WalkSpeed, TrotSpeed, GallopSpeed;
        internal static ConfigEntry<int> MaxWildPerArea;

        private Harmony _harmony;

        private void Awake()
        {
            var adminOnly = new ConfigurationManagerAttributes { IsAdminOnly = true };

            TamingMinutes = Config.Bind("Horses", "TamingMinutes", 10f,
                new ConfigDescription("Minutes of feeding it takes to tame a wild horse.", new AcceptableValueRange<float>(0.5f, 60f), adminOnly));
            HorseHealth = Config.Bind("Horses", "Health", 300f,
                new ConfigDescription("Horse health.", new AcceptableValueRange<float>(50f, 5000f), adminOnly));
            WalkSpeed = Config.Bind("Horses", "WalkSpeed", 2.5f, new ConfigDescription("Walking speed (m/s).", null, adminOnly));
            TrotSpeed = Config.Bind("Horses", "TrotSpeed", 6f, new ConfigDescription("Normal riding speed (m/s).", null, adminOnly));
            GallopSpeed = Config.Bind("Horses", "GallopSpeed", 11f, new ConfigDescription("Gallop speed when sprinting (m/s).", null, adminOnly));
            MaxWildPerArea = Config.Bind("Spawning", "MaxWildPerArea", 3,
                new ConfigDescription("Most wild horses around a player at once.", new AcceptableValueRange<int>(0, 10), adminOnly));

            PrefabManager.OnVanillaPrefabsAvailable += HorseContent.Create;

            _harmony = new Harmony(PluginGuid);
            try { _harmony.PatchAll(); }
            catch (System.Exception e) { Logger.LogError($"EP Horses: a patch failed (Valheim update?): {e.Message}"); }

            Logger.LogInfo($"{PluginName} {PluginVersion} loaded.");
        }

        private void OnDestroy() => _harmony?.UnpatchSelf();
    }
}
