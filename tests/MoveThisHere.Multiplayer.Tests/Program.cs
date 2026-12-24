using MoveThisHere;
using MoveThisHere.Dev;
using MoveThisHere.Multiplayer;
using ONI_Together_API.Networking;
using ONI_Together.Networking.Packets.World.Buildings;
using ONI_Together.Networking.Packets.World;
using ONI_Together.Networking.Packets.Architecture;
using HarmonyLib;

var failures = 0;
Run("Move To rejects a hauling point before picking a storage proxy", MoveToHaulingPoint);
Run("A pending move prevents local markers from replacing its placer", BuildOverMove);
Run("Local marker build normalizes material and temperature", PlacementMaterial);
Run("Instant build material and temperature stay normalized", InstantPlacementMaterial);
Run("Upstream lifecycle skips hauling point markers", LifecycleExclusion);
Run("Spawn broadcast creates markers on observers and adopts the author copy", SpawnBroadcast);
Run("Deferred observer spawn stays confirmed when OnSpawn runs later", DeferredObserverSpawn);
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
        Equal(placer, Grid.Objects[cell, layer], "Original move placer survived");
        Grid.Objects[cell, layer] = new UnityEngine.GameObject("HaulingPoint", 293f, new HaulingPoint(cell, "First"));
        BuildingDef_IsValidPlaceLocation_HaulingPoint_Patch.Postfix(tool, cell, ref allowed, ref reason);
        Equal(true, allowed, "Hauling points can still stack");
    }
    finally { Grid.Objects[cell, layer] = null; }
}

static void PlacementMaterial()
{
    const int cell = 5;
    MP.UsePeer(1);
    Grid.Objects[cell, 0] = null;
    var built = Assets.HaulingPoint.Build(cell, Orientation.Default, null, [new Tag("Unobtanium")],
        500f, "DEFAULT_FACADE", false, 0);
    Equal(("Vacuum", 293.15f), (built.Material, built.Temperature), "Marker material and temperature");
    Equal(false, DebugHandler.InstantBuildMode, "Debug flag unchanged");
    Grid.Objects[cell, 0] = null;
}

static void InstantPlacementMaterial()
{
    const int cell = 5;
    DebugHandler.InstantBuildMode = true;
    try
    {
        MP.UsePeer(1);
        Grid.Objects[cell, 0] = null;
        var built = Assets.HaulingPoint.Build(cell, Orientation.Default, null, [new Tag("Unobtanium")],
            500f, "DEFAULT_FACADE", false, 0);
        Equal(("Vacuum", 293.15f), (built.Material, built.Temperature), "Instant marker material and temperature");
        Equal(true, DebugHandler.InstantBuildMode, "Debug flag preserved");
        Grid.Objects[cell, 0] = null;
    }
    finally { DebugHandler.InstantBuildMode = false; }
}

static void LifecycleExclusion()
{
    var point = new HaulingPoint(25, "Marker");
    var marker = new UnityEngine.GameObject("HaulingPoint", 293f, point);
    var normal = new UnityEngine.GameObject("Wall");
    bool result = true;
    Equal(false, UpstreamLifecyclePatch.SkipRegister(marker, ref result), "Marker registration skipped");
    Equal(false, result, "Marker registration result");
    result = true;
    Equal(true, UpstreamLifecyclePatch.SkipRegister(normal, ref result), "Normal building registration kept");
    Equal(true, result, "Normal registration result");
    Equal(false, UpstreamLifecyclePatch.SkipMarker(marker), "Marker dirty notification skipped");
    Equal(true, UpstreamLifecyclePatch.SkipMarker(normal), "Normal dirty notification kept");
}

