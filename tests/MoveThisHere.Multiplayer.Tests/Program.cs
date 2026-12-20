using MoveThisHere;
using MoveThisHere.Dev;
using MoveThisHere.Multiplayer;
using ONI_Together_API.Networking;
using ONI_Together.Networking.Packets.Tools.Build;
using ONI_Together.Networking.Packets.World.Buildings;
using ONI_Together.Networking.Packets.World;
using ONI_Together.Networking.Packets.Architecture;
using HarmonyLib;

var failures = 0;
Run("Build hooks select the exact upstream signatures", InstallBuildHooks);
Run("Only the current BuildPacket can be filtered", ScopedBuildPackets);
Run("Nested builds restore placement evidence after exceptions", NestedBuilds);
Run("Nested marker placements belong only to the inner call", NestedMarkers);
Run("Solo placement and dispatch are untouched", SoloBuild);
Run("A marker on an occupied cell ignores the packet instant flag", OccupiedCell);
Run("Instant and replacement builds are sent and legitimate tile replacement is allowed", VanillaReplacement);
Run("Repeated TryBuild does not create a remote marker", RepeatedBuild);
Run("A new marker on a cell with an existing marker is sent", StackedBuild);
Run("A repeated vanilla TryBuild sends no packet", RepeatedVanillaBuild);
Run("A queued vanilla placement is still sent", QueuedVanillaBuild);
Run("Duplicate incoming vanilla build orders are skipped", DuplicateVanillaPackets);
Run("A solid cell is rejected locally and on the receiving peer", SolidCellBuild);
Run("Move To rejects a hauling point before picking a storage proxy", MoveToHaulingPoint);
Run("A pending move prevents local and received markers from replacing its placer", BuildOverMove);
Run("Local and remote markers both use Vacuum", PlacementMaterial);
Run("Native instant build uses the same material and temperature", InstantPlacementMaterial);
Run("Rename hooks select only SetName and the upstream IPacket sender", InstallRenameHooks);
Run("Cross-language stacks agree across spawn orders and saved names", CrossLanguageNames);
Run("Single player keeps localized numbering and saved titles", SoloNames);
Run("Rebuilding before cleanup reuses a clean address", ReusedAddress);
Run("Rename sends are isolated through nested calls and exceptions", ScopedRenames);
Run("Filter hooks target both exact senders and restore nested calls", ScopedFilters);
Run("Stacked filters converge on host, author and other client without echoes", StackedFilters);
Run("Filter sync rejects stale, ambiguous and wrong-direction edits", FilterAddresses);
Run("Filter join and reconnect request the saved set independently of contents", FilterReconnect);
Run("Saved siblings reserve names before spawn and remain addressable after hosting", IndexLoadOrder);
Run("Cleanup, Unity nulls and reload cannot hide a replacement or revive old addresses", IndexLifecycle);
Run("Each simulated peer owns its marker index, confirmations and poll clock", IndexPeers);
Run("Catch-up survives removal, addition and new ambiguity inside a send", IndexMutation);
Run("Lookup and numbering stay on one cell and catch-up is linear even for a stack", IndexScale);
Run("A lone marker rejects stale names including storage snapshots", StaleSingleName);
Run("Stale marker name never updates or removes another marker", StaleName);
Run("Stacked markers require a unique exact name for updates and removal", MatchStackedMarkers);
Run("A rename changes the same stacked marker on host and client", RenameStackedMarker);
Run("Despawn requests clean up ghost copies only when the host cell is empty", DespawnGhost);
Run("Removing two stacked markers quickly sends one request per marker", StackedRemovalRequests);
Run("Stored contents follow the host's marker and never clear it", StorageFollowsHost);
Run("A client asks the host for contents and receives them", StorageRequest);
Run("Client adopts the host's NetId instead of a second stack", StorageAdoptsGhost);
Run("Removal adopts the host's dropped items before deleting the marker", DespawnAppliesDrops);
Run("Concurrent host and client settings converge on every peer", ConcurrentSettings);
Run("Debounced client edit survives an intervening broadcast", ClientEditDuringDebounce);
Run("Debounced host edit is committed locally as well as broadcast", HostEditDuringDebounce);
Run("Different settings merge in either order across three peers", IndependentSettings);
Run("Editing a second field after a broadcast preserves pending values", InterleavedSettings);
Run("The last edit to a field wins even when it returns to its initial value", RepeatedToggle);
Run("Copy settings replaces all four fields, then accepts individual edits", CopySettings);
Run("The host confirms effective settings even for a no-op", EffectiveSettings);
Run("Settings require a unique address and a valid mask", InvalidSettings);
Run("Generic slider sync is suppressed for hauling points only", GenericSliderSuppressed);
Run("Harness command lines keep a quoted name in one argument", HarnessQuotedArguments);
Run("Harness command lines skip comments and blanks silently", HarnessSkipLines);
Run("Harness command lines report broken quoting and a bare tag", HarnessBadLines);
return failures == 0 ? 0 : 1;

void Run(string name, Action test)
{
    try
    {
        test();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception error)
    {
        failures++;
        Console.Error.WriteLine($"FAIL {name}: {error.Message}");
    }
}

static void RepeatedBuild()
{
    var (_, remote) = PlaceOnce();
    const int cell = 5;
    var sent = TryBuild(cell, createsBuilding: false);
    if (sent != null) BuildPacketPatch.Prefix(sent);
    Equal(true, ReferenceEquals(remote, Grid.Objects[cell, 0]), "Existing remote marker was preserved");
}

static void PlacementMaterial()
{
    var (local, remote) = PlaceOnce();
    Equal("Vacuum", remote.Material, "Remote material");
    Equal(remote.Material, local.Material, "Local material");
    Equal(false, DebugHandler.InstantBuildMode, "Debug flag restored after a normal build");
}

static void StackedBuild()
{
    var (local, remote) = PlaceOnce();
    const int cell = 5;
    Grid.Objects[cell, 0] = local;
    var packet = TryBuild(cell, createsBuilding: true);
    Equal(true, packet != null && packet.IsInstant, "New placement sent despite the occupied layer");
    Grid.Objects[cell, 0] = remote;
    BuildPacketPatch.Prefix(packet);
    Equal(false, ReferenceEquals(remote, Grid.Objects[cell, 0]), "New remote marker was placed");
}

static void SolidCellBuild()
{
    const int cell = 6;
    MP.UsePeer(1);
    Grid.Solid[cell] = true;
    try
    {
        Equal<BuildPacket>(null, TryBuild(cell, createsBuilding: false), "Rejected placement was not sent");
        Equal(false, BuildPacketPatch.Prefix(new BuildPacket(cell, true)), "Rejected packet did not fall through");
        Equal<UnityEngine.GameObject>(null, Grid.Objects[cell, 0], "Solid cell remained empty");
    }
    finally { Grid.Solid[cell] = false; }
}

static void MoveToHaulingPoint()
{
    const int cell = 16;
    const int layer = (int)ObjectLayer.MovePlacer;
    var point = new HaulingPoint(cell, "Top");
    var sibling = new HaulingPoint(cell, "Bottom");
    MP.UsePeer(1, sibling);
    void Check(bool allowed, string reason)
    {
        bool preview = true;
        MovePlacerConflict.Preview.Postfix(cell, ref preview);
        Equal(allowed, preview, "Preview: " + reason);
        Equal(allowed, MovePlacerConflict.Move.Prefix(cell), "Direct order: " + reason);
    }
    try
    {
        MP.InSession = false;
        Grid.Objects[cell, layer] = new UnityEngine.GameObject("HaulingPoint", 293f, point);
        Check(false, "solo");
        MP.InSession = true;
        Grid.Objects[cell, layer] = null;
        Check(false, "sibling still registered after the top marker was removed");
        HaulingPointIndex.Current.Unregister(sibling);
        Check(true, "last marker removed");
        Grid.Objects[cell, layer] = new UnityEngine.GameObject("MovePickupablePlacer") { MoveOrder = new() };
        Check(true, "multiple vanilla moves to one destination");
        bool denied = false;
        MovePlacerConflict.Preview.Postfix(cell, ref denied);
        Equal(false, denied, "Vanilla rejection preserved");
        MP.UsePeer(2);
        Grid.Objects[cell, layer] = new UnityEngine.GameObject("HaulingPoint", 293f, point);
        Check(false, "client slot occupied before spawn or during deferred cleanup");
    }
    finally
    {
        Grid.Objects[cell, layer] = null;
        MP.InSession = true;
        MP.UsePeer(1);
    }
}

static void BuildOverMove()
{
    const int cell = 17;
    const int layer = (int)ObjectLayer.MovePlacer;
    var tool = new UnityEngine.GameObject("Preview") { BuildingComponent = new Building { Def = Assets.HaulingPoint } };
    var placer = new UnityEngine.GameObject("MovePickupablePlacer") { MoveOrder = new() };
    Grid.Objects[cell, layer] = placer;
    try
    {
        bool allowed = false;
        string reason = STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_OCCUPIED;
        BuildingDef_IsValidPlaceLocation_HaulingPoint_Patch.Postfix(tool, cell, ref allowed, ref reason);
        Equal(false, allowed, "Occupied move placer cannot be overridden locally");
        Equal(false, BuildPacketPatch.Prefix(new BuildPacket(cell, true)), "Received build handled");
        Equal(placer, Grid.Objects[cell, layer], "Original move placer survived");
        Grid.Objects[cell, layer] = new UnityEngine.GameObject("HaulingPoint", 293f, new HaulingPoint(cell, "First"));
        BuildingDef_IsValidPlaceLocation_HaulingPoint_Patch.Postfix(tool, cell, ref allowed, ref reason);
        Equal(true, allowed, "Hauling points can still stack");
    }
    finally { Grid.Objects[cell, layer] = null; }
}

