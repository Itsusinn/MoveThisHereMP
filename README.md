# MoveThisHere

Temporary designations to move items to a specific place — a mod for
[Oxygen Not Included](https://store.steampowered.com/app/457140/).

This is a fork of [DoctorFeelGoodMD/MoveThisHere](https://github.com/DoctorFeelGoodMD/OxygenNotIncluded-Mods)
with native multiplayer support for
[ONI Together](https://steamcommunity.com/sharedfiles/filedetails/?id=3630759126).

## Multiplayer

When ONI Together is installed, the mod keeps its state in sync between host and
clients:

* placement (including cells already occupied by another building),
* removal / auto self-destruct,
* capacity slider and the three user-menu toggles.

Both players must run the same ONI Together and MoveThisHere versions. Without
ONI Together everything behaves exactly like the original single-player mod.

The implementation and its known limitations are documented in
[MULTIPLAYER.md](MULTIPLAYER.md).

## Layout

```
source/MoveThisHere/   mod source (netstandard2.1, references ONI_Together_API)
mods/MoveThisHere/     mod.yaml / mod_info.yaml / anim / locales
dist/MoveThisHere/     build output, ready to copy into the game's mods folder
_tools/                vendored .NET SDK + reference sources (git-ignored)
```

## Build

```powershell
build.cmd
```

or, with an explicit game path:

```powershell
build.cmd -ONIPath "D:\SteamLibrary\steamapps\common\OxygenNotIncluded"
```

The build assembles a ready-to-use folder in `dist/MoveThisHere/`
(dll + `ONI_Together_API.dll` + anim + locales + yaml).

## Install

Copy `dist/MoveThisHere` into
`Documents\Klei\OxygenNotIncluded\mods\Local\` and enable it in the mod list.

## License

MIT — original mod © 2021 DoctorFeelGoodMD, see [LICENSE](LICENSE).
