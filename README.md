# Default Map – Classic Theme Without Snow

A small Windows tool for Deadlock that brings back the regular map look after the 2026 Christmas update, for better performance, while keeping the new map structures: the frozen pool/ice rink, the tree and the crates. Every part can be turned on or off on its own.

**Works with CompLock** and other mod packs.

![The plaza with the frozen pool and the tree, without snow](images/plaza.jpg)
![Broadway without snow](images/broadway.jpg)

![The app](images/app.png)

## Download

Get it from [Releases](../../releases/latest):

- `DeadlockDefaultMap.exe`: the app itself, nothing to install.
- `DeadlockDefaultMap.zip`: the same app plus a short guide (`README.txt`, and `LEIAME.txt` in Portuguese).
- `DeadlockDefaultMap-manual.zip`: ready-made VPKs (the default set, or one per option) for installing by hand, without the app. The same files are in the [`manual/`](manual) folder of this repo.

Requires Windows 10/11 (.NET Framework 4.8 is already built in).

## Using the app

1. Close Deadlock and run `DeadlockDefaultMap.exe`.
2. Check the game folder (it is found through Steam; use **Change** otherwise).
3. Pick what to remove and click **Apply**. **Remove mod** undoes everything.
4. After a game update, or after reinstalling another mod pack, open it and click **Apply** again.

| Option | What it does |
| --- | --- |
| Snow: All snow | Adds `"r_citadel_snow" "0"` to `gameinfo.gi` and also hides the snow materials, in case a game update ignores that line. Ground snow, falling snow, footprints and impact marks are drawn by the game client, not the map, so this is the lightest choice. The convar is dev-only and does not work from the console. |
| Snow: Ground only | Replaces `materials/dev/citadel_snow` with the game's invisible material, keeping the falling snow. |
| Snow: Falling only | Same for `citadel_snowfall`, plus null hideout snow particles, keeping the white ground. |
| Original sky | Points the winter skybox material at the regular one. |
| No decorations | String lights, garlands, mistletoe, berries and zipline wreaths. |
| Regular crates | Breakable gift box models use the regular container models. |
| Original soundtrack | `Music.*.Xmas` sound events play the regular menu, hideout and loading tracks again. |
| Original lane ambience | Winter ambience beds go back to the regular ones. |

The app builds one VPK with only the selected parts into `game/citadel/addons` (the next free `pakNN_dir.vpk`, so it sits alongside CompLock and other packs), mounts `citadel/addons` in `gameinfo.gi` if needed and backs up `gameinfo.gi` before changing it.

## Limitations

- **The hideout keeps the Christmas theme.** Its snow is real geometry with nothing underneath, so hiding it leaves a black floor and holes. Only the hideout's falling snow, decorations and music change.
- The options that replace sound events (soundtrack, lane ambience) copy the game's own files; if a patch changes them, get the latest release.

## Manual install (without the app)

1. Close Deadlock and open `Deadlock\game\citadel` (Steam → Deadlock → Manage → Browse local files).
2. From [`manual/`](manual) (or `DeadlockDefaultMap-manual.zip`), copy into `game\citadel\addons` (create the folder if needed) either `pak01_dir.vpk`, the default set (no ground or falling snow, original sky, no decorations, original soundtrack and lane ambience), or only the options you want from `single-options/`. Name each file `pakNN_dir.vpk` with the next free numbers (with CompLock, which uses pak01–pak04, start at `pak05_dir.vpk`).
3. Open `game\citadel\gameinfo.gi` in Notepad and keep a copy of it.
4. If it doesn't mention `citadel/addons` yet (CompLock and most mod packs already add it), replace the two lines `Game citadel` and `Game core` inside `SearchPaths` with:

   ```
   Game        citadel/addons
   Mod         citadel
   Write       citadel
   Game        citadel
   Write       core
   Mod         core
   Game        core
   ```

5. To turn off all snow, add this line right after `ConVars {`:

   ```
   "r_citadel_snow" "0"
   ```

6. Save and start the game. Game updates replace `gameinfo.gi`, so redo steps 4 and 5 after each update. To uninstall, delete the VPK and restore your copy of `gameinfo.gi` (or verify the game files in Steam).

## Building

```powershell
cd app
dotnet build -c Release
```

The files for each option live in `modules/` and are embedded into the exe. `DeadlockDefaultMap.exe --build out.vpk sky,decorations,music,ambience` writes a standalone VPK (that is how the manual package is made). `tools/` has the helpers used to make the module files: `vpktool.py` (lists and extracts VPKs) and `kvpatch` (patches compiled KV3 resources such as `.vsndevts_c` with [ValveResourceFormat](https://github.com/ValveResourceFormat/ValveResourceFormat); needs .NET 11).

## Notes

Visual-only, client-side mod; use at your own risk. Files under `modules/` are copies or edits of Deadlock's own compiled files and belong to Valve. The invisible-material approach is the same one used by the GameBanana mod "Clutter Be Gone".
