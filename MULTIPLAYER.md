# Multiplayer support (ONI Together)

This branch makes MoveThisHere **multiplayer-aware** by integrating it with
[ONI Together](https://steamcommunity.com/sharedfiles/filedetails/?id=3630759126)
through the official `ONI_Together_API` (0.8.1).

Single player is unchanged: every multiplayer code path is gated on
`MP_Mod_Info.MultiplayerModPresent` / `SessionInfoAPI.InSession`, and the API
degrades to a no-op when ONI Together is absent.

---

## Why MoveThisHere needed work

ONI Together synchronises vanilla flows (build tool, deconstruct, side screens).
MoveThisHere deliberately bypasses all three:

| What the mod does | Vanilla flow it skips | Result in MP |
|---|---|---|
| `BuildingDef.Instantiate` prefix calls `BuildingDef.Build` directly | `BuildTool` → construction job | peers only got a half-built ghost / nothing |
| `DeconstructableHaulingPoint.OnDeconstruct` calls `DeleteObject()` | deconstruct pipeline → `DeconstructCompletePacket` | building stayed alive on the other peers |
| custom `ISingleSliderControl` + three user-menu toggles | generic side-screen sync does not cover them | settings drifted |

## What this branch does

### 1. Placement

`Multiplayer/BuildToolPatch.cs` flips `DebugHandler.InstantBuildMode` for the
duration of `BuildTool.TryBuild` **only when the selected def is `HaulingPoint`**,
and restores it in a `Finalizer` (finalizers run after every prefix/postfix of
every patch owner, so ONI Together's own postfix is guaranteed to observe the
flag).

ONI Together builds its `BuildPacket` at the end of `TryBuild` and reads exactly
that flag, so the other peers now call `BuildingDef.Build` instead of placing a
construction site. This is the same idiom ONI Together uses internally for
utility buildings (`UtilityBuildPacket`).

No reflection into ONI Together internals is involved.

Client-originated placements already reach every peer: `BuildPacket` is not
`IBulkablePacket`, so `SendToAllOtherPeers` wraps it in `HostBroadcastPacket`,
the host dispatches it locally and rebroadcasts it to every client except the
sender. No extra relay code is needed.

### 1b. Placement on an occupied cell

ONI Together's `BuildPacket.OnDispatched` validates the target cell
(`IsValidBuildLocation` / `IsValidPlaceLocation`) before building, which rejects
a hauling point that shares a cell with a vanilla building - something this mod
explicitly allows.

`Multiplayer/BuildPacketPatch.cs` takes that packet over for `HaulingPoint`
only: it builds the marker with the same `BuildingDef.Build(...)` call the mod's
own `Instantiate` patch uses, and skips ONI Together's validated path. Solid
tiles are still rejected, matching the mod's own placement rule.

The patch is installed manually in `OnAllModsLoaded` against the type resolved
by name (`ONI_Together.Networking.Packets.Tools.Build.BuildPacket`). If ONI
Together ever renames or moves it, the patch is simply not installed and
placement falls back to ONI Together's own behaviour - the mod still loads.

### 2. Removal

`DeleteObject()` is invisible to ONI Together, so removal is host-authoritative:

```
client clicks Remove ──► HaulingPointDespawnPacket(Request=true) ──► host
host: DropAll + DeleteObject + BroadcastDespawn ──► all clients: DeleteObject (no drop)
```

* only the host ever calls `Storage.DropAll`, so dropped items are spawned once;
* `Sim1000ms` self-destruct only runs on the host while in a session;
* a request for a building the host no longer has is answered with a plain
  despawn broadcast, so clients cannot keep a ghost.

### 3. Settings

`HaulingPointStatePacket` carries `userMaxCapacity`, `willSelfDestruct`,
`willSpill`, `allowManualPumpingStationFetching`.

* whoever changes a value sends it (host → all clients, client → host);
* the host relays a client's packet to the other clients, excluding the sender;
* changes are coalesced by a 0.2 s debounce so dragging the slider does not
  produce one packet per frame;
* applying a packet sets `MP.Applying` so it is not echoed back out.

### 4. Registration

`MoveThisHere_Patch.OnAllModsLoaded` calls `PacketRegistryAPI.AutoRegisterAll`
for this assembly. Packets are plain duck-typed classes with
`Serialize/Deserialize/OnDispatched`; ONI Together wraps them in
`ModApiPacket<T>` (its registry cannot use interface identity across assemblies,
by design).

---

## Sync coverage

| Feature | Synced by |
|---|---|
| Building placement | ONI Together `BuildPacket` (with our instant-build flag) |
| Building removal | `HaulingPointDespawnPacket` (this mod) |
| Capacity slider | `HaulingPointStatePacket` (this mod) |
| Auto bottle / auto drop / auto spill toggles | `HaulingPointStatePacket` (this mod) |
| Stored contents, filter, meter | ONI Together generic storage/building sync |
| Rename (UserNamable) | ONI Together `UserNameableChangePacket` |

## Known limitations

1. **Dropped items on remote peers** depend on ONI Together's spawn sync. If the
   items do not show up for a client, run a manual hard sync.
2. **Stacked hauling points on one cell** are addressed by cell + `UserNameable`
   name for settings and removal. If two peers happen to have assigned different
   names, the wrong one can be updated/removed. Placement itself is not affected
   (each placement packet is applied once per peer).
3. **Both peers must run the same mod versions** (ONI Together + this mod), per
   ONI Together's protocol/mod validation.

## Build

```powershell
dotnet build source/MoveThisHere/MoveThisHere.csproj `
  /p:ONIPath="C:\Program Files (x86)\Steam\steamapps\common\OxygenNotIncluded"
```

The build produces a ready-to-drop-in folder at `dist/MoveThisHere/`
(dll + `ONI_Together_API.dll` + anim + locales + yaml). Copy it into
`Documents\Klei\OxygenNotIncluded\mods\Local\`.

`ONI_Together_API.dll` is vendored in `source/MoveThisHere/lib/` and shipped
next to the mod so the mod also loads (and works) when ONI Together is not
installed.

## Test plan (host + client(s), two or three machines)

- [ ] Host places a hauling point → every client sees a finished marker, not a ghost.
- [ ] **Client A places one in a 3-player session → host and client B both see it.**
- [ ] **Place a hauling point on a cell already occupied by a vanilla building → it
      appears on every peer (this is the case ONI Together's validation rejects).**
- [ ] Place one on a solid tile → rejected everywhere.
- [ ] Client moves the capacity slider → host and client show the same value.
- [ ] Client toggles auto-drop / auto-spill / auto-bottle → host matches.
- [ ] Client clicks Remove → disappears on both, items drop once.
- [ ] Host fills a marker with auto-drop on → disappears on both when full.
- [ ] Save + reload on the host, client rejoins → settings survive.
- [ ] Same as above with ONI Together **not** installed (single player) → no
      behaviour change, no log spam.
