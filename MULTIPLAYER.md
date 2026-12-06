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

`Multiplayer/BuildToolPatch.cs` records the object on the target cell's
`MovePlacer` layer before `TryBuild`. The ONI Together postfix sends a
`BuildPacket` for a hauling point only when a new marker appears on that layer.
This filters rejected placements and repeated drag events while allowing a newly
placed marker to share a cell with an existing one.

The patch sets `DebugHandler.InstantBuildMode` during the ONI Together postfix
and restores it on exit. The local tool uses its normal placement path.
`Multiplayer/BuildMaterialPatch.cs` also applies the mod's Vacuum material and
temperature when debug or sandbox instant build bypasses `Instantiate`.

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

The outgoing postfix and incoming `BuildPacket.OnDispatched` patches are
installed in `OnAllModsLoaded` against ONI Together types resolved by name. If
an integration point is unavailable, the mod logs a warning and leaves that
part of placement to ONI Together.

### 2. Removal

`DeleteObject()` is invisible to ONI Together, so removal is host-authoritative:

```
client clicks Remove ──► HaulingPointDespawnPacket(Request=true) ──► host
host: DropAll + DeleteObject + BroadcastDespawn ──► all clients: DeleteObject (no drop)
```

* only the host ever calls `Storage.DropAll`, so dropped items are spawned once;
* `Sim1000ms` self-destruct only runs on the host while in a session;
* a request for a cell with no hauling points on the host triggers a despawn
  broadcast to clean up the matching client copy.

### 3. Settings

`HaulingPointStatePacket` carries `userMaxCapacity`, `willSelfDestruct`,
`willSpill`, `allowManualPumpingStationFetching`.

* clients send proposals to the host. The host applies each edit in processing
  order and broadcasts the result to all clients, including the author;
* a 0.2 s debounce coalesces slider drags. It captures the edited settings
  immediately so a host update arriving during that interval cannot replace
  the pending edit;
* applying a packet sets `MP.Applying` to suppress local change notifications.

### 4. Names

Peers assign the default numbered names locally. A player rename goes through
the host using the cell and previous name. ONI Together's generic rename
packet uses a network ID shared by hauling points on the same cell, so the
mod handles hauling-point renames itself and rejects duplicate names on that
cell.

### 5. Registration

`MoveThisHere_Patch.OnAllModsLoaded` calls `PacketRegistryAPI.AutoRegisterAll`
for this assembly. Packets are plain duck-typed classes with
`Serialize/Deserialize/OnDispatched`; ONI Together wraps them in
`ModApiPacket<T>` (its registry cannot use interface identity across assemblies,
by design).

---

## Sync coverage

| Feature | Synced by |
|---|---|
| Building placement | ONI Together `BuildPacket` after a confirmed placement |
| Building removal | `HaulingPointDespawnPacket` (this mod) |
| Capacity slider | `HaulingPointStatePacket` (this mod) |
| Auto bottle / auto drop / auto spill toggles | `HaulingPointStatePacket` (this mod) |
| Stored contents, filter, meter | ONI Together generic storage/building sync |
| Rename (UserNameable) | Host-confirmed `HaulingPointRenamePacket`, addressed by cell and previous name |

## Known limitations

1. **Dropped items on remote peers** depend on ONI Together's spawn sync. If the
   items do not show up for a client, run a manual hard sync.
2. **Stacked hauling points on one cell** are addressed by cell + `UserNameable`
   name for settings and removal. Operations require a unique matching name on
   the receiving peer. If a rename is still syncing, retry once the names agree
   on all peers. If an older save contains duplicate names on one cell, give
   those markers distinct names in single player before hosting.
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
- [ ] Drag a row of markers, including repeated drag events on the same cell
      without rotating → all peers agree on the marker count and material.
- [ ] Place one on a solid tile → rejected everywhere.
- [ ] Client moves the capacity slider → host and client show the same value.
- [ ] Client toggles auto-drop / auto-spill / auto-bottle → host matches.
- [ ] Client clicks Remove → disappears on both, items drop once.
- [ ] Rename one of two markers on the same cell, then change its capacity and
      remove it → the other marker keeps its settings and remains on every peer.
- [ ] Move the same marker's slider on host and client within 0.2 seconds → every
      peer converges on the same value.
- [ ] Host fills a marker with auto-drop on → disappears on both when full.
- [ ] Save + reload on the host, client rejoins → settings survive.
- [ ] Same as above with ONI Together **not** installed (single player) → no
      behaviour change, no log spam.
