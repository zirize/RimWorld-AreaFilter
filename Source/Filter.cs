using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace AreaFilter
{
	// The state of a colonist, a condition next to the area: a pawn is shown when both its state and its area are
	// checked. Others makes "only the downed" possible without unchecking areas.
	public enum PawnGroup
	{
		Babies,
		Downed,
		Others
	}

	// One set of hidden areas, kept as plain area and map ids, so that an area that no longer exists cannot
	// cause a cross-reference error on load.
	public class AreaFilterState : IExposable
	{
		private HashSet<int> hiddenAreas = new HashSet<int>();
		private HashSet<int> hiddenUnrestrictedMaps = new HashSet<int>();
		private HashSet<int> hiddenBabyMaps = new HashSet<int>();
		private HashSet<int> hiddenDownedMaps = new HashSet<int>();
		private HashSet<int> hiddenOtherMaps = new HashSet<int>();

		// What was hidden before "only this", per section: the maps where it is in use and the keys hidden there.
		private HashSet<int> onlyAreaMaps = new HashSet<int>();
		private HashSet<int> areasBefore = new HashSet<int>();
		private HashSet<int> onlyGroupMaps = new HashSet<int>();
		private HashSet<int> groupsBefore = new HashSet<int>();

		// The states this filter lists; none for mechs and animals. Vanilla tabs have no babies.
		public readonly List<PawnGroup> groups = new List<PawnGroup>();

		public AreaFilterState()
		{
		}

		public AreaFilterState(bool babies, bool downed)
		{
			if (babies) groups.Add(PawnGroup.Babies);
			if (downed) groups.Add(PawnGroup.Downed);
			if (groups.Count > 0) groups.Add(PawnGroup.Others);
		}

		// Where its button was drawn last, on screen: a list opened with a key goes there too. Not saved.
		public Rect buttonRect;

		// Switched off by a right click on the button; the selection stays and comes back with the next one.
		private bool enabled = true;

		public bool HasSelection => hiddenAreas.Count > 0 || hiddenUnrestrictedMaps.Count > 0
			|| hiddenBabyMaps.Count > 0 || hiddenDownedMaps.Count > 0 || hiddenOtherMaps.Count > 0;

		public bool Active => enabled && HasSelection;

		public void ToggleEnabled()
		{
			enabled = !enabled;
			FilterComponent.Changed();
		}

		// Any change of the selection also switches the filter on.
		private void SelectionChanged()
		{
			enabled = true;
			FilterComponent.Changed();
		}

		public void ExposeData()
		{
			Scribe_Values.Look(ref enabled, "enabled", true);
			Scribe_Collections.Look(ref hiddenAreas, "hiddenAreas", LookMode.Value);
			Scribe_Collections.Look(ref hiddenUnrestrictedMaps, "hiddenUnrestrictedMaps", LookMode.Value);
			Scribe_Collections.Look(ref hiddenBabyMaps, "hiddenBabyMaps", LookMode.Value);
			Scribe_Collections.Look(ref hiddenDownedMaps, "hiddenDownedMaps", LookMode.Value);
			Scribe_Collections.Look(ref hiddenOtherMaps, "hiddenOtherMaps", LookMode.Value);
			Scribe_Collections.Look(ref onlyAreaMaps, "onlyAreaMaps", LookMode.Value);
			Scribe_Collections.Look(ref areasBefore, "areasBefore", LookMode.Value);
			Scribe_Collections.Look(ref onlyGroupMaps, "onlyGroupMaps", LookMode.Value);
			Scribe_Collections.Look(ref groupsBefore, "groupsBefore", LookMode.Value);
			if (Scribe.mode == LoadSaveMode.PostLoadInit)
			{
				hiddenAreas ??= new HashSet<int>();
				hiddenUnrestrictedMaps ??= new HashSet<int>();
				hiddenBabyMaps ??= new HashSet<int>();
				hiddenDownedMaps ??= new HashSet<int>();
				hiddenOtherMaps ??= new HashSet<int>();
				onlyAreaMaps ??= new HashSet<int>();
				areasBefore ??= new HashSet<int>();
				onlyGroupMaps ??= new HashSet<int>();
				groupsBefore ??= new HashSet<int>();
			}
		}

		public bool Shows(Pawn pawn)
		{
			// Areas belong to a map: pawns away from any map are never hidden. Pen animals cannot have an area
			// and count as unrestricted, or "only this area" would leave all of them in the Animals tab.
			Map map = pawn.MapHeld;
			if (map == null || pawn.playerSettings == null) return true;
			PawnGroup group = GroupOf(pawn);
			if (groups.Contains(group) && IsHidden(map, group)) return false;
			return !IsHidden(map, pawn.playerSettings.SupportsAllowedAreas ? pawn.playerSettings.AreaRestrictionInPawnCurrentMap : null);
		}

		// Babies always count as downed, so they come first. The unconscious are always downed too.
		public static PawnGroup GroupOf(Pawn pawn)
		{
			if (!pawn.RaceProps.Humanlike) return PawnGroup.Others;
			if (pawn.DevelopmentalStage.Baby()) return PawnGroup.Babies;
			return pawn.Downed ? PawnGroup.Downed : PawnGroup.Others;
		}

		// area == null is the "Unrestricted" entry of that map.
		public bool IsHidden(Map map, Area area) =>
			area == null ? hiddenUnrestrictedMaps.Contains(map.uniqueID) : hiddenAreas.Contains(area.ID);

		private HashSet<int> HiddenMaps(PawnGroup group) => group switch
		{
			PawnGroup.Babies => hiddenBabyMaps,
			PawnGroup.Downed => hiddenDownedMaps,
			_ => hiddenOtherMaps
		};

		public bool IsHidden(Map map, PawnGroup group) => HiddenMaps(group).Contains(map.uniqueID);

		private void SetRaw(Map map, PawnGroup group, bool hidden)
		{
			if (hidden) HiddenMaps(group).Add(map.uniqueID);
			else HiddenMaps(group).Remove(map.uniqueID);
		}

		public void SetHidden(Map map, PawnGroup group, bool hidden)
		{
			SetRaw(map, group, hidden);
			onlyGroupMaps.Remove(map.uniqueID);
			SelectionChanged();
		}

		private void SetRaw(Map map, Area area, bool hidden)
		{
			HashSet<int> set = area == null ? hiddenUnrestrictedMaps : hiddenAreas;
			int id = area == null ? map.uniqueID : area.ID;
			if (hidden) set.Add(id);
			else set.Remove(id);
		}

		public void SetHidden(Map map, Area area, bool hidden)
		{
			SetRaw(map, area, hidden);
			onlyAreaMaps.Remove(map.uniqueID);
			SelectionChanged();
		}

		public void ShowAll()
		{
			hiddenAreas.Clear();
			hiddenUnrestrictedMaps.Clear();
			hiddenBabyMaps.Clear();
			hiddenDownedMaps.Clear();
			hiddenOtherMaps.Clear();
			onlyAreaMaps.Clear();
			onlyGroupMaps.Clear();
			SelectionChanged();
		}

		public void Only(Map map, Area area)
		{
			var areas = new List<Area> { null };
			areas.AddRange(FilterComponent.AssignableAreas(map));
			Only(map, areas, area, a => IsHidden(map, a), (a, hidden) => SetRaw(map, a, hidden),
				a => a?.ID ?? -1 - map.uniqueID, onlyAreaMaps, areasBefore);
		}

		public void Only(Map map, PawnGroup group) =>
			Only(map, groups, group, g => IsHidden(map, g), (g, hidden) => SetRaw(map, g, hidden),
				g => map.uniqueID * 8 + (int)g, onlyGroupMaps, groupsBefore);

		// Show only this one of its section; again: back to what was checked before. Going from one "only this" to
		// another keeps the first memory, a left click drops it. With nothing to go back to, show all.
		private void Only<T>(Map map, List<T> entries, T one, Func<T, bool> isHidden, Action<T, bool> setHidden,
			Func<T, int> key, HashSet<int> onlyMaps, HashSet<int> before)
		{
			bool IsOne(T e) => EqualityComparer<T>.Default.Equals(e, one);
			if (enabled && entries.All(e => isHidden(e) != IsOne(e)))
			{
				bool restore = onlyMaps.Remove(map.uniqueID) && entries.Any(e => isHidden(e) != before.Contains(key(e)));
				foreach (T e in entries) setHidden(e, restore && before.Contains(key(e)));
			}
			else
			{
				if (onlyMaps.Add(map.uniqueID))
					foreach (T e in entries)
					{
						if (isHidden(e)) before.Add(key(e));
						else before.Remove(key(e));
					}
				foreach (T e in entries) setHidden(e, !IsOne(e));
			}
			SelectionChanged();
		}

		// A deleted area or map would otherwise keep the filter "on" with nothing left to switch off.
		public bool PurgeStale()
		{
			int removed = hiddenUnrestrictedMaps.RemoveWhere(id => !Find.Maps.Any(m => m.uniqueID == id));
			removed += hiddenBabyMaps.RemoveWhere(id => !Find.Maps.Any(m => m.uniqueID == id));
			removed += hiddenDownedMaps.RemoveWhere(id => !Find.Maps.Any(m => m.uniqueID == id));
			removed += hiddenOtherMaps.RemoveWhere(id => !Find.Maps.Any(m => m.uniqueID == id));
			removed += hiddenAreas.RemoveWhere(id => !Find.Maps.Any(m => m.areaManager.AllAreas.Any(a => a.ID == id)));
			return removed > 0;
		}
	}

	// Independent filters, stored in the save: the colonist bar, the colonist tabs (Work, Schedule and
	// Assign together), the Mechs tab, the Animals tab, and the colonist and animal tables of the Numbers mod.
	public class FilterComponent : GameComponent
	{
		public AreaFilterState bar = NewColonists();
		public AreaFilterState colonistTabs = NewColonistTabs();
		public AreaFilterState mechsTab = new AreaFilterState();
		public AreaFilterState animalsTab = new AreaFilterState();
		public AreaFilterState numbersColonists = NewColonists();
		public AreaFilterState numbersAnimals = new AreaFilterState();

		private int lastBarSignature;

		private static AreaFilterState NewColonists() => new AreaFilterState(ModsConfig.BiotechActive, true);

		private static AreaFilterState NewColonistTabs() => new AreaFilterState(false, true);

		public FilterComponent(Game game)
		{
		}

		public static FilterComponent Instance => Current.Game?.GetComponent<FilterComponent>();

		public override void ExposeData()
		{
			Scribe_Deep.Look(ref bar, "bar", ModsConfig.BiotechActive, true);
			Scribe_Deep.Look(ref colonistTabs, "colonistTabs", false, true);
			Scribe_Deep.Look(ref mechsTab, "mechsTab");
			Scribe_Deep.Look(ref animalsTab, "animalsTab");
			Scribe_Deep.Look(ref numbersColonists, "numbersColonists", ModsConfig.BiotechActive, true);
			Scribe_Deep.Look(ref numbersAnimals, "numbersAnimals");
			if (Scribe.mode == LoadSaveMode.PostLoadInit)
			{
				bar ??= NewColonists();
				colonistTabs ??= NewColonistTabs();
				mechsTab ??= new AreaFilterState();
				animalsTab ??= new AreaFilterState();
				numbersColonists ??= NewColonists();
				numbersAnimals ??= new AreaFilterState();
			}
		}

		// null for tabs without a filter.
		public AreaFilterState ForTab(MainTabWindow_PawnTable tab)
		{
			if (tab is MainTabWindow_Work || tab is MainTabWindow_Schedule || tab is MainTabWindow_Assign) return colonistTabs;
			if (tab is MainTabWindow_Mechs) return mechsTab;
			if (tab is MainTabWindow_Animals) return animalsTab;
			return NumbersSupport.TableName(tab) switch
			{
				"Numbers_MainTable" => numbersColonists,
				"Numbers_Animals" => numbersAnimals,
				_ => null
			};
		}

		// A baby's crying and giggling are mental states too, but no emergency.
		// Downed colonists are not exempt: the filter has a condition for them.
		public bool ShownInBar(Pawn pawn) =>
			pawn.Dead || pawn.Drafted || (pawn.InMentalState && AreaFilterState.GroupOf(pawn) != PawnGroup.Babies) || bar.Shows(pawn);

		public static void Changed()
		{
			Find.ColonistBar?.MarkColonistsDirty();
			MainTabWindowUtility.NotifyAllPawnTables_PawnsChanged();
		}

		public static List<Area> AssignableAreas(Map map) => map.areaManager.AllAreas.Where(a => a.AssignableAsAllowed()).ToList();

		public override void GameComponentOnGUI() => FilterKeys.OnGUI(this);

		// The bar's exemptions (drafted, mental state), who is downed and assignments change without any
		// notification, so while its filter is on compare what the bar should show a few times a second.
		// Tables are left alone on purpose: a row must not vanish under the mouse while being painted.
		public override void GameComponentUpdate()
		{
			if (Time.frameCount % 15 != 0) return;
			if (bar.PurgeStale() | colonistTabs.PurgeStale() | mechsTab.PurgeStale() | animalsTab.PurgeStale()
				| numbersColonists.PurgeStale() | numbersAnimals.PurgeStale())
			{
				Changed();
				return;
			}
			if (!bar.Active) return;
			int signature = 17;
			foreach (Map map in Find.Maps)
			{
				foreach (Pawn pawn in map.mapPawns.FreeColonists)
					if (ShownInBar(pawn)) signature = signature * 31 + pawn.thingIDNumber;
				// Ghouls (Anomaly) are in the bar but not among the free colonists.
				foreach (Pawn pawn in map.mapPawns.ColonySubhumansControllable)
					if (ShownInBar(pawn)) signature = signature * 31 + pawn.thingIDNumber;
			}
			if (signature == lastBarSignature) return;
			lastBarSignature = signature;
			Find.ColonistBar.MarkColonistsDirty();
		}
	}
}
