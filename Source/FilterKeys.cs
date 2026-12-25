using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace AreaFilter
{
	[DefOf]
	public static class FilterKeyDefOf
	{
		public static KeyBindingDef AreaFilter_Switch;
		public static KeyBindingDef AreaFilter_List;
	}

	// Two keys for all filters: the open tab's filter if it has one, else the colonist bar's.
	public static class FilterKeys
	{
		public static void OnGUI(FilterComponent c)
		{
			if (Event.current.type != EventType.keyDown || Find.CurrentMap == null || WorldRendererUtility.WorldSelected) return;
			bool list = FilterKeyDefOf.AreaFilter_List.KeyDownEvent;
			if (!list && !FilterKeyDefOf.AreaFilter_Switch.KeyDownEvent) return;
			// The game's bindings know no modifiers: leave Ctrl+key and Alt+key to whatever uses them.
			if (Event.current.control || Event.current.alt || GUIUtility.keyboardControl != 0) return;
			foreach (Window w in Find.WindowStack.Windows)
				if (w.absorbInputAroundWindow) return;

			AreaFilterState filter = Find.MainTabsRoot.OpenTab?.TabWindow is MainTabWindow_PawnTable tab ? c.ForTab(tab) : null;
			filter ??= c.bar;
			if (list) Window_FilterMenu.Toggle(filter, filter.buttonRect);
			else FilterButton.Switch(filter, filter.buttonRect);
			Event.current.Use();
		}

		// Lines for the buttons' tooltip; empty while no key is set.
		public static string Tip()
		{
			string tip = "";
			foreach (KeyBindingDef def in new[] { FilterKeyDefOf.AreaFilter_List, FilterKeyDefOf.AreaFilter_Switch })
				if (def.MainKey != KeyCode.None) tip += "\n" + def.LabelCap + ": " + def.MainKeyLabel;
			return tip == "" ? "" : "\n" + tip;
		}
	}
}
