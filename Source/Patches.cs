using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace AreaFilter
{
	[StaticConstructorOnStartup]
	public static class AreaFilterMod
	{
		public static readonly Texture2D FunnelTex = ContentFinder<Texture2D>.Get("AreaFilter/Filter");

		static AreaFilterMod()
		{
			var harmony = new Harmony("zirize.AreaFilter");
			harmony.PatchAll(typeof(AreaFilterMod).Assembly);
			NumbersSupport.Apply(harmony);
		}
	}

	// ---- Area order: vanilla re-sorts whenever an area is made, which would undo a manual order. ----

	[HarmonyPatch(typeof(AreaManager), "SortAreas")]
	public static class Patch_SortAreas
	{
		public static bool Prefix() => false;
	}

	// ---- More areas: vanilla allows 10 per map. ----

	[HarmonyPatch(typeof(AreaManager), nameof(AreaManager.CanMakeNewAllowed))]
	public static class Patch_AreaLimit
	{
		public const int Max = 30;

		public static bool Prefix(AreaManager __instance, ref bool __result)
		{
			__result = __instance.AllAreas.Count(a => a is Area_Allowed) < Max;
			return false;
		}
	}

	// Vanilla squeezes all areas into 273 px. Ask for enough to read the names; the table still shrinks the
	// column to what the screen allows. +1 for "Unrestricted".
	// The Animals tab uses AllowedAreaWide, whose override does not call the base method.
	[HarmonyPatch]
	public static class Patch_AreaColumnWidth
	{
		private const int WidthPerArea = 60;

		public static IEnumerable<MethodBase> TargetMethods()
		{
			yield return AccessTools.Method(typeof(PawnColumnWorker_AllowedArea), nameof(PawnColumnWorker_AllowedArea.GetOptimalWidth));
			yield return AccessTools.Method(typeof(PawnColumnWorker_AllowedAreaWide), nameof(PawnColumnWorker_AllowedAreaWide.GetOptimalWidth));
		}

		public static void Postfix(ref int __result)
		{
			if (Find.CurrentMap != null)
				__result = Mathf.Max(__result, WidthPerArea * (FilterComponent.AssignableAreas(Find.CurrentMap).Count + 1));
		}
	}

	// The button is at most 360 px wide, so in the widened column it stood at the left. Put it at the right end.
	[HarmonyPatch(typeof(PawnColumnWorker_AllowedArea), nameof(PawnColumnWorker_AllowedArea.DoHeader))]
	public static class Patch_ManageButton
	{
		public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			ConstructorInfo newRect = AccessTools.Constructor(typeof(Rect), new[] { typeof(float), typeof(float), typeof(float), typeof(float) });
			foreach (CodeInstruction code in instructions)
			{
				yield return code;
				if (!code.Is(OpCodes.Newobj, newRect)) continue;
				yield return new CodeInstruction(OpCodes.Ldarg_1);
				yield return CodeInstruction.Call(typeof(Patch_ManageButton), nameof(AlignRight));
			}
		}

		public static Rect AlignRight(Rect button, Rect header)
		{
			button.x = header.xMax - button.width;
			return button;
		}
	}

	// ---- "Manage areas" window: same window class, our contents. ----

	[HarmonyPatch(typeof(Dialog_ManageAreas), nameof(Dialog_ManageAreas.DoWindowContents))]
	public static class Patch_ManageAreas
	{
		public static bool Prefix(Rect inRect, Map ___map, Dialog_ManageAreas __instance)
		{
			if (FilterComponent.Instance == null || ___map == null) return true;
			ManageWindow.Draw(inRect, ___map, __instance);
			return false;
		}
	}

	[HarmonyPatch(typeof(Dialog_ManageAreas), nameof(Dialog_ManageAreas.InitialSize), MethodType.Getter)]
	public static class Patch_ManageAreasSize
	{
		public static void Postfix(ref Vector2 __result) => __result = ManageWindow.Size;
	}

	// ---- Work / Schedule / Assign / Mechs / Animals tabs. ----

	[HarmonyPatch]
	public static class Patch_TabPawns
	{
		public static readonly Dictionary<Type, int> HiddenCount = new Dictionary<Type, int>();

		public static IEnumerable<MethodBase> TargetMethods()
		{
			foreach (Type t in new[] { typeof(MainTabWindow_Work), typeof(MainTabWindow_Schedule), typeof(MainTabWindow_Assign), typeof(MainTabWindow_Mechs), typeof(MainTabWindow_Animals) })
				yield return AccessTools.DeclaredPropertyGetter(t, "Pawns");
		}

		public static void Postfix(MainTabWindow_PawnTable __instance, ref IEnumerable<Pawn> __result)
		{
			AreaFilterState filter = FilterComponent.Instance?.ForTab(__instance);
			HiddenCount[__instance.GetType()] = 0;
			if (filter == null || !filter.Active) return;
			List<Pawn> all = __result.ToList();
			List<Pawn> shown = all.Where(filter.Shows).ToList();
			HiddenCount[__instance.GetType()] = all.Count - shown.Count;
			__result = shown;
		}
	}

	[HarmonyPatch(typeof(MainTabWindow_PawnTable), nameof(MainTabWindow_PawnTable.DoWindowContents))]
	public static class Patch_TabButton
	{
		// Bottom right corner of the tab: vanilla leaves 53 px free below the table, and Better Pawn Control
		// puts its policy controls at the bottom left.
		public static void Postfix(MainTabWindow_PawnTable __instance, Rect rect)
		{
			AreaFilterState filter = FilterComponent.Instance?.ForTab(__instance);
			if (filter == null) return;
			Patch_TabPawns.HiddenCount.TryGetValue(__instance.GetType(), out int hidden);
			FilterButton.Draw(filter, new Rect(rect.xMax - 34f, rect.yMax - 32f, 24f, 24f), hidden);
		}
	}

	// ---- Colonist bar. ----

	[HarmonyPatch(typeof(ColonistBar), "CheckRecacheEntries")]
	public static class Patch_BarEntries
	{
		public static int HiddenCount;
		public static bool Bypass;

		public static void Prefix(bool ___entriesDirty)
		{
			if (___entriesDirty) HiddenCount = 0;
		}

		// The first Sort call orders one map's pawns; the second one is for caravans, which stay unfiltered.
		// Right after the first, vanilla adds an empty entry if the list is empty, so a fully hidden map is safe.
		public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			MethodInfo sort = AccessTools.Method(typeof(PlayerPawnsDisplayOrderUtility), nameof(PlayerPawnsDisplayOrderUtility.Sort));
			bool done = false;
			foreach (CodeInstruction ci in instructions)
			{
				if (!done && ci.Calls(sort))
				{
					ci.operand = AccessTools.Method(typeof(Patch_BarEntries), nameof(SortAndFilter));
					done = true;
				}
				yield return ci;
			}
			if (!done) Log.Warning("[AreaFilter] ColonistBar: Sort call not found; the colonist bar is not filtered.");
		}

		public static void SortAndFilter(List<Pawn> pawns)
		{
			PlayerPawnsDisplayOrderUtility.Sort(pawns);
			FilterComponent c = FilterComponent.Instance;
			if (Bypass || c == null || !c.bar.Active) return;
			HiddenCount += pawns.RemoveAll(p => !c.ShownInBar(p));
		}
	}

	// Vanilla renumbers only the pawns in the bar. With some hidden that would shuffle the hidden ones, so
	// run the reorder on the full bar, with the indices translated. Vanilla marks the bar dirty at the end.
	[HarmonyPatch(typeof(ColonistBar), nameof(ColonistBar.Reorder))]
	public static class Patch_BarReorder
	{
		public static void Prefix(ColonistBar __instance, ref int from, ref int to, int entryGroup)
		{
			if (FilterComponent.Instance?.bar.Active != true) return;
			List<Pawn> shown = PawnsOf(__instance, entryGroup);
			if (from < 0 || from >= shown.Count) return;
			Pawn moved = shown[from];
			Pawn before = to >= 0 && to < shown.Count ? shown[to] : null;
			Pawn last = shown[shown.Count - 1];
			Patch_BarEntries.Bypass = true;
			__instance.MarkColonistsDirty();
			List<Pawn> full = PawnsOf(__instance, entryGroup);
			from = full.IndexOf(moved);
			to = before != null ? full.IndexOf(before) : full.IndexOf(last) + 1;
		}

		public static void Finalizer() => Patch_BarEntries.Bypass = false;

		private static List<Pawn> PawnsOf(ColonistBar bar, int group) =>
			bar.Entries.Where(e => e.group == group && e.pawn != null).Select(e => e.pawn).ToList();
	}

	// The bar's filter button is the last of the map toggles at the bottom right, where vanilla keeps the
	// colonist bar's own toggle. Map view only: areas belong to a map.
	[HarmonyPatch(typeof(PlaySettings), nameof(PlaySettings.DoPlaySettingsGlobalControls))]
	public static class Patch_BarButton
	{
		public static void Postfix(WidgetRow row, bool worldView)
		{
			FilterComponent c = FilterComponent.Instance;
			if (worldView || c == null || Find.CurrentMap == null) return;
			FilterButton.DrawIcon(c.bar, row, Patch_BarEntries.HiddenCount);
		}
	}
}
