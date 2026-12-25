using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AreaFilter
{
	// Optional support for the Numbers mod (mehni.numbers). Its window derives from MainTabWindow_PawnTable and
	// calls the base DoWindowContents, so the button comes with Patch_TabButton; only the pawn list needs a
	// patch of its own. A change in that mod must not take the rest down.
	public static class NumbersSupport
	{
		private static Type window;
		private static MethodInfo tableDef;

		public static void Apply(Harmony harmony)
		{
			Type type = AccessTools.TypeByName("Numbers.MainTabWindow_Numbers");
			if (type == null) return;
			try
			{
				tableDef = AccessTools.PropertyGetter(typeof(MainTabWindow_PawnTable), "PawnTableDef");
				harmony.Patch(AccessTools.DeclaredPropertyGetter(type, "Pawns"),
					postfix: new HarmonyMethod(typeof(Patch_TabPawns), nameof(Patch_TabPawns.Postfix)));
				window = type;
			}
			catch (Exception e)
			{
				Log.Warning("[AreaFilter] could not add the filter to Numbers: " + e.Message);
			}
		}

		// Name of the table the Numbers window shows now; null for any other window.
		public static string TableName(MainTabWindow_PawnTable tab) =>
			window != null && window.IsInstanceOfType(tab) ? ((PawnTableDef)tableDef.Invoke(tab, null))?.defName : null;
	}
}