static void RepeatedVanillaBuild()
{
    MP.UsePeer(1);
    const int cell = 7;
    Grid.Objects[cell, (int)ObjectLayer.Building] = null;

    var first = TryBuildDef(Assets.Drywall, cell, createsBuilding: true, viaInstantiate: true);
    Equal(true, first != null, "The actual placement was sent");
    Equal(false, first.IsInstant, "A vanilla placement keeps its real instant-build flag");

    var repeated = TryBuildDef(Assets.Drywall, cell, createsBuilding: false, viaInstantiate: false);
    Equal<BuildPacket>(null, repeated, "A repeated TryBuild on the same cell sent no packet");
}

static void QueuedVanillaBuild()
{
    MP.UsePeer(1);
    const int cell = 9;
    Grid.Objects[cell, (int)ObjectLayer.Building] = null;

    var packet = TryBuildDef(Assets.Drywall, cell, createsBuilding: true, viaInstantiate: true);
    Equal(true, packet != null, "BuildingDef.Instantiate marked the call as placed");
    Equal<UnityEngine.GameObject>(null, Grid.Objects[cell, (int)ObjectLayer.Building],
        "The queued object is not registered on the layer yet");
}

static void DuplicateVanillaPackets()
{
    MP.UsePeer(2);
    const int cell = 10;
    Grid.Objects[cell, (int)ObjectLayer.Building] = null;
    UnityEngine.Time.frameCount++;

    var packet = new BuildPacket(cell, false, Assets.Drywall);
    Equal(true, BuildPacketPatch.Prefix(packet), "The first order was allowed");
    Equal(false, BuildPacketPatch.Prefix(packet), "A repeat in the same frame was skipped");
    Equal(true, BuildPacketPatch.Prefix(new BuildPacket(cell, false, Assets.Drywall)
        { Orientation = Orientation.Rotated }), "Different orientation in the same frame");
    Equal(true, BuildPacketPatch.Prefix(new BuildPacket(cell, false, Assets.Drywall)
        { Material = "Granite" }), "Different primary material in the same frame");
    Equal(true, BuildPacketPatch.Prefix(new BuildPacket(cell, false, Assets.Drywall)
        { ObjectLayer = ObjectLayer.Replacement }), "Unrecognized layer passed through");

    Grid.Objects[cell, (int)ObjectLayer.Building] = new UnityEngine.GameObject("Unobtanium", 293f, null)
    {
        BuildingComponent = new Building { Def = Assets.Drywall },
        ConstructableComponent = new Constructable(),
    };
    UnityEngine.Time.frameCount++;
    Equal(false, BuildPacketPatch.Prefix(packet), "An existing blueprint on the cell was skipped");

    Grid.Objects[cell, (int)ObjectLayer.Building].ConstructableComponent = null;
    Grid.Objects[cell, (int)ObjectLayer.Building].CompleteComponent = new BuildingComplete();
    UnityEngine.Time.frameCount++;
    Equal(false, BuildPacketPatch.Prefix(packet), "An existing complete building on the cell was skipped");
}

static void InstantPlacementMaterial()
{
    DebugHandler.InstantBuildMode = true;
    try
    {
        var (local, remote) = PlaceOnce();
        Equal((remote.Material, remote.Temperature), (local.Material, local.Temperature), "Local material and temperature");
        Equal(true, DebugHandler.InstantBuildMode, "Debug flag restored after an instant build");
    }
    finally { DebugHandler.InstantBuildMode = false; }
}

static (UnityEngine.GameObject Local, UnityEngine.GameObject Remote) PlaceOnce()
{
    const int cell = 5;
    MP.UsePeer(1);
    Grid.Objects[cell, 0] = null;
    var packet = TryBuild(cell, createsBuilding: true);
    Equal(true, packet.IsInstant, "The outgoing placement describes a complete marker");
    var local = Grid.Objects[cell, 0];
    Grid.Objects[cell, 0] = null;
    BuildPacketPatch.Prefix(packet);
    return (local, Grid.Objects[cell, 0]);
}

static BuildPacket TryBuild(int cell, bool createsBuilding)
    => TryBuildDef(Assets.HaulingPoint, cell, createsBuilding, viaInstantiate: false);

// Model the game's successful/rejected paths and the upstream postfix's unconditional
// packet construction. The real send prefix decides whether the packet leaves.
static BuildPacket TryBuildDef(BuildingDef def, int cell, bool createsBuilding, bool viaInstantiate)
{
    var tool = new BuildTool { Def = def };
    bool instant = DebugHandler.InstantBuildMode;
    BuildToolPatch.Prefix(tool, cell, def, out var previous);
    try
    {
        Equal(instant, DebugHandler.InstantBuildMode, "Debug flag during local placement");
        if (createsBuilding)
        {
            if (viaInstantiate)
                BuildToolPatch.NoteInstantiated(def, new Vector3(cell), new UnityEngine.GameObject("Granite", 290f, null));
            else
                def.Build(cell, Orientation.Default, null, [new Tag(instant ? "Unobtanium" : "Vacuum")],
                    instant ? 500f : 293.15f, "DEFAULT_FACADE", false, 0);
        }

        var packet = new BuildPacket(cell, DebugHandler.InstantBuildMode, def);
        bool send = BuildToolPatch.BeforeSend(packet);
        Equal(instant, DebugHandler.InstantBuildMode, "Debug flag during packet send");
        return send ? packet : null;
    }
    finally { BuildToolPatch.Finalizer(previous); }
}

static void InstallBuildHooks()
{
    var harmony = new Harmony();
    BuildPacketPatch.Apply(harmony);
    Equal(4, harmony.Patches.Count, "Only dispatch, sender and vanilla placement methods are patched");
    var sender = typeof(ONI_Together.Networking.PacketSender).GetMethod("SendToAllOtherPeers", [typeof(IPacket)]);
    var dispatch = typeof(BuildPacket).GetMethod("OnDispatched", Type.EmptyTypes);
    var tool = AccessTools.Method(typeof(BuildTool), "TryBuild", [typeof(int)]);
    var instantiate = typeof(BuildingDef).GetMethod("Instantiate");
    Equal(typeof(BuildToolPatch).GetMethod(nameof(BuildToolPatch.NoteInstantiated)),
        harmony.Patches[instantiate].Postfix, "Instantiation postfix");
    Equal(typeof(BuildToolPatch).GetMethod(nameof(BuildToolPatch.BeforeSend)), harmony.Patches[sender].Prefix, "Sender");
    Equal(typeof(BuildPacketPatch).GetMethod(nameof(BuildPacketPatch.Prefix)), harmony.Patches[dispatch].Prefix, "Receiver");
    Equal(typeof(BuildToolPatch).GetMethod(nameof(BuildToolPatch.Prefix)), harmony.Patches[tool].Prefix, "Tool prefix");
    Equal(typeof(BuildToolPatch).GetMethod(nameof(BuildToolPatch.Finalizer)), harmony.Patches[tool].Finalizer, "Tool finalizer");
}

static void ScopedBuildPackets()
{
    const int cell = 11;
    var packet = new BuildPacket(cell, false);
    Equal(true, BuildToolPatch.BeforeSend(packet), "Outside TryBuild");
    BuildToolPatch.Prefix(new BuildTool(), cell, Assets.HaulingPoint, out var state);
    try
    {
        Equal(true, BuildToolPatch.BeforeSend(new HaulingPointStatePacket()), "Unrelated message");
        Equal(true, BuildToolPatch.BeforeSend(new OtherBuildPacket(cell)), "Subclass");
        Equal(true, BuildToolPatch.BeforeSend(new BuildPacket(cell + 1, false)), "Different cell");
        Equal(true, BuildToolPatch.BeforeSend(new BuildPacket(cell, false, Assets.Drywall)
            { ObjectLayer = ObjectLayer.MovePlacer }), "Different prefab");
        Equal(true, BuildToolPatch.BeforeSend(new BuildPacket(cell, false)
            { ObjectLayer = ObjectLayer.Building }), "Different layer");
        Equal(true, BuildToolPatch.BeforeSend(new BuildPacket(cell, false)
            { Orientation = Orientation.Rotated }), "Different orientation");
        Equal(false, BuildToolPatch.BeforeSend(packet), "Rejected marker");
        Equal(false, packet.IsInstant, "No mutation of suppressed packet");
    }
    finally { BuildToolPatch.Finalizer(state); }
    Equal(true, BuildToolPatch.BeforeSend(packet), "After finalizer");
}

static void NestedBuilds()
{
    const int cell = 12;
    var def = Assets.Drywall;
    var packet = new BuildPacket(cell, false, def);
    BuildToolPatch.Prefix(new BuildTool { Def = def }, cell, def, out var outer);
    try
    {
        var blueprint = new UnityEngine.GameObject("Granite", 290f, null);
        BuildToolPatch.NoteInstantiated(Assets.Tile, new Vector3(cell), blueprint);
        BuildToolPatch.NoteInstantiated(def, new Vector3(cell + 1), blueprint);
        BuildToolPatch.NoteInstantiated(def, new Vector3(cell), null);
        Equal(false, BuildToolPatch.BeforeSend(packet), "Unrelated instantiations");
        BuildToolPatch.NoteInstantiated(def, new Vector3(cell), blueprint);
        try
        {
            BuildToolPatch.Prefix(new BuildTool { Def = def }, cell, def, out var inner);
            try
            {
                Equal(false, BuildToolPatch.BeforeSend(packet), "Nested drag has its own evidence");
                throw new OperationCanceledException();
            }
            finally { BuildToolPatch.Finalizer(inner); }
        }
        catch (OperationCanceledException) { }
        Equal(true, BuildToolPatch.BeforeSend(packet), "Outer queued build survived");
    }
    finally { BuildToolPatch.Finalizer(outer); }
}