static void SpawnBroadcast()
{
    const int cell = 24;
    const string key = "HaulingPoint #2";
    var hostPoint = new HaulingPoint(cell, key)
    {
        Capacity = 1234f,
        WillSelfDestruct = true,
        willSpill = true,
        allowManualPumpingStationFetching = true,
    };
    MP.UsePeer(1, hostPoint);
    PacketSenderAPI.Pending.Clear();
    HaulingPointNet.BroadcastSpawn(hostPoint);
    Equal(2, PacketSenderAPI.Pending.Count, "Spawn broadcast reaches both other peers");
    var queued = new List<(ulong, HaulingPointSpawnPacket)>();
    while (PacketSenderAPI.Pending.Count > 0)
    {
        var entry = PacketSenderAPI.Pending.Dequeue();
        queued.Add((entry.Recipient, (HaulingPointSpawnPacket)entry.Packet));
    }

    // Observer with no local copy creates the marker from the host snapshot.
    MP.UsePeer(3);
    Grid.Objects[cell, 0] = null;
    queued[0].Item2.OnDispatched();
    var created = Grid.Objects[cell, 0]?.GetComponent<HaulingPoint>();
    Equal(true, created != null, "Observer created the marker");
    Equal(key, HaulingPointNet.NameOf(created), "Observer marker name");
    Equal((1234f, true, true, true),
        (created.Capacity, created.WillSelfDestruct, created.willSpill, created.allowManualPumpingStationFetching),
        "Observer marker settings");
    Equal(false, created.PendingHostSpawn, "Observer marker is confirmed");

    // The author's pending local copy is adopted and renamed to the host name.
    const string localKey = "HaulingPoint #1";
    const string hostKey = "HaulingPoint #3";
    const int authorCell = 23;
    var author = new HaulingPoint(authorCell, localKey) { PendingHostSpawn = true };
    MP.UsePeer(2, author);
    Grid.Objects[authorCell, 0] = null;
    new HaulingPointSpawnPacket
    {
        Cell = authorCell,
        Key = hostKey,
        Capacity = 4321f,
        SelfDestruct = true,
        Spill = true,
        AllowBottle = true,
    }.OnDispatched();
    Equal(hostKey, HaulingPointNet.NameOf(author), "Author local marker adopts host name");
    Equal(false, author.PendingHostSpawn, "Author marker confirmed");
    Equal((4321f, true, true, true),
        (author.Capacity, author.WillSelfDestruct, author.willSpill, author.allowManualPumpingStationFetching),
        "Author marker settings");
    Equal(1, HaulingPointIndex.Current.Snapshot().Count(p => p == author), "No duplicate author marker");
}

static void DeferredObserverSpawn()
{
    const int cell = 26;
    MP.UsePeer(3);
    Grid.Objects[cell, 0] = null;
    BuildingDef.DeferBuildSpawn = true;
    try
    {
        new HaulingPointSpawnPacket
        {
            Cell = cell,
            Key = "HaulingPoint #1",
            Capacity = 1500f,
        }.OnDispatched();
    }
    finally { BuildingDef.DeferBuildSpawn = false; }

    var created = Grid.Objects[cell, 0]?.GetComponent<HaulingPoint>();
    Equal(true, created != null, "Deferred observer marker exists");
    Equal(false, created.isSpawned, "Fixture models a build whose OnSpawn is still pending");
    Equal(true, created.NetworkSpawnConfirmed, "ApplySpawn marks the copy before OnSpawn");
    Equal(false, HaulingPointNet.ShouldWaitForHostSpawn(false, created.NetworkSpawnConfirmed),
        "Deferred OnSpawn does not make a host-confirmed marker pending");
    created.PendingHostSpawn = HaulingPointNet.ShouldWaitForHostSpawn(false, created.NetworkSpawnConfirmed);
    Equal(false, created.PendingHostSpawn, "How a later stack could adopt the wrong marker");
    Equal(true, HaulingPointNet.ShouldWaitForHostSpawn(false, false),
        "An author's unconfirmed local marker still waits for the host");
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
        Equal(true, HaulingPointRenamePatch.BeforeSend(new HaulingPointFilterPacket()), "Filter packet");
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
    var leftover = new UnityEngine.GameObject("SandStone", 293f, null);
    marker.StorageData.items.Add(leftover);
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
        Equal(0, marker.StorageData.items.Count, "leftover client contents are discarded before cleanup");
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
