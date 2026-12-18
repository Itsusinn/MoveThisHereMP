using System;
using System.Collections.Generic;
using HarmonyLib;
using KMod;
using UnityEngine;
using System.IO;
using MoveThisHere.Dev;
using MoveThisHere.Multiplayer;
using ONI_Together_API.Networking;
using static Localization;

namespace MoveThisHere
{
    public class MoveThisHere_Patch : UserMod2
    {
        /// <summary>
        /// Registers our packets with ONI Together, if it is present. Must happen
        /// after every mod is loaded or the main mod's type may not exist yet.
        /// The API call no-ops when ONI Together is missing.
        /// </summary>
        public override void OnAllModsLoaded(Harmony harmony, IReadOnlyList<Mod> mods)
        {
            base.OnAllModsLoaded(harmony, mods);

            // Dev-only file harness, dormant unless MOVETHISHERE_TEST_DIR was set
            // before launch. Started before the multiplayer early-out so single
            // player tests work with ONI Together absent.
            DevHarness.Init();

            if (!MP.Present) return;

            try
            {
                PacketRegistryAPI.AutoRegisterAll(typeof(MoveThisHere_Patch).Assembly);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MoveThisHere/MP] packet registration failed: " + e);
            }

            // Take over ONI Together's BuildPacket for hauling points so a cell
            // shared with another building is not rejected by its validation.
            BuildPacketPatch.Apply(harmony);
            BuildTool_HaulingPointPlacement_Patch.PatchMultiplayerPostfix(harmony);
            HaulingPointRenamePatch.Apply(harmony);
            // Keep HaulingPointStatePacket the only writer of the capacity slider;
            // ONI Together's generic slider path duplicates it (see the patch file).
            HaulingPointSliderPatch.Apply(harmony);
            // Our removal is addressed by cell + name; ONI Together's cell + layer
            // deconstruct broadcast deletes the wrong marker on a stacked cell.
            UpstreamDeconstructPatch.Apply(harmony);
            // Contents are sent as a whole marker state; the per-item packet is dropped
            // on receivers whenever it arrives before the item's spawn packet.
            UpstreamStoragePatch.Apply(harmony);

            // Item identity and drop snapshots need the game and ONI Together's
            // internal NetworkIdentity. Without them the old contents path still runs.
            ItemSync.NetIds = NetworkIdentitySync.TryCreate();
            if (ItemSync.NetIds != null)
            {
                ItemSync.CaptureCell = ItemDropSync.CaptureCellItems;
                ItemSync.ApplyDropped = ItemDropSync.ApplyDroppedItems;
            }

            StorageSync.Init();
        }

        [HarmonyPatch(typeof(Localization), "Initialize")]
        public class Localization_Initialize_Patch
        {
            private static readonly string ModPath = GetModPath();

            public static void Postfix()
            {
                RegisterForTranslation(typeof(STRINGS));
                GenerateStringsTemplate(typeof(STRINGS), Path.Combine(Manager.GetDirectory(), "strings_templates"));
                LoadStrings();
                LocString.CreateLocStringKeys(typeof(STRINGS), null);
            }

            private static void LoadStrings()
            {
                string localeCode = GetLocale()?.Code;
                if (string.IsNullOrEmpty(localeCode))
                    return;

                string path = Path.Combine(ModPath, "locales", localeCode + ".po");
                if (File.Exists(path))
                    OverloadStrings(LoadStringsFile(path, false));
            }

            private static string GetModPath()
            {
                var assembly = typeof(Localization_Initialize_Patch).Assembly;
                return Path.GetDirectoryName(assembly.Location);
            }
        }
        

        [HarmonyPatch(typeof(GeneratedBuildings))]
        [HarmonyPatch(nameof(GeneratedBuildings.LoadGeneratedBuildings))]
        public static class GeneratedBuildings_LoadGeneratedBuildings_Patch
        {
            public static void Prefix()
            {
                Utils.AddPlan("Base", "storage", HaulingPointConfig.Id, "StorageLocker");
            }
        }

        [HarmonyPatch(typeof(ProductInfoScreen))]
        [HarmonyPatch(nameof(ProductInfoScreen.SetMaterials))]
        public static class ProductInfoScreen_SetMaterials_Patch
        {
            public static void Postfix(BuildingDef def, ref ProductInfoScreen __instance)
            {
                if (def.name == "HaulingPoint")
                {
                    __instance.materialSelectionPanel.gameObject.SetActive(false); //remove material selector since no materials
                }
            }
        }