static void NestedMarkers()
{
    const int cell = 11;
    var def = Assets.HaulingPoint;
    BuildToolPatch.Prefix(new BuildTool(), cell, def, out var outer);
    try
    {
        Equal(true, TryBuild(cell, createsBuilding: true).IsInstant, "Inner placement sent");
        Equal(false, BuildToolPatch.BeforeSend(new BuildPacket(cell, false)), "Outer drag placed nothing");
        def.Build(cell, Orientation.Default, null, [new Tag("Vacuum")], 293.15f, "", false, 0);
        Equal<BuildPacket>(null, TryBuild(cell, createsBuilding: false), "Nested repetition");
        Equal(true, BuildToolPatch.BeforeSend(new BuildPacket(cell, false)), "Outer placement survived");
    }
    finally { BuildToolPatch.Finalizer(outer); }
}

static void SoloBuild()
{
    MP.InSession = false;
    try
    {
        var packet = TryBuild(13, createsBuilding: false);
        Equal(false, packet.IsInstant, "Sender untouched");
        Equal(true, BuildPacketPatch.Prefix(packet), "Dispatch untouched");
        Equal<UnityEngine.GameObject>(null, Grid.Objects[13, 0], "No remote side effect");
    }
    finally { MP.InSession = true; }
}

static void OccupiedCell()
{
    const int cell = 14;
    var wall = Assets.Drywall.Build(cell, Orientation.Default, null, [new Tag("Granite")], 280f, "", false, 0);
    Equal(false, BuildPacketPatch.Prefix(new BuildPacket(cell, false)), "Upstream validation skipped");
    Equal(wall, Grid.Objects[cell, (int)ObjectLayer.Building], "Original building untouched");
    Equal(("Vacuum", 293.15f), (Grid.Objects[cell, 0].Material, Grid.Objects[cell, 0].Temperature), "Marker");
}

static void VanillaReplacement()
{
    const int cell = 15;
    var def = Assets.Tile;
    DebugHandler.InstantBuildMode = true;
    try
    {
        var instant = TryBuildDef(def, cell, createsBuilding: true, viaInstantiate: false);
        Equal(true, instant.IsInstant, "Vanilla instant build");
        Equal("Unobtanium", Grid.Objects[cell, (int)def.ObjectLayer].Material, "Material was not normalized");
    }
    finally { DebugHandler.InstantBuildMode = false; }
    Grid.Objects[cell, (int)def.ObjectLayer].Primary.Element = new Element { tag = new Tag("Unobtanium") };
    var packet = new BuildPacket(cell, false, def);
    Equal(false, BuildPacketPatch.Prefix(new BuildPacket(cell, false, def) { Material = "Unobtanium" }),
        "Same material completed tile");
    Equal(true, BuildPacketPatch.Prefix(packet), "Different material may replace the same tile def");
    BuildToolPatch.Prefix(new BuildTool { Def = def }, cell, def, out var state);
    try
    {
        Grid.Objects[cell, (int)def.ReplacementLayer] = new UnityEngine.GameObject("SandStone", 293f, null)
        {
            BuildingComponent = new Building { Def = def }, ConstructableComponent = new Constructable(),
        };
        Equal(true, BuildToolPatch.BeforeSend(packet), "Replacement slot changed");
    }
    finally { BuildToolPatch.Finalizer(state); }
    UnityEngine.Time.frameCount++;
    Equal(false, BuildPacketPatch.Prefix(packet), "Already queued replacement");
}

static void InstallRenameHooks()
{
    var harmony = new Harmony();
    HaulingPointRenamePatch.Apply(harmony);
    Equal(2, harmony.Patches.Count, "Only SetName and sender are patched");
    var sender = typeof(ONI_Together.Networking.PacketSender).GetMethod("SendToAllOtherPeers", [typeof(IPacket)]);
    var set = typeof(UserNameable).GetMethod("SetName", [typeof(string)]);
    Equal(typeof(HaulingPointRenamePatch).GetMethod(nameof(HaulingPointRenamePatch.BeforeSend)),
        harmony.Patches[sender].Prefix, "Exact sender overload");
    Equal(typeof(HaulingPointRenamePatch).GetMethod(nameof(HaulingPointRenamePatch.BeforeSetName)),
        harmony.Patches[set].Prefix, "SetName prefix");
    Equal(typeof(HaulingPointRenamePatch).GetMethod(nameof(HaulingPointRenamePatch.Finalizer)),
        harmony.Patches[set].Finalizer, "SetName finalizer");
}

static void CrossLanguageNames()
{
    UserNameable.GenericSends.Clear();
    PacketSenderAPI.Pending.Clear();
    foreach (var (peer, title) in new[] { (1UL, "Hauling Point"), (2UL, "搬运点") })
    {
        string[] saved = ["搬运点 #1", "Hauling Point #2", "HaulingPoint #1", "HaulingPoint #3",
            "HaulingPoint #2147483647", "HaulingPoint #02", "haulingpoint #2", "搬运点", "Hauling Point"];
        var old = saved.Select(name => new HaulingPoint(6, name)).ToArray();
        var first = new HaulingPoint(6, "") { isSpawned = false };
        var second = new HaulingPoint(6, null);
        MP.UsePeer(peer, [.. old, new HaulingPoint(5, "HaulingPoint #2"), first, second]);
        foreach (var point in old)
        {
            HaulingPointNames.AssignOnSpawn(point, title, true);
            point.GetComponent<UserNameable>().SetName(HaulingPointNet.NameOf(point));
        }
        Equal(true, saved.SequenceEqual(old.Select(HaulingPointNet.NameOf)), "Saved names are opaque");

        // UserNameable.OnSpawn runs before the marker on one side and after it on the other.
        var named = first.GetComponent<UserNameable>();
        if (peer == 1) named.SetName(title);
        first.isSpawned = true;
        HaulingPointNames.AssignOnSpawn(first, title, false);
        if (peer == 2) named.SetName(named.savedName);
        HaulingPointNames.AssignOnSpawn(second, title, false);
        Equal(("HaulingPoint #2", "HaulingPoint #4"),
            (named.savedName, HaulingPointNet.NameOf(second)), "First free exact names on this cell");
        HaulingPointNames.AssignOnSpawn(first, title, true);
        Equal("HaulingPoint #2", named.savedName, "Reload preserves the assigned name");
    }
    Equal(0, PacketSenderAPI.Pending.Count, "No rename requests during spawn or load");
    Equal(0, UserNameable.GenericSends.Count, "No generic rename packets during spawn or load");
}

static void SoloNames()
{
    MP.InSession = false;
    try
    {
        foreach (string title in new[] { "Hauling Point", "搬运点" })
        {
            var fresh = new HaulingPoint(4, title);
            var saved = new HaulingPoint(4, title);
            MP.UsePeer(1, fresh, saved, new HaulingPoint(4, title + " #7"));
            HaulingPointNames.AssignOnSpawn(fresh, title, false);
            HaulingPointNames.AssignOnSpawn(saved, title, true);
            Equal(title + " #8", HaulingPointNet.NameOf(fresh), "Original localized maximum plus one");
            Equal(title, HaulingPointNet.NameOf(saved), "Saved title before hosting");
            fresh.GetComponent<UserNameable>().SetName("Solo");
            Equal("Solo", HaulingPointNet.NameOf(fresh), "Solo rename is local");
        }
    }
    finally { MP.InSession = true; }
}

static void ReusedAddress()
{
    const string key = "HaulingPoint #1";
    var old = new HaulingPoint(8, key);
    var fresh = new HaulingPoint(8, "");
    MP.UsePeer(2, old, fresh);
    PacketSenderAPI.Pending.Clear();
    HaulingPointIndex.Current.ConfirmedStorage.Add((8, key));
    HaulingPointNet.RequestDespawn(old);
    old.Removing = true; // Unity still returns this object until the frame ends.
    HaulingPointNames.AssignOnSpawn(fresh, "搬运点", false);
    Equal(key, HaulingPointNet.NameOf(fresh), "Same name as on a peer that already destroyed the old marker");
    Equal(false, HaulingPointIndex.Current.ConfirmedStorage.Contains((8, key)), "New marker must request contents");
    HaulingPointNet.RequestDespawn(fresh);
    Equal(2, PacketSenderAPI.Pending.Count, "New marker has no inherited cooldown");
    HaulingPointNet.ApplyState(new HaulingPointStatePacket { Cell = 8, Key = key, Capacity = 777, Sender = 1, Fields = SettingsFields.All });
    Equal((100f, 777f), (old.Capacity, fresh.Capacity), "Only the live point is addressable");
    PacketSenderAPI.Pending.Clear();
    MP.UsePeer(1, old, fresh);
    UpstreamDeconstructPatch.AnnounceRemoval(new BuildingComplete { gameObject = new("Vacuum", 293, old) });
    Equal(0, PacketSenderAPI.Pending.Count, "Deferred cleanup cannot despawn the replacement");
    UpstreamDeconstructPatch.AnnounceRemoval(new BuildingComplete { gameObject = new("Vacuum", 293, fresh) });
    Equal(2, PacketSenderAPI.Pending.Count, "External deletion still reaches both clients");
    PacketSenderAPI.Pending.Clear();
}

