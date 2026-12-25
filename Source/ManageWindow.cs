using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace AreaFilter
{
	// Contents of Dialog_ManageAreas. Metrics copied from BillStack.DoListing, Bill.DoInterface and
	// Bill_Production.DoConfigInterface so the list looks and works like a bill list.
	public static class ManageWindow
	{
		// Inner width 420 as in ITab_Bills; about eight rows visible.
		public static readonly Vector2 Size = new Vector2(456f, 620f);

		private const float RowHeight = 53f;

		private static Vector2 scroll;
		private static float viewHeight = 1000f;
		private static int lastCount;

		private static readonly AccessTools.FieldRef<Area> SelectedArea =
			AccessTools.StaticFieldRefAccess<Area>(AccessTools.Field(typeof(Designator_AreaAllowed), "selectedArea"));

		public static void Draw(Rect inRect, Map map, Window window)
		{
			Text.Font = GameFont.Small;
			Rect rect = new Rect(inRect.x, inRect.y, inRect.width, inRect.height - 50f);
			Widgets.BeginGroup(rect);
			List<Area> areas = FilterComponent.AssignableAreas(map);
			// An open Schedule tab behind this window caches its column widths, which depend on the count.
			if (areas.Count != lastCount)
			{
				lastCount = areas.Count;
				FilterComponent.Changed();
			}
			if (map.areaManager.CanMakeNewAllowed() && Widgets.ButtonText(new Rect(0f, 0f, 150f, 29f), "NewArea".Translate()))
				map.areaManager.TryMakeNewAllowed(out _);
			AreaClipboard.DrawPaste(new Rect(rect.width - 16f - 24f, 2f, 24f, 24f), map);

			Rect outRect = new Rect(0f, 35f, rect.width, rect.height - 35f);
			Rect viewRect = new Rect(0f, 0f, outRect.width - 16f, viewHeight);
			Widgets.BeginScrollView(outRect, ref scroll, viewRect);
			float y = 0f;
			for (int i = 0; i < areas.Count; i++)
			{
				DoRow(new Rect(0f, y, viewRect.width, RowHeight), map, areas, i, window);
				y += RowHeight + 6f;
			}
			if (Event.current.type == EventType.layout) viewHeight = y;
			Widgets.EndScrollView();
			Widgets.EndGroup();
		}

		// Home (not Mutable) is listed for its order only; its shape has its own tools in the Zone menu.
		private static void DoRow(Rect rect, Map map, List<Area> areas, int index, Window window)
		{
			Area area = areas[index];
			if (index % 2 == 0) Widgets.DrawAltRect(rect);
			if (Mouse.IsOver(rect)) area.MarkForDraw();
			Widgets.BeginGroup(rect);
			if (index > 0 && Icon(new Rect(0f, 0f, 24f, 24f), TexButton.ReorderUp, "ReorderBillUpTip".Translate(), SoundDefOf.Tick_High))
				Swap(map, area, areas[index - 1]);
			if (index < areas.Count - 1 && Icon(new Rect(0f, 24f, 24f, 24f), TexButton.ReorderDown, "ReorderBillDownTip".Translate(), SoundDefOf.Tick_Low))
				Swap(map, area, areas[index + 1]);

			// Click on the color to change it, as in the vanilla window.
			Rect swatch = new Rect(28f, 5f, 14f, 14f);
			Widgets.DrawBoxSolid(swatch, area.Color);
			if (area is Area_Allowed allowed)
			{
				Rect swatchButton = swatch.ExpandedBy(4f);
				Widgets.DrawHighlightIfMouseover(swatchButton);
				TooltipHandler.TipRegion(swatchButton, "AF_ColorTip".Translate());
				if (Widgets.ButtonInvisible(swatchButton)) Find.WindowStack.Add(new Dialog_AllowedAreaColorPicker(allowed));
			}
			Widgets.LabelEllipses(new Rect(48f, 0f, rect.width - 48f - 112f, 24f), area.Label);

			// Right to left: delete, copy, rename, and paste once something was copied.
			Rect icon = new Rect(rect.width - 24f, 0f, 24f, 24f);
			if (area.Mutable && Icon(icon, TexButton.Delete, "Delete".Translate(), SoundDefOf.Click)) area.Delete();
			icon.x -= 28f;
			if (area.Mutable && Icon(icon, TexButton.Copy, "CopyBillTip".Translate(), SoundDefOf.Tick_High)) AreaClipboard.Copy(area);
			icon.x -= 28f;
			if (area.Mutable && Icon(icon, TexButton.Rename, "Rename".Translate(), SoundDefOf.Click))
				Find.WindowStack.Add(new Dialog_RenameArea(area));
			icon.x -= 28f;
			if (area.Mutable && AreaClipboard.CanPasteOn(map)
				&& Icon(icon, TexButton.Paste, "AF_PasteOverTip".Translate(AreaClipboard.Label), SoundDefOf.Tick_Low))
				AreaClipboard.Replace(area);

			// Every pawn of the colony on this map, animals and mechs included: they use areas too.
			int count = map.mapPawns.PawnsInFaction(Faction.OfPlayer).Count(p => p.playerSettings != null
				&& p.playerSettings.SupportsAllowedAreas && p.playerSettings.AreaRestrictionInPawnCurrentMap == area);
			using (new TextBlock(new Color(1f, 1f, 1f, 0.65f)))
				Widgets.Label(new Rect(28f, 32f, 130f, 30f), "AF_PawnCount".Translate(count));
			if (area.Mutable)
			{
				var row = new WidgetRow(rect.width, 29f, UIDirection.LeftThenUp);
				if (row.ButtonText("InvertArea".Translate())) area.Invert();
				if (row.ButtonIcon(TexButton.Plus, "ExpandArea".Translate())) SelectDesignator<Designator_AreaAllowedExpand>(area, window);
				if (row.ButtonIcon(TexButton.Minus, "ShrinkArea".Translate())) SelectDesignator<Designator_AreaAllowedClear>(area, window);
			}
			Widgets.EndGroup();
		}

		private static bool Icon(Rect rect, Texture2D texture, string tip, SoundDef sound)
		{
			TooltipHandler.TipRegion(rect, tip);
			if (!Widgets.ButtonImageFitted(rect, texture, Color.white)) return false;
			sound.PlayOneShotOnCamera();
			return true;
		}

		// Swap two listed neighbours; the areas in between that are not listed (roof, snow...) keep their place.
		private static void Swap(Map map, Area a, Area b)
		{
			List<Area> all = map.areaManager.AllAreas;
			int i = all.IndexOf(a);
			int j = all.IndexOf(b);
			all[i] = b;
			all[j] = a;
		}

		// As Dialog_ManageAreas.SelectDesignator.
		private static void SelectDesignator<T>(Area area, Window window) where T : Designator_AreaAllowed
		{
			Find.MainTabsRoot.EscapeCurrentTab();
			foreach (Designator d in DesignationCategoryDefOf.Zone.AllResolvedDesignators)
			{
				if (d is not T des) continue;
				SelectedArea() = area;
				Find.DesignatorManager.Select(des);
			}
			Find.WindowStack.TryRemove(window);
		}
	}
}