        [HarmonyPatch(typeof(PlanScreen))]
        [HarmonyPatch(nameof(PlanScreen.OnSelectBuilding))]
        public static class PlanScreen_OnSelectBuilding_Patch
        {
            public static void Postfix(GameObject button_go, BuildingDef def, string facadeID)
            {
                if (def == null) return;
                if (def.PrefabID != HaulingPointConfig.Id) return;
                if (button_go == null) return;

                var elements = new List<Tag> { SimHashes.Unobtanium.CreateTag() };
                BuildTool.Instance.Activate(def, elements, facadeID);
            }
        }

        [HarmonyPatch(typeof(ResourceRemainingDisplayScreen))]
        [HarmonyPatch(nameof(ResourceRemainingDisplayScreen.GetString))]
        public static class ResourceRemainingDisplayScreen_Patch
        {
            public static string Postfix(string __result, Recipe ___currentRecipe)
            {
                if (___currentRecipe.Ingredients[0].amount == 1f)
                {
                    if (BuildTool.Instance.GetComponent<BuildToolHoverTextCard>().currentDef.name == "HaulingPoint")
                    {
                        __result = STRINGS.BUILDINGS.PREFABS.HAULINGPOINT.NO_RESOURCES_REQUIRED;
                    }
                }
                return __result;
            }
        }

        [HarmonyPatch(typeof(BuildingDef))]
        [HarmonyPatch(nameof(BuildingDef.Instantiate))]
        public static class BuildingDef_Instantiate_Patch
        {
            public static bool Prefix(Vector3 pos, Orientation orientation, IList<Tag> selected_elements, int layer, BuildingDef __instance, ref GameObject __result)
            {
                if (__instance.PrefabID != HaulingPointConfig.Id)
                {
                    return true;
                }
                else
                {
                    selected_elements[0] = TagManager.Create("Vacuum");
					__result = __instance.Build(Grid.PosToCell(pos), orientation, null, selected_elements, 293.15f, playsound: false, GameClock.Instance.GetTime());
					return false;
                }
            }

            /// <summary>
            /// Lets the multiplayer placement filter distinguish a queued build or
            /// tile replacement from a repeated TryBuild call that placed nothing.
            /// </summary>
            public static void Postfix(GameObject __result)
            {
                if (__result != null) BuildTool_HaulingPointPlacement_Patch.NoteInstantiated();
            }
        }
    }

    public static class Utils
    {
        //public static void AddBuildingStrings(string buildingId, string name, string description, string effect)
        //{
        //    Strings.Add($"STRINGS.BUILDINGS.PREFABS.{buildingId.ToUpperInvariant()}.NAME", UI.FormatAsLink(name, buildingId));
        //    Strings.Add($"STRINGS.BUILDINGS.PREFABS.{buildingId.ToUpperInvariant()}.DESC", description);
        //    Strings.Add($"STRINGS.BUILDINGS.PREFABS.{buildingId.ToUpperInvariant()}.EFFECT", effect);
        //}

        public static void AddPlan(HashedString category, string subcategory, string idBuilding, string addAfter = null)
        {
            Debug.Log("Adding " + idBuilding + " to category " + category);

            // Newer game builds only show a building in the plan screen when it is
            // also listed in the subcategory table; PLANORDER alone is not enough.
            var sorting = TUNING.BUILDINGS.PLANSUBCATEGORYSORTING;
            if (sorting != null && !sorting.ContainsKey(idBuilding))
                sorting.Add(idBuilding, subcategory);
            foreach (PlanScreen.PlanInfo menu in TUNING.BUILDINGS.PLANORDER)
            {
                if (menu.category == category)
                {
                    AddPlanToCategory(menu, subcategory, idBuilding, addAfter);
                    return;
                }
            }

            Debug.Log($"Unknown build menu category: ${category}");
        }

        private static void AddPlanToCategory(PlanScreen.PlanInfo menu, string subcategory, string idBuilding, string addAfter = null)
        {
            List<KeyValuePair<string, string>> data = menu.buildingAndSubcategoryData;
            if (data != null)
            {
                if (addAfter == null)
                {
                    data.Add(new KeyValuePair<string, string>(idBuilding, subcategory));
                }
                else
                {
                    int index = data.IndexOf(new KeyValuePair<string, string>(addAfter, subcategory));
                    if (index == -1)
                    {
                        Debug.Log($"Could not find building {subcategory}/{addAfter} to add {idBuilding} after. Adding at the end !");
                        data.Add(new KeyValuePair<string, string>(idBuilding, subcategory));
                        return;
                    }
                    data.Insert(index + 1, new KeyValuePair<string, string>(idBuilding, subcategory));
                }
            }
        }
    }
}
