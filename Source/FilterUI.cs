using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace AreaFilter
{
	public static class FilterButton
	{
		public static void Draw(AreaFilterState filter, Rect rect, int hidden)
		{
			if (Find.CurrentMap == null) return;
			filter.buttonRect = UI.GUIToScreenRect(rect);
			if (Widgets.ButtonImage(rect, AreaFilterMod.FunnelTex)) Clicked(filter);
			TooltipHandler.TipRegion(rect, Tip(filter, "AF_FilterTip", hidden));
			DrawMark(filter, rect);
		}

		// Colonist bar button in the row of map toggles.
		public static void DrawIcon(AreaFilterState filter, WidgetRow row, int hidden)
		{
			Rect rect = row.ButtonIconRect();
			filter.buttonRect = UI.GUIToScreenRect(rect);
			if (row.ButtonIcon(AreaFilterMod.FunnelTex, Tip(filter, "AF_BarFilterTip", hidden))) Clicked(filter);
			DrawMark(filter, rect);
		}

		private static void Clicked(AreaFilterState filter)
		{
			if (Event.current.button == 1) Switch(filter, filter.buttonRect);
			else Window_FilterMenu.Toggle(filter, filter.buttonRect);
		}

		// On / off, or the checklist when there is nothing to switch on yet.
		public static void Switch(AreaFilterState filter, Rect anchor)
		{
			if (!filter.HasSelection)
			{
				Window_FilterMenu.Toggle(filter, anchor);
				return;
			}
			filter.ToggleEnabled();
			(filter.Active ? SoundDefOf.Tick_High : SoundDefOf.Tick_Low).PlayOneShotOnCamera();
		}

		private static string Tip(AreaFilterState filter, string titleKey, int hidden)
		{
			string tip = titleKey.Translate();
			if (filter.Active) tip += "\n" + "AF_TipHidden".Translate(hidden);
			return tip + "\n\n" + "AF_TipClicks".Translate() + FilterKeys.Tip();
		}

		// Green check = filter on, red cross = off, placed as in WidgetRow.ToggleableIcon.
		private static void DrawMark(AreaFilterState filter, Rect rect) =>
			GUI.DrawTexture(new Rect(rect.x + rect.width / 2f, rect.y, rect.height / 2f, rect.height / 2f),
				filter.Active ? Widgets.CheckboxOnTex : Widgets.CheckboxOffTex);
	}

	// Checklist that stays open while toggling, which a FloatMenu does not.
	public class Window_FilterMenu : Window
	{
		private const float RowHeight = 26f;
		private const float Width = 270f;

		private static float closedAt = -1f;

		private readonly AreaFilterState filter;
		private readonly Rect anchor;
		private Vector2 scroll;

		public Window_FilterMenu(AreaFilterState filter, Rect anchor)
		{
			this.filter = filter;
			this.anchor = anchor;
			closeOnClickedOutside = true;
			closeOnAccept = false;
			preventCameraMotion = false;
			doCloseX = false;
			drawShadow = true;
		}

		protected override float Margin => 8f;

		// Clicking the button while the menu is open first closes it as an outside click; do not reopen.
		public static void Toggle(AreaFilterState filter, Rect anchor)
		{
			if (Find.WindowStack.TryRemove(typeof(Window_FilterMenu)) || Time.realtimeSinceStartup - closedAt < 0.3f) return;
			SoundDefOf.Click.PlayOneShotOnCamera();
			Find.WindowStack.Add(new Window_FilterMenu(filter, anchor));
		}

		public override void PostClose()
		{
			base.PostClose();
			closedAt = Time.realtimeSinceStartup;
		}

		private const float SectionGap = 9f;

		private float ContentHeight() => (filter.groups.Count + 1 + FilterComponent.AssignableAreas(Find.CurrentMap).Count) * RowHeight
			+ (filter.groups.Count > 0 ? SectionGap : 0f);

		protected override void SetInitialSizeAndPosition()
		{
			float height = Mathf.Min(ContentHeight() + 72f + Margin * 2f, UI.screenHeight - 120f);
			bool down = anchor.center.y < UI.screenHeight / 2f;
			float y = down ? anchor.yMax + 20f : anchor.y - height - 4f;
			windowRect = new Rect(Mathf.Clamp(anchor.x, 0f, UI.screenWidth - Width), Mathf.Clamp(y, 0f, UI.screenHeight - height), Width, height).Rounded();
		}

		public override void DoWindowContents(Rect inRect)
		{
			Map map = Find.CurrentMap;
			if (map == null)
			{
				Close();
				return;
			}
			if (Widgets.ButtonText(new Rect(0f, 0f, inRect.width, 28f), "AF_ShowAll".Translate(), active: filter.HasSelection))
				filter.ShowAll();
			if (Widgets.ButtonText(new Rect(0f, inRect.height - 28f, inRect.width, 28f), "AF_Manage".Translate()))
			{
				Close();
				Find.WindowStack.Add(new Dialog_ManageAreas(map));
				return;
			}

			Rect outRect = new Rect(0f, 36f, inRect.width, inRect.height - 72f);
			float height = ContentHeight();
			Rect view = new Rect(0f, 0f, outRect.width - (height > outRect.height ? 16f : 0f), height);
			Widgets.BeginScrollView(outRect, ref scroll, view);
			float y = 0f;
			foreach (PawnGroup g in filter.groups)
				Row(ref y, view.width, ("AF_" + g).Translate(), Color.gray, !filter.IsHidden(map, g),
					v => filter.SetHidden(map, g, !v), () => filter.Only(map, g));
			if (filter.groups.Count > 0)
			{
				// States above, areas below; a pawn has to pass both.
				using (new TextBlock(new Color(1f, 1f, 1f, 0.3f)))
					Widgets.DrawLineHorizontal(0f, y + 4f, view.width);
				y += SectionGap;
			}
			var areas = new List<Area> { null };
			areas.AddRange(FilterComponent.AssignableAreas(map));
			foreach (Area a in areas)
			{
				if (a != null && Mouse.IsOver(new Rect(0f, y, view.width, RowHeight))) a.MarkForDraw();
				Row(ref y, view.width, AreaUtility.AreaAllowedLabel_Area(a), a?.Color ?? Color.gray, !filter.IsHidden(map, a),
					v => filter.SetHidden(map, a, !v), () => filter.Only(map, a));
			}
			Widgets.EndScrollView();
		}

		private static void Row(ref float y, float width, string label, Color color, bool shown, Action<bool> set, Action only)
		{
			Rect row = new Rect(0f, y, width, RowHeight);
			y += RowHeight;
			Widgets.DrawHighlightIfMouseover(row);
			Widgets.CheckboxDraw(2f, row.y + 2f, shown, disabled: false, 22f);
			Widgets.DrawBoxSolid(new Rect(32f, row.y + 6f, 14f, 14f), color);
			Rect name = new Rect(52f, row.y, width - 52f, RowHeight);
			using (new TextBlock(TextAnchor.MiddleLeft, shown ? Color.white : Color.gray))
				Widgets.LabelEllipses(name, label);
			// An id per row: the default id comes from the text, so all rows would share one tip and only the first would wait.
			TooltipHandler.TipRegion(row, new TipSignal("AF_RowTip".Translate().Resolve(), Gen.HashCombineInt(0x41465254, (int)row.y)));
			// Anywhere on the row. Left: show / hide. Right: only this one, or back.
			if (!Widgets.ButtonInvisible(row)) return;
			if (Event.current.button == 1)
			{
				SoundDefOf.Click.PlayOneShotOnCamera();
				only();
				return;
			}
			(shown ? SoundDefOf.Checkbox_TurnedOff : SoundDefOf.Checkbox_TurnedOn).PlayOneShotOnCamera();
			set(!shown);
		}
	}
}
