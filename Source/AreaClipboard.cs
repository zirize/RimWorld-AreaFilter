using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace AreaFilter
{
	// Copy and paste of areas, working like the bills' (ITab_Bills.FillTab): copy takes a snapshot, a paste
	// icon then appears at the top right, and each paste adds one more at the end of the list. Each area's own paste
	// icon replaces that area's shape instead.
	public static class AreaClipboard
	{
		private static Map map;
		private static string label;
		private static HashSet<IntVec3> cells;

		public static string Label => label;

		public static bool CanPasteOn(Map current) => map != null && map == current;

		public static void Copy(Area area)
		{
			map = area.Map;
			label = area.Label;
			cells = area.ActiveCells.ToHashSet();
		}

		public static void DrawPaste(Rect rect, Map current)
		{
			if (map == null) return;
			if (!Find.Maps.Contains(map))
			{
				// Another game was loaded, or the map is gone.
				map = null;
				cells = null;
				return;
			}
			if (map != current)
			{
				Disabled(rect, "AF_PasteOtherMap".Translate() + ": " + label);
				return;
			}
			if (!current.areaManager.CanMakeNewAllowed())
			{
				Disabled(rect, "PasteBillTip".Translate() + " (" + "PasteBillTip_LimitReached".Translate() + "): " + label);
				return;
			}
			if (Widgets.ButtonImageFitted(rect, TexButton.Paste, Color.white))
			{
				Paste();
				SoundDefOf.Tick_Low.PlayOneShotOnCamera();
			}
			TooltipHandler.TipRegion(rect, "PasteBillTip".Translate() + ": " + label);
		}

		// Shape only: the area keeps its name, color and pawns. Cell by cell, so that path finding is told.
		public static void Replace(Area area)
		{
			foreach (IntVec3 cell in area.ActiveCells.Where(c => !cells.Contains(c)).ToList()) area[cell] = false;
			foreach (IntVec3 cell in cells) area[cell] = true;
		}

		private static void Disabled(Rect rect, string tip)
		{
			GUI.color = Color.gray;
			Widgets.DrawTextureFitted(rect, TexButton.Paste, 1f);
			GUI.color = Color.white;
			TooltipHandler.TipRegion(rect, tip);
		}

		private static void Paste()
		{
			if (!map.areaManager.TryMakeNewAllowed(out Area_Allowed area)) return;
			area.RenamableLabel = FreeLabel();
			foreach (IntVec3 cell in cells) area[cell] = true;
		}

		// A pasted bill keeps its name; area names must be unique, so add the next free number.
		private static string FreeLabel()
		{
			if (map.areaManager.GetLabeled(label) == null) return label;
			int n = 2;
			while (map.areaManager.GetLabeled(label + " " + n) != null) n++;
			return label + " " + n;
		}
	}
}
