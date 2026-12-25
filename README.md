# Area = Group: Pawn Filter

![Preview](About/Preview.png)

Hide your colonists by area! Your allowed areas are your groups: pick areas, and the colonist bar and the Work, Schedule, Assign, Mechs and Animals tabs show only their pawns. No groups to set up.

## Features

- **Filter button** in the bottom right corner of each tab; the one for the colonist bar is among the toggle icons at the bottom right of the screen. Left-click opens the list of areas, right-click switches the filter on or off and keeps your choice.
- **In the list:** left-click a row to show or hide it, right-click to show only that one, and again to go back to your earlier choice.
- **State:** for colonists the list also has babies, downed and everyone else. A colonist is shown when both the state and the area are checked.
- **Separate choices** for the colonist bar, the colonist tabs (Work, Schedule and Assign share one), the Mechs tab and the Animals tab.
- **Two optional keys** (Options > Keyboard configuration, not set by default): filter on / off, and open / close the filter list.
- **"Manage areas" window like a bill list:** move up / down, rename, copy and paste, delete, expand, shrink, invert.
- **Up to 30 areas** per map instead of 10.

Drafted colonists, mental breaks, the dead (until buried or skeletal, as in the base game) and caravans on the world map always stay in the colonist bar.

## Compatibility

- RimWorld 1.7. Requires [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077). No DLC needed.
- Numbers (optional): its colonist and animal tables get a filter of their own.
- Do not use together with Area Unlocker, [LTO] Colony Groups or Colony & Animal Tabs.
- The filter goes by the area a pawn is assigned to, not by where it stands. Pen animals count as unrestricted.
- Odyssey: landing a gravship makes new areas, so what you had hidden has to be picked anew. Not tested with Odyssey or Anomaly.

Languages: English, Korean.

## Get it

Steam Workshop: https://steamcommunity.com/sharedfiles/filedetails/?id=3862705349

To install by hand, copy `About/`, `Assemblies/`, `Defs/`, `Languages/` and `Textures/` into `RimWorld/Mods/AreaFilter/`. The built DLL is included.

## Build

You need the .NET 10 SDK, a RimWorld 1.7 install, and the Harmony mod (its `0Harmony.dll` is looked up in the Workshop folder; override with `-p:HarmonyDll=/path/to/0Harmony.dll`).

```bash
dotnet build Source/AreaFilter.csproj -c Release -p:RimWorldDir=/path/to/RimWorld   # writes Assemblies/AreaFilter.dll
tools/deploy.sh /path/to/RimWorld                                            # builds and copies the mod into Mods/AreaFilter
```

`tools/deploy.sh` expects the SDK in `~/.dotnet` or on the `PATH`, and replaces the whole `Mods/AreaFilter` folder.

## License

MIT, see [LICENSE](LICENSE).