static void ScopedRenames()
{
    var point = new HaulingPoint(9, "Target");
    var named = point.GetComponent<UserNameable>();
    var normal = new UserNameable("Storage") { NetId = named.NetId };
    var matching = new UserNameableChangePacket(named.NetId, "New");
    MP.UsePeer(1, point);
    UserNameable.GenericSends.Clear();
    PacketSenderAPI.Pending.Clear();
    named.OnSet = () =>
    {
        Equal(false, HaulingPointRenamePatch.BeforeSend(matching), "Marker packet");
        Equal(true, HaulingPointRenamePatch.BeforeSend(new OtherRenamePacket(named.NetId, "New")), "Subclass");
        Equal(true, HaulingPointRenamePatch.BeforeSend(new UserNameableChangePacket(1, "New")), "Other NetId");
        Equal(true, HaulingPointRenamePatch.BeforeSend(new UserNameableChangePacket(named.NetId, "Other")), "Other name");
        Equal(true, HaulingPointRenamePatch.BeforeSend(new HaulingPointRenamePacket()), "Mod packet");
        Equal(true, HaulingPointRenamePatch.BeforeSend(new BuildPacket(9, false)), "Build packet");
        normal.SetName("New");
        normal.OnSet = () => throw new ApplicationException();
        try { normal.SetName("New"); }
        catch (ApplicationException) { }
        Equal(false, HaulingPointRenamePatch.BeforeSend(matching), "Outer scope restored");
        throw new ApplicationException();
    };
    try { HaulingPointRenamePatch.SetLocalName(named, "New"); }
    catch (ApplicationException) { }
    Equal(false, MP.Applying, "Applying restored after error");
    Equal(true, HaulingPointRenamePatch.BeforeSend(matching), "Outside SetName");
    Equal("New", UserNameable.GenericSends.Single(), "Ordinary nested rename passes");
    Equal(0, PacketSenderAPI.Pending.Count, "Applying a name never echoes it");
}

static void StaleSingleName()
{
    var point = new HaulingPoint(6, "搬运点 #1");
    const string stale = "Hauling Point #1";
    point.StorageData.items.Add(new UnityEngine.GameObject("Water", 300, null));
    MP.UsePeer(2, point);
    HaulingPointNet.ApplyStorage(new HaulingPointStoragePacket { Cell = 6, Key = stale });
    HaulingPointNet.ApplyRename(new HaulingPointRenamePacket { Cell = 6, Key = stale, Name = "Changed" });
    HaulingPointNet.ApplyState(new HaulingPointStatePacket { Cell = 6, Key = stale, Capacity = 777, Fields = SettingsFields.All });
    HaulingPointNet.ApplyDespawn(new HaulingPointDespawnPacket { Cell = 6, Key = stale });
    Equal(("搬运点 #1", 100f, 1, 0), (HaulingPointNet.NameOf(point), point.Capacity,
        point.StorageData.items.Count, point.Removal.Deletions), "No translation or single-marker fallback");
    MP.UsePeer(1, point);
    PacketSenderAPI.Pending.Clear();
    HaulingPointNet.ApplyStorage(new HaulingPointStoragePacket { Cell = 6, Key = stale, Request = true });
    HaulingPointNet.ApplyRename(new HaulingPointRenamePacket { Cell = 6, Key = "搬运点 #1", Name = "Changed" });
    Equal("搬运点 #1", HaulingPointNet.NameOf(point), "Host ignores rename broadcasts");
    Equal(0, PacketSenderAPI.Pending.Count, "No reply to stale request");
}

static void StaleName()
{
    var other = new HaulingPoint(3, "Marker #1");
    var renamed = new HaulingPoint(3, "New name");
    MP.UsePeer(1, other, renamed);
    PacketSenderAPI.Pending.Clear();

    HaulingPointNet.ApplyState(new HaulingPointStatePacket { Cell = 3, Key = "Old name", Capacity = 200, Sender = 2, Fields = SettingsFields.Capacity });
    HaulingPointNet.ApplyDespawn(new HaulingPointDespawnPacket { Cell = 3, Key = "Old name", Request = true, Sender = 2 });

    Equal((100f, 0), (other.Capacity, other.Removal.Deletions), "Unrelated marker capacity and deletions");
    Equal((100f, 0), (renamed.Capacity, renamed.Removal.Deletions), "Renamed marker capacity and deletions");
    Equal(0, PacketSenderAPI.Pending.Count, "Replies for a stale marker name");
}

static void MatchStackedMarkers()
{
    var first = new HaulingPoint(3, "Same name");
    var second = new HaulingPoint(3, "Same name");
    var target = new HaulingPoint(3, "Unique name");
    var unnamed = new HaulingPoint(3, null);
    var differentCell = new HaulingPoint(7, "Unique name");
    MP.UsePeer(2, first, second, target, unnamed, differentCell);

    HaulingPointNet.ApplyState(new HaulingPointStatePacket { Cell = 3, Key = "Unique name", Capacity = 200, Sender = 1, Fields = SettingsFields.All });
    HaulingPointNet.ApplyState(new HaulingPointStatePacket { Cell = 3, Key = null, Capacity = 0, Sender = 1, Fields = SettingsFields.All });
    HaulingPointNet.ApplyDespawn(new HaulingPointDespawnPacket { Cell = 3, Key = "Same name", Sender = 1 });
    HaulingPointNet.ApplyDespawn(new HaulingPointDespawnPacket { Cell = 3, Key = "Unique name", Sender = 1 });

    Equal((100f, 0), (first.Capacity, first.Removal.Deletions), "First ambiguous marker");
    Equal((100f, 0), (second.Capacity, second.Removal.Deletions), "Second ambiguous marker");
    Equal((200f, 1), (target.Capacity, target.Removal.Deletions), "Unique target marker");
    Equal((0f, 0), (unnamed.Capacity, unnamed.Removal.Deletions), "Unnamed marker");
    Equal((100f, 0), (differentCell.Capacity, differentCell.Removal.Deletions), "Same name at another cell");
}

static void DespawnGhost()
{
    PacketSenderAPI.Pending.Clear();
    MP.UsePeer(1, new HaulingPoint(7, "Marker"));
    HaulingPointNet.ApplyDespawn(new HaulingPointDespawnPacket { Cell = 3, Key = "Marker", Request = true, Sender = 2 });
    Equal(2, PacketSenderAPI.Pending.Count, "Despawn replies to both clients");
    var ghost = new HaulingPoint(3, "Marker");

    var (recipient, packet) = PacketSenderAPI.Pending.Dequeue();
    MP.UsePeer(recipient, ghost);
    packet.OnDispatched();
    Equal(1, ghost.Removal.Deletions, "Deleted client ghost copy");
}

static void StackedRemovalRequests()
{
    var first = new HaulingPoint(9, "First");
    var second = new HaulingPoint(9, "Second");
    MP.UsePeer(2, first, second);
    PacketSenderAPI.Pending.Clear();
    UnityEngine.Time.unscaledTime = 100f;

    HaulingPointNet.RequestDespawn(first);
    HaulingPointNet.RequestDespawn(first);
    HaulingPointNet.RequestDespawn(second);
    Equal(2, PacketSenderAPI.Pending.Count, "One request per marker within the cooldown");

    UnityEngine.Time.unscaledTime = 101.5f;
    HaulingPointNet.RequestDespawn(first);
    Equal(3, PacketSenderAPI.Pending.Count, "Retry allowed after the cooldown");

    UnityEngine.Time.unscaledTime = 50f;
    HaulingPointNet.RequestDespawn(first);
    Equal(4, PacketSenderAPI.Pending.Count, "A clock that went backwards does not block removal");
    PacketSenderAPI.Pending.Clear();
}

static void ScopedFilters()
{
    var harmony = new Harmony();
    HaulingPointFilterPatch.Apply(harmony);
    Equal(6, harmony.Patches.Count, "Filter hook count");
    foreach (string name in new[] { "SendToHost", "SendToAllClients" })
    {
        var send = typeof(ONI_Together.Networking.PacketSender).GetMethod(name,
            [typeof(IPacket), typeof(ONI_Together.Networking.PacketSendMode)]);
        Equal(nameof(HaulingPointFilterPatch.BeforeSend), harmony.Patches[send].Prefix.Name, name);
    }
    foreach (string name in new[] { "AddTagToFilter", "RemoveTagFromFilter" })
        Equal(nameof(HaulingPointFilterPatch.Finalizer), harmony.Patches[typeof(TreeFilterable).GetMethod(name)].Finalizer.Name, name);

    PacketSenderAPI.Pending.Clear();
    var point = new HaulingPoint(5, "A");
    MP.UsePeer(2, point);
    var tree = point.Tree;
    tree.Spawn();
    var bin = new TreeFilterable(null, 5) { NetId = 5 };
    var packet = new BuildingConfigPacket(5, 5, "Water");
    tree.OnUpdate = () =>
    {
        bool Pass(object p) => HaulingPointFilterPatch.BeforeSend(p);
        Equal(false, Pass(packet), "Matching add");
        Equal(true, Pass(new BuildingConfigPacket(5, 5, "Water", false)), "Remove during add");
        Equal(true, Pass(new BuildingConfigPacket(6, 5, "Water")), "Other cell");
        Equal(true, Pass(new BuildingConfigPacket(5, 7, "Water")), "Other id");
        Equal(true, Pass(new BuildingConfigPacket(5, 5, "Ice")), "Other tag");
        Equal(true, Pass(new BuildingConfigPacket(5, 5, "Water") { ConfigType = BuildingConfigType.Float }), "Other kind");
        Equal(true, Pass(new BuildingConfigPacket(5, 5, "Water") { ConfigHash = "StorageSweepOnly".GetHashCode() }), "Other config");
        Equal(true, Pass(new OtherConfigPacket()), "Subclass");
        Equal(true, Pass(new HaulingPointFilterPacket()), "Mod packet");
        bin.AddTagToFilter(new Tag("Water"));
        Equal(1, bin.GenericSends, "Nested ordinary bin");
        bin.OnUpdate = () => throw new ApplicationException();
        try { bin.RemoveTagFromFilter(new Tag("Water")); }
        catch (ApplicationException) { }
        Equal(false, Pass(packet), "Outer scope restored");
        throw new ApplicationException();
    };
    try { tree.AddTagToFilter(new Tag("Water")); }
    catch (ApplicationException) { }
    Equal(1, bin.GenericSends, "Reached nested send");
    Equal(true, HaulingPointFilterPatch.BeforeSend(packet), "Exception ended marker scope");
    tree.OnUpdate = null;
    point.Filters.Flush(point);
    PacketSenderAPI.Pending.Clear();
    MP.InSession = false;
    try
    {
        tree.RemoveTagFromFilter(new Tag("Water"));
        point.Filters.Flush(point);
        Equal(0, tree.GetTags().Count, "Solo game still edits the filter");
        Equal(0, PacketSenderAPI.Pending.Count, "Solo network traffic");
    }
    finally { MP.InSession = true; }
}

