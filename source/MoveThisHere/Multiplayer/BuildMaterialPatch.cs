using System.Collections.Generic;
using HarmonyLib;

namespace MoveThisHere.Multiplayer
{
	// Debug and sandbox instant builds bypass Instantiate. Normalize the inputs
	// at the Build overload reached by both local and remote placements.
	[HarmonyPatch(typeof(BuildingDef), nameof(BuildingDef.Build), typeof(int), typeof(Orientation),
		typeof(Storage), typeof(IList<Tag>), typeof(float), typeof(bool), typeof(float))]
	internal static class BuildingDef_HaulingPointMaterial_Patch
	{
		public static void Prefix(BuildingDef __instance, ref IList<Tag> selected_elements, ref float temperature)
		{
			if (!MP.InSession || __instance.PrefabID != HaulingPointConfig.Id) return;

			var vacuum = TagManager.Create("Vacuum");
			if (selected_elements == null || selected_elements.Count != 1 || selected_elements[0] != vacuum)
				selected_elements = new List<Tag> { vacuum };
			temperature = 293.15f;
		}
	}
}