static void StackedFilters()
{
    PacketSenderAPI.Pending.Clear();
    var peers = Enumerable.Range(0, 3).Select(_ => new[] { new HaulingPoint(4, "A"), new HaulingPoint(4, "B") }).ToArray();
    foreach (var p in peers.SelectMany(pair => pair)) p.Tree.Spawn();
    void Use(ulong id) => MP.UsePeer(id, peers[id - 1]);
    void Deliver(params ulong[] recipients)
    {
        foreach (var id in recipients)
        {
            var (recipient, packet) = PacketSenderAPI.Pending.Dequeue();
            Equal(id, recipient, "Filter recipient");
            Use(id);
            packet.OnDispatched();
            foreach (var p in peers[id - 1]) p.Filters.Flush(p);
        }
        Equal(0, PacketSenderAPI.Pending.Count, "No extra sends");
    }
    void Check(string a, string b)
    {
        foreach (var pair in peers)
        {
            Equal(a, string.Join(",", pair[0].Tree.GetTags()), "A");
            Equal(b, string.Join(",", pair[1].Tree.GetTags()), "B");
            Equal(0, pair.Sum(p => p.Tree.GenericSends), "No shared NetId sends");
        }
    }

    Use(2);
    var author = peers[1][0];
    author.Tree.AddTagToFilter(new Tag("SandStone"));
    author.Tree.AddTagToFilter(new Tag("Ice"));
    author.Tree.RemoveTagFromFilter(new Tag("Ice"));
    author.Filters.Flush(author);
    Equal(1, PacketSenderAPI.Pending.Count, "Single batch");
    Deliver(1, 2, 3);
    Use(1);
    var host = peers[0][1];
    host.Tree.AddTagToFilter(new Tag("Water"));
    host.Filters.Flush(host);
    Deliver(2, 3);
    Check("SandStone", "Water");
    Use(2);
    author.Tree.AddTagToFilter(new Tag("SandStone"));
    author.Tree.RemoveTagFromFilter(new Tag("Ice"));
    author.Tree.UpdateFilters([new Tag("SandStone")]);
    author.Tree.AddTagToFilter(new Tag("Ice"));
    author.Tree.RemoveTagFromFilter(new Tag("Ice"));
    author.Filters.Flush(author);
    Deliver();
    author.Tree.AddTagToFilter(new Tag("Ice"));
    Use(1);
    var other = peers[0][0];
    other.Tree.UpdateFilters([new Tag("Water")]);
    other.Filters.Flush(other);
    Deliver(2, 3, 1, 2, 3);
    foreach (var pair in peers) Equal(true, pair[0].Tree.GetTags().SetEquals([new Tag("Ice"), new Tag("SandStone")]), "Unsent edit survived");
    Use(2);
    // The host's earlier clear arrives while a client has an unsent edit.
    author.Tree.RemoveTagFromFilter(new Tag("Ice"));
    author.Tree.RemoveTagFromFilter(new Tag("SandStone"));
    Use(1);
    other.Tree.UpdateFilters([]);
    other.Filters.Flush(other);
    Deliver(2, 3, 1, 2, 3);
    Check("", "Water");
    Use(3);
    var client = peers[2][1];
    client.Tree.UpdateFilters([]);
    client.Filters.Flush(client);
    Deliver(1, 2, 3);
    Check("", "");
}

static void FilterAddresses()
{
    PacketSenderAPI.Pending.Clear();
    var point = new HaulingPoint(7, "A");
    var duplicate = new HaulingPoint(7, "A");
    MP.UsePeer(1, point, duplicate);
    point.Tree.Spawn("Water");
    duplicate.Tree.Spawn();
    var edit = new HaulingPointFilterPacket { Cell = 7, Key = "A", Request = true, Tags = ["Ice"] };
    edit.OnDispatched();
    duplicate.Tree.AddTagToFilter(new Tag("Copper"));
    duplicate.Filters.Flush(duplicate);
    Equal(0, PacketSenderAPI.Pending.Count, "Ambiguous incoming and outgoing edits");
    Equal("Water", point.Tree.GetTags().Single().Name, "Ambiguous target");
    MP.UsePeer(2, point, duplicate);
    edit.Request = false;
    edit.OnDispatched();
    point.Filters.Poll(point);
    Equal("Water", point.Tree.GetTags().Single().Name, "Ambiguous broadcast");
    Equal(0, PacketSenderAPI.Pending.Count, "No ambiguous query");
    MP.UsePeer(1, point, duplicate);
    edit.Request = true;
    duplicate.Removing = true;
    point.GetComponent<UserNameable>().SetName("New");
    PacketSenderAPI.Pending.Clear();
    edit.OnDispatched();
    edit.Key = "New";
    edit.Request = false;
    edit.OnDispatched();
    Equal("Water", point.Tree.GetTags().Single().Name, "Host ignores stale keys and broadcasts");
    MP.UsePeer(2, point);
    edit.Request = true;
    edit.OnDispatched();
    Equal("Water", point.Tree.GetTags().Single().Name, "Client ignores proposals");
    MP.UsePeer(1, point);
    point.Tree.OnUpdate = () => Equal(true, MP.Applying, "Network edit guard");
    edit.OnDispatched();
    Equal(false, MP.Applying, "Guard restored");
    Equal("Ice", point.Tree.GetTags().Single().Name, "Current name");
    Equal(2, PacketSenderAPI.Pending.Count, "One ack per client");
    PacketSenderAPI.Pending.Clear();
    point.Tree.OnUpdate = () => throw new ApplicationException();
    edit.Tags = ["Copper"];
    try { FilterSync.Apply(edit); }
    catch (ApplicationException) { }
    Equal(false, MP.Applying, "Guard restored after exception");
}

static void FilterReconnect()
{
    PacketSenderAPI.Pending.Clear();
    var host = new HaulingPoint(5, "搬运点 #1");
    var client = new HaulingPoint(5, "搬运点 #1");
    host.Tree.Spawn("SandStone");
    client.Tree.Spawn("Water");
    void Poll()
    {
        MP.UsePeer(2, client);
        HaulingPointIndex.Current.ConfirmedStorage.Add((5, HaulingPointNet.NameOf(client)));
        UnityEngine.Time.unscaledTime += 3;
        StorageSync.Tick();
    }
    void CatchUp(string material)
    {
        Poll();
        var (id, request) = PacketSenderAPI.Pending.Dequeue();
        Equal(1UL, id, "Poll host");
        Equal(true, request is HaulingPointFilterPacket { Request: true, Tags: null }, "Read only");
        MP.UsePeer(1, host);
        request.OnDispatched();
        MP.UsePeer(2, client);
        PacketSenderAPI.Pending.Dequeue().Packet.OnDispatched();
        PacketSenderAPI.Pending.Dequeue(); // sibling client
        client.Filters.Flush(client);
        Poll();
        Equal(material, client.Tree.GetTags().Single().Name, "Saved filter restored");
        Equal(0, PacketSenderAPI.Pending.Count, "Load and confirmed poll send nothing");
    }
    Poll();
    PacketSenderAPI.Pending.Clear(); // lost first answer
    CatchUp("SandStone");
    MP.InSession = false;
    try { StorageSync.Tick(); }
    finally { MP.InSession = true; }
    MP.UsePeer(1, host);
    host.Tree.UpdateFilters([new Tag("Ice")]);
    host.Filters.Flush(host);
    PacketSenderAPI.Pending.Clear();
    CatchUp("Ice");
    new HaulingPointRenamePacket { Cell = 5, Key = "搬运点 #1", Name = "New" }.OnDispatched();
    Poll();
    Equal(true, PacketSenderAPI.Pending.Dequeue().Packet is HaulingPointFilterPacket { Key: "New", Tags: null },
        "A rename asks again at the new address");
    Equal(0, PacketSenderAPI.Pending.Count, "No stale address query");
    HaulingPointIndex.Current.ConfirmedStorage.Clear();
}

static void IndexLoadOrder()
{
    foreach (bool solo in new[] { true, false })
    {
        MP.InSession = !solo;
        try
        {
            MP.UsePeer(1);
            Game.Instance = new Game();
            var index = HaulingPointIndex.Current;
            var first = new HaulingPoint(5, "") { isSpawned = false };
            var later = new HaulingPoint(5, "") { isSpawned = false };
            string reserved = solo ? "搬运点 #7" : "HaulingPoint #1";
            // SaveLoadRoot deserializes components before Start. UserNameable
            // may itself deserialize after HaulingPoint on the same object.
            index.Register(first);
            index.Register(later);
            later.GetComponent<UserNameable>().savedName = reserved;
            first.isSpawned = true;
            index.Register(first);
            HaulingPointNames.AssignOnSpawn(first, "搬运点", true);
            Equal(solo ? "搬运点 #8" : "HaulingPoint #2", HaulingPointNet.NameOf(first), "Reserved before spawn");
            later.isSpawned = true;
            index.Register(later);
            HaulingPointNames.AssignOnSpawn(later, "搬运点", true);
            Equal(2, index.Snapshot().Count, "Registration is idempotent");
            MP.InSession = true;
            Equal(later, HaulingPointNet.Find(5, reserved), "Visible after hosting");
            later.GetComponent<UserNameable>().SetName("Edited");
            Equal(null, HaulingPointNet.Find(5, reserved), "Old name released");
            Equal(later, HaulingPointNet.Find(5, "Edited"), "Live name");
        }
        finally { MP.InSession = true; PacketSenderAPI.Pending.Clear(); }
    }
}

static void IndexLifecycle()
{
    var old = new HaulingPoint(2, "A");
    var sibling = new HaulingPoint(2, "B");
    MP.UsePeer(2, old, sibling);
    var index = HaulingPointIndex.Current;
    old.Removing = true;
    var replacement = new HaulingPoint(2, "A");
    index.Register(replacement);
    Equal(replacement, HaulingPointNet.Find(2, "A"), "Removing point skipped before cleanup");
    index.Unregister(old);
    Equal(replacement, HaulingPointNet.Find(2, "A"), "Deferred cleanup");
    sibling.gameObject.activeInHierarchy = false;
    Equal(null, HaulingPointNet.Find(2, "B"), "Inactive");
    sibling.gameObject.activeInHierarchy = true;
    Equal(sibling, HaulingPointNet.Find(2, "B"), "Reactivated");
    sibling.Destroyed = true;
    Equal(null, HaulingPointNet.Find(2, "B"), "Unity null");
    Equal(1, index.Snapshot().Count, "Destroyed entry pruned");
    index.ConfirmedStorage.Add((2, "A"));
    index.LastRequestAt.Add((2, "A"), UnityEngine.Time.unscaledTime);

    // A scene transition can bypass every remaining OnCleanUp.
    Game.Instance = null;
    Equal(null, HaulingPointNet.Find(2, "A"), "Outside a game");
    Game.Instance = new Game();
    var loaded = new HaulingPoint(2, "A");
    var next = HaulingPointIndex.Current;
    Equal(null, HaulingPointNet.Find(2, "A"), "No stale marker");
    next.Register(loaded);
    next.Unregister(replacement);
    Equal(loaded, HaulingPointNet.Find(2, "A"), "Late cleanup from previous game");
    Equal((0, 0), (next.ConfirmedStorage.Count, next.LastRequestAt.Count), "No stale address state");
    next.Unregister(loaded);
    Equal(null, HaulingPointNet.Find(2, "A"), "External cleanup without Removing");
}

static void IndexPeers()
{
    PacketSenderAPI.Pending.Clear();
    var peers = Enumerable.Range(1, 3).Select(_ => new HaulingPoint(6, "Same")).ToArray();
    void Use(int id)
    {
        MP.UsePeer((ulong)id, peers[id - 1]);
        Equal(peers[id - 1], HaulingPointNet.Find(6, "Same"), "Peer-local address");
    }
    foreach (int id in new[] { 1, 2, 3 })
    {
        Use(id);
        peers[id - 1].Tree.Spawn();
    }
    foreach (int id in new[] { 2, 3 })
    {
        Use(id);
        StorageSync.Tick();
        Equal(2, PacketSenderAPI.Pending.Count, "Both queries on the same frame");
        PacketSenderAPI.Pending.Clear();
        new HaulingPointStoragePacket { Cell = 6, Key = "Same" }.OnDispatched();
        new HaulingPointFilterPacket { Cell = 6, Key = "Same", Tags = ["Ice"] }.OnDispatched();
    }
    Use(2);
    MP.InSession = false;
    try { StorageSync.Tick(); }
    finally { MP.InSession = true; }
    UnityEngine.Time.unscaledTime += 3;
    Use(1);
    StorageSync.Tick();
    Use(3);
    StorageSync.Tick();
    Equal(0, PacketSenderAPI.Pending.Count, "Other client stays confirmed");
    Use(2);
    StorageSync.Tick();
    Equal(2, PacketSenderAPI.Pending.Count, "Reconnected client requests both snapshots");
    PacketSenderAPI.Pending.Clear();
}

static void IndexMutation()
{
    var points = new[] { new HaulingPoint(2, "A"), new HaulingPoint(2, "B"), new HaulingPoint(2, "C") };
    MP.UsePeer(2, points);
    foreach (var point in points) point.Tree.Spawn();
    var index = HaulingPointIndex.Current;
    PacketSenderAPI.Pending.Clear();
    PacketSenderAPI.OnSend = () =>
    {
        PacketSenderAPI.OnSend = null;
        string key = ((HaulingPointFilterPacket)PacketSenderAPI.Pending.Peek().Packet).Key;
        var current = HaulingPointNet.Find(2, key);
        var rest = points.Where(p => p != current).ToArray();
        index.Unregister(current);
        index.Unregister(rest[0]);
        index.Register(new HaulingPoint(2, HaulingPointNet.NameOf(rest[1])));
        index.Register(new HaulingPoint(3, "New"));
    };
    try { StorageSync.Tick(); }
    finally { PacketSenderAPI.OnSend = null; }
    Equal(2, PacketSenderAPI.Pending.Count, "Removed markers skipped and additions deferred");
    Equal(true, PacketSenderAPI.Pending.Dequeue().Packet is HaulingPointFilterPacket, "First query");
    Equal(true, PacketSenderAPI.Pending.Dequeue().Packet is HaulingPointStoragePacket { Cell: 2 },
        "Ambiguous stack retains storage polling only");
    UnityEngine.Time.unscaledTime += 3;
    StorageSync.Tick();
    Equal(3, PacketSenderAPI.Pending.Count, "Next poll includes additions");
    Equal(true, PacketSenderAPI.Pending.All(p => p.Packet is HaulingPointStoragePacket), "No ambiguous filter query");
    PacketSenderAPI.Pending.Clear();
}

static void IndexScale()
{
    var others = Enumerable.Range(10, 2048).Select(cell => new HaulingPoint(cell, "Other")).ToArray();
    var stack = Enumerable.Range(1, 256).Select(i => new HaulingPoint(4, "HaulingPoint #" + i)).ToArray();
    var fresh = new HaulingPoint(4, "");
    HaulingPoint[] points = [.. others, .. stack, fresh];
    MP.UsePeer(2, points);
    foreach (var point in points) point.Reads = 0;
    for (int i = 0; i < 64; i++)
        Equal(stack[0], HaulingPointNet.Find(4, "HaulingPoint #1"), "Indexed lookup");
    HaulingPointNames.AssignOnSpawn(fresh, "搬运点", false);
    Equal("HaulingPoint #257", HaulingPointNet.NameOf(fresh), "Stack numbering");
    Equal(0, others.Sum(p => p.Reads), "No unrelated cell, component or activity reads");

    foreach (var point in points)
    {
        point.Tree.Spawn();
        point.Reads = 0;
    }
    PacketSenderAPI.Pending.Clear();
    StorageSync.Tick();
    Equal(2 * points.Length, PacketSenderAPI.Pending.Count, "One filter and storage query per point");
    int reads = points.Sum(p => p.Reads);
    Equal(true, reads <= 16 * points.Length, $"Bounded marker reads ({reads} for {points.Length} markers)");
    PacketSenderAPI.Pending.Clear();
}

static void StorageFollowsHost()
{
    var hostMarker = new HaulingPoint(4, "Marker");
    var clientMarker = new HaulingPoint(4, "Marker");

    var hostItem = new UnityEngine.GameObject("SandStone", 300f, null);
    hostItem.Primary.Mass = 500f;
    hostItem.Primary.Temperature = 300f;
    hostMarker.StorageData.items.Add(hostItem);

    var stale = new UnityEngine.GameObject("Copper", 300f, null);
    stale.Primary.Mass = 300f;
    clientMarker.StorageData.items.Add(stale);

    PacketSenderAPI.Pending.Clear();
    MP.UsePeer(1, hostMarker);
    HaulingPointNet.SendStorage(hostMarker);
    Equal(2, PacketSenderAPI.Pending.Count, "the broadcast reaches every client");

    var (recipient, packet) = PacketSenderAPI.Pending.Dequeue();
    MP.UsePeer(recipient, clientMarker);
    packet.OnDispatched();

    Equal(1, clientMarker.StorageData.items.Count, "client marker holds exactly the host's item");
    Equal(("SandStone", 500f, 300f),
        (clientMarker.StorageData.items[0].Material,
         clientMarker.StorageData.items[0].Primary.Mass,
         clientMarker.StorageData.items[0].Primary.Temperature),
        "client item matches the host");
    Equal(false, MP.Applying, "MP.Applying restored after applying contents");

    // A broadcast looping back to the host must not clear its own storage.
    MP.UsePeer(1, hostMarker);
    HaulingPointNet.ApplyStorage(new HaulingPointStoragePacket { Cell = 4, Key = "Marker" });
    Equal(1, hostMarker.StorageData.items.Count, "host storage untouched");
    PacketSenderAPI.Pending.Clear();
}

static void StorageRequest()
{
    var clientMarker = new HaulingPoint(5, "Marker");
    var hostMarker = new HaulingPoint(5, "Marker");
    var item = new UnityEngine.GameObject("Water", 300f, null);
    item.Primary.Mass = 42f;
    item.Primary.Temperature = 300f;
    hostMarker.StorageData.items.Add(item);

    PacketSenderAPI.Pending.Clear();
    MP.UsePeer(2, clientMarker);
    HaulingPointNet.RequestStorage(clientMarker);
    Equal(1, PacketSenderAPI.Pending.Count, "one contents request");

    var (hostRecipient, request) = PacketSenderAPI.Pending.Dequeue();
    Equal(1UL, hostRecipient, "request is addressed to the host");

    MP.UsePeer(1, hostMarker);
    request.OnDispatched();
    Equal(2, PacketSenderAPI.Pending.Count, "host answers every client");

    var (recipient, reply) = PacketSenderAPI.Pending.Dequeue();
    MP.UsePeer(recipient, clientMarker);
    reply.OnDispatched();

    Equal(1, clientMarker.StorageData.items.Count, "client received the contents");
    Equal(("Water", 42f),
        (clientMarker.StorageData.items[0].Material, clientMarker.StorageData.items[0].Primary.Mass),
        "client item matches the host");
    PacketSenderAPI.Pending.Clear();
}

static void StorageAdoptsGhost()
{
    var hostMarker = new HaulingPoint(4, "Marker");
    var clientMarker = new HaulingPoint(4, "Marker");
    var bridge = new FakeNetIds();

    var hostItem = new UnityEngine.GameObject("SandStone", 300f, null) { NetId = 42 };
    hostItem.Primary.Mass = 500f;
    hostItem.Primary.Temperature = 300f;
    hostMarker.StorageData.items.Add(hostItem);

    // What the client still has on the ground where the item was picked up.
    var ghost = new UnityEngine.GameObject("SandStone", 300f, null) { NetId = 42 };
    ghost.Primary.Mass = 500f;
    ghost.Primary.Temperature = 300f;
    bridge.Objects.Add(ghost);

    ItemSync.NetIds = bridge;
    try
    {
        PacketSenderAPI.Pending.Clear();
        MP.UsePeer(1, hostMarker);
        HaulingPointNet.SendStorage(hostMarker);

        var (recipient, packet) = PacketSenderAPI.Pending.Dequeue();
        MP.UsePeer(recipient, clientMarker);
        packet.OnDispatched();

        Equal(1, clientMarker.StorageData.items.Count, "client marker holds one item");
        Equal(true, ReferenceEquals(ghost, clientMarker.StorageData.items[0]),
            "the stale ground object was adopted, not duplicated");
        Equal(42, clientMarker.StorageData.items[0].NetId, "the host's NetId survived");
    }
    finally
    {
        ItemSync.NetIds = null;
        PacketSenderAPI.Pending.Clear();
    }
}

static void DespawnAppliesDrops()
{
    var marker = new HaulingPoint(8, "Marker");
    MP.UsePeer(2, marker);

    int seenCell = 0;
    List<HaulingPointStoragePacket.Item> seen = null;
    HaulingPoint seenPoint = null;
    ItemSync.ApplyDropped = (cell, items, point) =>
    {
        seenCell = cell;
        seen = items;
        seenPoint = point;
    };

    try
    {
        var packet = new HaulingPointDespawnPacket { Cell = 8, Key = "Marker", Sender = 1 };
        packet.Dropped.Add(new HaulingPointStoragePacket.Item
        {
            Prefab = "SandStone", Mass = 500f, Temperature = 300f, NetId = 42,
        });

        HaulingPointNet.ApplyDespawn(packet);

        Equal(8, seenCell, "the drop snapshot is applied to the removal cell");
        Equal(1, seen.Count, "every dropped item is applied");
        Equal(true, ReferenceEquals(marker, seenPoint), "the marker is passed to the adoption path");
        Equal(1, marker.Removal.Deletions, "the marker is deleted after its items were adopted");
    }
    finally
    {
        ItemSync.ApplyDropped = null;
    }
}

static void RenameStackedMarker()
{
    var hostNeighbor = new HaulingPoint(3, "Neighbor");
    var hostTarget = new HaulingPoint(3, "Target");
    var clientNeighbor = new HaulingPoint(3, "Neighbor");
    var clientTarget = new HaulingPoint(3, "Target");
    PacketSenderAPI.Pending.Clear();

    MP.UsePeer(2, clientNeighbor, clientTarget);
    UserNameable.GenericSends.Clear();
    clientTarget.GetComponent<UserNameable>().SetName("Renamed");
    Equal("Target", HaulingPointNet.NameOf(clientTarget), "Client name before host acknowledgement");

    var (recipient, packet) = PacketSenderAPI.Pending.Dequeue();
    MP.UsePeer(recipient, hostNeighbor, hostTarget);
    packet.OnDispatched();
    Equal("Renamed", HaulingPointNet.NameOf(hostTarget), "Host target name");

    (recipient, packet) = PacketSenderAPI.Pending.Dequeue();
    MP.UsePeer(recipient, clientNeighbor, clientTarget);
    packet.OnDispatched();
    Equal("Renamed", HaulingPointNet.NameOf(clientTarget), "Client target name");
    Equal("Neighbor", HaulingPointNet.NameOf(hostNeighbor), "Host neighbor name");
    Equal("Neighbor", HaulingPointNet.NameOf(clientNeighbor), "Client neighbor name");
    HaulingPointNet.ApplyStorage(new HaulingPointStoragePacket
    {
        Cell = 3, Key = "Renamed", Items = { new() { Prefab = "Water", Mass = 1, Temperature = 300 } }
    });
    Equal((1, 0), (clientTarget.StorageData.items.Count, clientNeighbor.StorageData.items.Count),
        "Only the renamed member receives the storage snapshot");

    PacketSenderAPI.Pending.Clear();
    MP.UsePeer(1, hostNeighbor, hostTarget);
    hostTarget.GetComponent<UserNameable>().SetName("Neighbor");
    Equal("Renamed", HaulingPointNet.NameOf(hostTarget), "Target name after collision");
    Equal(0, PacketSenderAPI.Pending.Count, "Rebroadcasts for a rejected rename");
    hostTarget.GetComponent<UserNameable>().SetName("Host edit");
    Equal(2, PacketSenderAPI.Pending.Count, "One host rename delivered to both clients");
    Equal(0, UserNameable.GenericSends.Count, "No generic sends for requests, echoes or rejections");
    PacketSenderAPI.Pending.Clear();
}

static void ConcurrentSettings()
{
    var peers = new SettingsPeers();
    peers.Edit(1, 200, at: 10f);
    peers.Edit(2, 300, at: 10f);
    peers.Flush(1, at: 10.21f);
    peers.Flush(2, at: 10.21f);
    peers.Deliver();
    Equal((300f, 300f, 300f), peers.Capacities, "Final peer settings");
}

static void ClientEditDuringDebounce()
{
    var peers = new SettingsPeers();
    peers.Edit(1, 200, at: 10f);
    peers.Edit(2, 300, at: 10.1f);
    peers.Edit(2, 350, at: 10.15f);
    peers.Flush(2, at: 10.31f);
    Equal(0, PacketSenderAPI.Pending.Count, "Packets sent before debounce expired");
    peers.Flush(1, at: 10.31f);
    peers.Deliver();
    Equal((200f, 200f, 200f), peers.Capacities, "Interim host broadcast");
    peers.Flush(2, at: 10.36f);
    Equal(1, PacketSenderAPI.Pending.Count, "Coalesced client proposals");
    peers.Deliver();
    Equal((350f, 350f, 350f), peers.Capacities, "Final peer settings");
}

static void HostEditDuringDebounce()
{
    var peers = new SettingsPeers();
    peers.Edit(2, 300, at: 10f);
    peers.Edit(1, 200, at: 10.1f);
    peers.Flush(2, at: 10.21f);
    peers.Deliver();
    Equal((300f, 300f, 300f), peers.Capacities, "Interim client proposal accepted by host");
    peers.Flush(1, at: 10.31f);
    peers.Deliver();
    Equal((200f, 200f, 200f), peers.Capacities, "Final peer settings");
}

static void ExpectSettings(SettingsPeers peers, float capacity, bool drop, bool spill, bool bottle)
{
    for (int peer = 1; peer <= 3; peer++)
        Equal((capacity, drop, spill, bottle), peers[peer].Settings, $"Settings on peer {peer}");
}

static void IndependentSettings()
{
    foreach (var order in new[] { new[] { 1, 2, 3 }, new[] { 3, 2, 1 } })
    {
        var peers = new SettingsPeers();
        peers.Edit(1, 350, at: 10f);
        peers.Toggle(2, SettingsFields.AllowBottle, at: 10f);
        peers.Toggle(2, SettingsFields.Spill, at: 10.05f);
        peers.Toggle(3, SettingsFields.SelfDestruct, at: 10f);
        foreach (int peer in order)
        {
            peers.Flush(peer, at: 10.3f);
            peers.Deliver();
        }
        ExpectSettings(peers, 350, drop: true, spill: true, bottle: true);
    }
}

static void InterleavedSettings()
{
    foreach (int author in new[] { 1, 2 })
    {
        var peers = new SettingsPeers();
        int other = 3 - author;
        peers.Edit(other, 200, at: 10f);
        peers.Toggle(other, SettingsFields.AllowBottle, at: 10f);
        peers.Edit(author, 450, at: 10.1f);
        var screen = new SelectTool { selected = peers[author].Selectable };
        screen.OnReselect = () =>
        {
            Equal(true, MP.Applying, "Side screen refresh is guarded");
            peers.Edit(author, peers[author].Capacity, UnityEngine.Time.unscaledTime);
        };
        SelectTool.Instance = screen;
        try
        {
            peers.Flush(other, at: 10.21f);
            peers.Deliver();
            ExpectSettings(peers, 200, drop: false, spill: false, bottle: true);
            peers.Toggle(author, SettingsFields.Spill, at: 10.22f);
            peers.Flush(author, at: 10.35f);
            Equal(0, PacketSenderAPI.Pending.Count, "Second field restarts debounce");
            peers.Flush(author, at: 10.43f);
            if (author == 2)
            {
                var proposal = (HaulingPointStatePacket)PacketSenderAPI.Pending.Single().Packet;
                Equal(SettingsFields.Capacity | SettingsFields.Spill, proposal.Fields, "Only edited fields");
                Equal(450f, proposal.Capacity, "Captured capacity survived the second edit");
            }
            peers.Deliver();
            ExpectSettings(peers, 450, drop: false, spill: true, bottle: true);
            Equal(4, screen.Selections, "Author's open panel refreshed twice");
            Equal(false, MP.Applying, "Applying restored");
            peers.Flush(author, at: 11f);
            Equal(0, PacketSenderAPI.Pending.Count, "Repainting did not queue an echo");
        }
        finally { SelectTool.Instance = null; }
    }
}

static void RepeatedToggle()
{
    var peers = new SettingsPeers();
    peers.Toggle(2, SettingsFields.SelfDestruct, at: 10f);
    peers.Toggle(2, SettingsFields.SelfDestruct, at: 10.05f);
    peers.Toggle(3, SettingsFields.SelfDestruct, at: 10.1f);
    peers.Flush(3, at: 10.31f);
    peers.Flush(2, at: 10.32f);
    peers.Deliver();
    ExpectSettings(peers, 100, drop: false, spill: false, bottle: false);
}

static void CopySettings()
{
    var peers = new SettingsPeers();
    peers.Toggle(1, SettingsFields.AllowBottle, at: 10f);
    peers.Toggle(1, SettingsFields.SelfDestruct, at: 10f);
    peers.Edit(2, 250, at: 10f);
    peers.Copy(2, new HaulingPoint(5, "Source", 500) { WillSelfDestruct = true, willSpill = true }, at: 10.1f);
    peers.Flush(1, at: 10.21f);
    peers.Deliver();
    peers.Toggle(2, SettingsFields.SelfDestruct, at: 10.22f);
    peers.Flush(2, at: 10.44f);
    Equal(SettingsFields.All, ((HaulingPointStatePacket)PacketSenderAPI.Pending.Single().Packet).Fields, "Whole copy");
    peers.Deliver();
    ExpectSettings(peers, 500, drop: false, spill: true, bottle: false);
}

static void EffectiveSettings()
{
    var peers = new SettingsPeers();
    peers[1].allowManualPumpingStationFetching = true;
    foreach (float value in new[] { 25000f, float.NaN })
    {
        peers.Edit(2, value, at: 10f);
        peers.Flush(2, at: 10.21f);
        MP.UsePeer(1, peers[1]);
        PacketSenderAPI.Pending.Dequeue().Packet.OnDispatched();
        Equal(2, PacketSenderAPI.Pending.Count, "Confirmation for both clients");
        foreach (var (_, packet) in PacketSenderAPI.Pending)
            Equal(true, packet is HaulingPointStatePacket
                { Fields: SettingsFields.All, Capacity: 20000f, AllowBottle: true, Sender: 2 }, "Effective snapshot");
        peers.Deliver();
        ExpectSettings(peers, 20000, drop: false, spill: false, bottle: true);
    }
}

static void InvalidSettings()
{
    var point = new HaulingPoint(4, "Marker");
    PacketSenderAPI.Pending.Clear();
    MP.UsePeer(1, point);
    var packet = new HaulingPointStatePacket { Cell = 4, Key = "Marker", Capacity = 700 };
    HaulingPointNet.ApplyState(packet);
    packet.Fields = (SettingsFields)0x81;
    HaulingPointNet.ApplyState(packet);
    packet.Fields = SettingsFields.Capacity;
    MP.UsePeer(2, point);
    HaulingPointNet.ApplyState(packet);
    MP.UsePeer(1, point, new HaulingPoint(4, "Marker"));
    HaulingPointNet.ApplyState(packet);
    var pending = new HaulingPointNet.PendingState();
    pending.Capture(point, SettingsFields.All);
    UnityEngine.Time.unscaledTime += 1f;
    pending.Flush(point);
    Equal(100f, point.Capacity, "Invalid settings never applied");
    Equal(0, PacketSenderAPI.Pending.Count, "No sends for invalid settings or an ambiguous address");
}

static void GenericSliderSuppressed()
{
    var marker = new UnityEngine.GameObject("Vacuum", 293.15f, new HaulingPoint(4, "Marker"));
    var other = new UnityEngine.GameObject("Vacuum", 293.15f, null);

    Equal(false, HaulingPointSliderPatch.Prefix(marker), "Slider config suppressed for a hauling point");
    Equal(true, HaulingPointSliderPatch.Prefix(other), "Slider config kept for another building");
    Equal(true, HaulingPointSliderPatch.Prefix(null), "Null target falls through to ONI Together");
}

static void HarnessQuotedArguments()
{
    Equal(true, HarnessCommand.TryParse("hp cap 145751 \"Marker #1\" 1500", out var cap, out _), "cap line parses");
    Equal(("cap", "145751|Marker #1|1500"), (cap.Verb, string.Join("|", cap.Arguments)), "quoted name stays one argument");

    Equal(true, HarnessCommand.TryParse("  LIST  ", out var list, out _), "bare command parses");
    Equal(("list", 0), (list.Verb, list.Arguments.Length), "verb is lower-cased, arguments are optional");

    Equal(true, HarnessCommand.TryParse("mth rename 1 \"Marker A\" \"Marker B\"", out var rename, out _),
        "the alternate tag parses");
    Equal(("rename", "1|Marker A|Marker B"), (rename.Verb, string.Join("|", rename.Arguments)),
        "two quoted names stay two arguments");

    Equal(true, HarnessCommand.TryParse("HP STATUS", out var upper, out _), "the tag is case-insensitive");
    Equal("status", upper.Verb, "verb from an upper-case tag");
}

static void HarnessSkipLines()
{
    Equal(false, HarnessCommand.TryParse("# hp list", out _, out var commentError), "comment is not a command");
    Equal<string>(null, commentError, "comment has no error");

    Equal(false, HarnessCommand.TryParse("   ", out _, out var blankError), "blank line is not a command");
    Equal<string>(null, blankError, "blank line has no error");
}

static void HarnessBadLines()
{
    Equal(false, HarnessCommand.TryParse("hp", out _, out var tagError), "bare tag is not a command");
    Equal("missing command", tagError, "bare tag error");

    Equal(false, HarnessCommand.TryParse("hp log \"unterminated", out _, out var quoteError), "unterminated quote fails");
    Equal("unterminated quote", quoteError, "unterminated quote error");
}

static void Equal<T>(T expected, T actual, string field)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{field}: expected {expected}, got {actual}.");
}

sealed class OtherBuildPacket(int cell) : BuildPacket(cell, false);
sealed class OtherRenamePacket(int id, string name) : UserNameableChangePacket(id, name);
sealed class OtherConfigPacket() : BuildingConfigPacket(5, 5, "Water");

sealed class SettingsPeers
{
    private readonly HaulingPoint[] points = [new(4, "Marker"), new(4, "Marker"), new(4, "Marker")];
    private readonly HaulingPointNet.PendingState[] pending = new HaulingPointNet.PendingState[3];

    public SettingsPeers() => PacketSenderAPI.Pending.Clear();
    public HaulingPoint this[int peer] => points[peer - 1];

    public (float, float, float) Capacities => (points[0].Capacity, points[1].Capacity, points[2].Capacity);

    private HaulingPoint Use(int peer, float at)
    {
        MP.UsePeer((ulong)peer, this[peer]);
        UnityEngine.Time.unscaledTime = at;
        return this[peer];
    }

    public void Edit(int peer, float capacity, float at)
    {
        var point = Use(peer, at);
        point.Capacity = capacity;
        pending[peer - 1].Capture(point, SettingsFields.Capacity);
    }

    public void Toggle(int peer, SettingsFields field, float at)
    {
        var point = Use(peer, at);
        switch (field)
        {
            case SettingsFields.SelfDestruct: point.WillSelfDestruct ^= true; break;
            case SettingsFields.Spill: point.willSpill ^= true; break;
            case SettingsFields.AllowBottle: point.allowManualPumpingStationFetching ^= true; break;
            default: throw new ArgumentOutOfRangeException(nameof(field));
        }
        pending[peer - 1].Capture(point, field);
    }

    public void Copy(int peer, HaulingPoint source, float at)
    {
        var point = Use(peer, at);
        (point.Capacity, point.WillSelfDestruct, point.willSpill, point.allowManualPumpingStationFetching) = source.Settings;
        pending[peer - 1].Capture(point, SettingsFields.All);
    }

    public void Flush(int peer, float at) => pending[peer - 1].Flush(Use(peer, at));

    public void Deliver()
    {
        while (PacketSenderAPI.Pending.TryDequeue(out var delivery))
        {
            MP.UsePeer(delivery.Recipient, points[(int)delivery.Recipient - 1]);
            delivery.Packet.OnDispatched();
        }
    }
}

sealed class FakeNetIds : IItemNetIds
{
    public readonly List<UnityEngine.GameObject> Objects = [];

    public int Get(UnityEngine.GameObject go) => go != null ? go.NetId : 0;

    public bool Set(UnityEngine.GameObject go, int netId)
    {
        if (go == null) return false;
        go.NetId = netId;
        if (!Objects.Contains(go)) Objects.Add(go);
        return true;
    }

    public UnityEngine.GameObject Find(int netId) => Objects.Find(go => go != null && go.NetId == netId);
}
