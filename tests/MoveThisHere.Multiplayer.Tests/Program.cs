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
Run("A pending move or an existing marker prevents local placement", BuildOverMove);
Run("A second marker on one cell is rejected while other buildings share it", UniquePerCellPlacement);
Run("Local marker build normalizes material and temperature", PlacementMaterial);
Run("Instant build material and temperature stay normalized", InstantPlacementMaterial);
Run("A duplicate saved marker on one cell is rejected, the first one survives", LoadStackedMarkers);
Run("Localized names are numbered per cell in session and keep solo behavior", NameAssignment);
Run("Names are opaque and unchanged when hosting", SavedNamesAreOpaque);
Run("Marker index is one entry per cell and owns the live entry", IndexLifecycle);
Run("Each simulated peer owns its marker index, confirmations and poll clock", IndexPeers);
Run("Contents catch-up survives removal and addition inside a send", IndexMutation);
Run("Stored contents follow the host's marker and never clear it", StorageFollowsHost);
Run("A client asks the host for contents and receives them", StorageRequest);
Run("Client adopts the host's NetId instead of a second stack", StorageAdoptsGhost);
Run("Removal adopts the host's dropped items before deleting the marker", DespawnAppliesDrops);
Run("Host copies four settings to the target and queues the toggles", CopySettingsLocal);
Run("Toggles converge across three peers; the winner is the last host-processed edit", ConcurrentSettings);
Run("Debounced client edits are coalesced into one proposal", ClientEditDuringDebounce);
Run("Debounced host edit is committed locally as well as broadcast", HostEditDuringDebounce);
Run("Different toggles merge in either order across three peers", IndependentSettings);
Run("Editing a second toggle preserves an earlier pending value", InterleavedSettings);
Run("The last edit to a toggle wins even when it returns to its initial value", RepeatedToggle);
Run("Host confirms effective toggles even for a no-op proposal", EffectiveSettings);
Run("Settings ignore invalid masks and missing markers", InvalidSettings);
Run("The native slider path applies capacity only through SetSliderValue", NativeSliderCapacity);
Run("Stale slider releases are suppressed for leaving markers only", SliderStaleRelease);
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
    MP.UsePeer(1, point);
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
        Check(false, "marker registered after the slot was freed");
        HaulingPointIndex.Current.Unregister(point);
        Check(true, "last marker removed");
        Grid.Objects[cell, layer] = new UnityEngine.GameObject("MovePickupablePlacer") { MoveOrder = new() };
        Check(true, "multiple vanilla moves to one destination");
        bool denied = false;
        MovePlacerConflict.Preview.Postfix(cell, ref denied);
        Equal(false, denied, "Vanilla rejection preserved");
        MP.UsePeer(2, point);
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
        bool allowed = true;
        string reason = STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_OCCUPIED;
        BuildingDef_IsValidPlaceLocation_HaulingPoint_Patch.Postfix(tool, cell, ref allowed, ref reason);
        Equal(false, allowed, "Occupied move placer cannot be overridden locally");
        Equal(placer, Grid.Objects[cell, layer], "Original move placer survived");
    }
    finally { Grid.Objects[cell, layer] = null; }
}

static void UniquePerCellPlacement()
{
    const int cell = 18;
    const int layer = (int)ObjectLayer.MovePlacer;
    var tool = new UnityEngine.GameObject("Preview") { BuildingComponent = new Building { Def = Assets.HaulingPoint } };
    var existing = new HaulingPoint(cell, "First");
    MP.UsePeer(1, existing);
    try
    {
        Grid.Objects[cell, layer] = new UnityEngine.GameObject("HaulingPoint", 293f, existing);
        var allowed = false;
        string reason = STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_OCCUPIED;
        BuildingDef_IsValidPlaceLocation_HaulingPoint_Patch.Postfix(tool, cell, ref allowed, ref reason);
        Equal(false, allowed, "A second marker on one cell is rejected");
        Equal(STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_OCCUPIED, reason, "Reject as occupied");

        Grid.Objects[cell, layer] = null;
        HaulingPointIndex.Current.Unregister(existing);
        Grid.Objects[cell, (int)ObjectLayer.Building] = new UnityEngine.GameObject("Ladder") { CompleteComponent = new BuildingComplete() };
        allowed = false;
        reason = STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_OCCUPIED;
        BuildingDef_IsValidPlaceLocation_HaulingPoint_Patch.Postfix(tool, cell, ref allowed, ref reason);
        Equal(true, allowed, "A shared cell with another building is allowed");

        Grid.Solid[cell] = true;
        allowed = true;
        BuildingDef_IsValidPlaceLocation_HaulingPoint_Patch.Postfix(tool, cell, ref allowed, ref reason);
        Equal(false, allowed, "Solid cells stay rejected");
        Equal(STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_INVALID_CELL, reason, "Solid reason");
    }
    finally
    {
        Grid.Solid[cell] = false;
        Grid.Objects[cell, layer] = null;
        Grid.Objects[cell, (int)ObjectLayer.Building] = null;
    }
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

static void LoadStackedMarkers()
{
    const int cell = 12;
    const int otherCell = 13;
    var first = new HaulingPoint(cell, "HaulingPoint #1");
    var duplicate = new HaulingPoint(cell, "HaulingPoint #2");
    var other = new HaulingPoint(otherCell, "HaulingPoint #1");
    MP.UsePeer(1, first, other);
    Equal(false, HaulingPointIndex.Current.RegisterIfFree(duplicate), "duplicate registration refused");

    Equal(true, HaulingPointIndex.Current.TryAt(cell, out var kept), "one live marker remains");
    Equal(first, kept, "first registered entry survives");

    var late = new HaulingPoint(cell, "HaulingPoint #3");
    Equal(false, HaulingPointIndex.Current.RegisterIfFree(late), "duplicate is refused");
    Equal(false, HaulingPointIndex.Current.TryAt(cell, out kept) && kept == late, "duplicate never becomes live");

    first.Removing = true;
    Equal(false, HaulingPointIndex.Current.TryAt(cell, out _), "leaving marker is not live");
    Equal(true, HaulingPointIndex.Current.RegisterIfFree(late), "replacement accepted after removal");
    Equal(true, HaulingPointIndex.Current.TryAt(otherCell, out kept) && kept == other, "other cell untouched");
}

static void NameAssignment()
{
    var fresh = new HaulingPoint(4, "");
    var named = fresh.GetComponent<UserNameable>();
    MP.InSession = false;
    try
    {
        var soloSaved = new HaulingPoint(7, "搬运点 #7");
        MP.UsePeer(1, fresh, soloSaved);
        named.Spawn("搬运点");
        HaulingPointNames.AssignOnSpawn(fresh, "搬运点", loadedFromSave: false);
        Equal("搬运点 #1", named.savedName, "solo first spawn keeps the localized title");
        HaulingPointNames.AssignOnSpawn(soloSaved, "搬运点", loadedFromSave: true);
        Equal("搬运点 #7", soloSaved.GetComponent<UserNameable>().savedName, "saved name before hosting");
        named.SetName("Solo");
        Equal("Solo", named.savedName, "solo rename is local");
    }
    finally { MP.InSession = true; }

    var sessionFresh = new HaulingPoint(5, "");
    MP.UsePeer(2, sessionFresh);
    var sessionNamed = sessionFresh.GetComponent<UserNameable>();
    sessionNamed.Spawn("Hauling Point");
    Equal(true, HaulingPointNames.AssignOnSpawn(sessionFresh, "Hauling Point", loadedFromSave: false), "session spawn accepted");
    Equal("HaulingPoint #1", sessionNamed.savedName, "session marker name");
}

static void SavedNamesAreOpaque()
{
    foreach (var (peer, title) in new[] { (1UL, "Hauling Point"), (2UL, "搬运点") })
    {
        string saved = "搬运点 #1";
        var point = new HaulingPoint(6, saved);
        MP.UsePeer(peer, point);
        HaulingPointNames.AssignOnSpawn(point, title, loadedFromSave: true);
        Equal(saved, HaulingPointNet.NameOf(point), "Loaded name is preserved verbatim");
        var fresh = new HaulingPoint(7, "");
        MP.UsePeer(peer, point, fresh);
        var named = fresh.GetComponent<UserNameable>();
        named.Spawn(title);
        HaulingPointNames.AssignOnSpawn(fresh, title, loadedFromSave: false);
        Equal("HaulingPoint #1", named.savedName, "First marker on a free cell");
    }
}

static void IndexLifecycle()
{
    var point = new HaulingPoint(2, "A");
    MP.UsePeer(2, point);
    var index = HaulingPointIndex.Current;
    Equal(point, HaulingPointNet.Find(2), "Registered live point");
    point.Removing = true;
    Equal(null, HaulingPointNet.Find(2), "Removing point is not live");
    index.Unregister(point);
    var replacement = new HaulingPoint(2, "A");
    Equal(true, index.RegisterIfFree(replacement), "Cleanup frees the cell");
    Equal(replacement, HaulingPointNet.Find(2), "Replacement addressable");
    replacement.gameObject.activeInHierarchy = false;
    Equal(null, HaulingPointNet.Find(2), "Inactive");
    index.Unregister(replacement);
    replacement.gameObject.activeInHierarchy = true;
    Equal(true, index.RegisterIfFree(replacement), "Reactivated");
    Equal(replacement, HaulingPointNet.Find(2), "Reactivated addressable");
    replacement.Destroyed = true;
    Equal(null, HaulingPointNet.Find(2), "Unity null");
    Equal(0, index.Snapshot().Count, "Destroyed entry pruned");

    // A scene transition can bypass every remaining OnCleanUp.
    Game.Instance = null;
    Equal(null, HaulingPointNet.Find(2), "Outside a game");
    Game.Instance = new Game();
    var loaded = new HaulingPoint(2, "A");
    var next = HaulingPointIndex.Current;
    Equal(null, HaulingPointNet.Find(2), "No stale marker");
    Equal(true, next.RegisterIfFree(loaded), "Fresh game accepts the cell");
    next.Unregister(replacement);
    Equal(loaded, HaulingPointNet.Find(2), "Late cleanup from previous game");
    next.Unregister(loaded);
    Equal(null, HaulingPointNet.Find(2), "External cleanup without Removing");
}

static void IndexPeers()
{
    PacketSenderAPI.Pending.Clear();
    var points = Enumerable.Range(1, 3).Select(_ => new HaulingPoint(6, "Marker")).ToArray();
    void Use(int id)
    {
        MP.UsePeer((ulong)id, points[id - 1]);
        Equal(points[id - 1], HaulingPointNet.Find(6), "Peer-local marker");
    }
    foreach (int id in new[] { 2, 3 })
    {
        Use(id);
        StorageSync.Tick();
        Equal(1, PacketSenderAPI.Pending.Count, "One contents query per marker");
        PacketSenderAPI.Pending.Clear();
        new HaulingPointStoragePacket { Cell = 6 }.OnDispatched();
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
    Equal(1, PacketSenderAPI.Pending.Count, "Reconnected client requests contents");
    PacketSenderAPI.Pending.Clear();
}

static void IndexMutation()
{
    var points = new[] { new HaulingPoint(2, "A"), new HaulingPoint(3, "B"), new HaulingPoint(4, "C") };
    MP.UsePeer(2, points);
    var index = HaulingPointIndex.Current;
    PacketSenderAPI.Pending.Clear();
    PacketSenderAPI.OnSend = () =>
    {
        PacketSenderAPI.OnSend = null;
        var current = points[0];
        index.Unregister(current);
        index.RegisterIfFree(new HaulingPoint(5, "New"));
    };
    try { StorageSync.Tick(); }
    finally { PacketSenderAPI.OnSend = null; }
    Equal(3, PacketSenderAPI.Pending.Count, "Removed markers skipped and additions deferred");
    UnityEngine.Time.unscaledTime += 3;
    StorageSync.Tick();
    Equal(6, PacketSenderAPI.Pending.Count, "Next poll includes additions");
    Equal(true, PacketSenderAPI.Pending.Any(d => d.Packet is HaulingPointStoragePacket { Cell: 5 }), "Addition polled on the next tick");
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

    MP.UsePeer(1, hostMarker);
    HaulingPointNet.ApplyStorage(new HaulingPointStoragePacket { Cell = 4 });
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
        var packet = new HaulingPointDespawnPacket { Cell = 8, Sender = 1 };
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

static void CopySettingsLocal()
{
    var source = new HaulingPoint(4, "Source", 500) { WillSelfDestruct = true, willSpill = true };
    var target = new HaulingPoint(5, "Target");
    target.WillSelfDestruct = true;
    target.willSpill = true;
    MP.UsePeer(1, source, target);
    var state = new HaulingPointNet.PendingState();
    state.Capture(target, SettingsFields.All);
    UnityEngine.Time.unscaledTime += 1f;
    state.Flush(target);
    Equal(2, PacketSenderAPI.Pending.Count, "Copy queues one state proposal to each client");
    var packet = (HaulingPointStatePacket)PacketSenderAPI.Pending.Dequeue().Packet;
    Equal(SettingsFields.All, packet.Fields, "Copy proposes the whole toggle set");
    Equal(true, packet.Spill, "Copy carries the source toggle");
    Equal(true, packet.SelfDestruct, "Copy carries the source toggle");
    Equal(false, packet.AllowBottle, "Copy carries the source toggle");
    Equal(true, target.willSpill, "Local target updated");
    Equal(true, target.WillSelfDestruct, "Local target updated");
    Equal(false, target.allowManualPumpingStationFetching, "Local target updated");
    PacketSenderAPI.Pending.Clear();
}

static void ConcurrentSettings()
{
    var peers = new SettingsPeers();
    peers.Toggle(1, SettingsFields.Spill, at: 10f);
    peers.Toggle(2, SettingsFields.AllowBottle, at: 10f);
    peers.Flush(1, at: 10.21f);
    peers.Flush(2, at: 10.21f);
    peers.Deliver();
    ExpectSettings(peers, 100, drop: false, spill: true, bottle: true);
}

static void ClientEditDuringDebounce()
{
    var peers = new SettingsPeers();
    peers.Toggle(1, SettingsFields.Spill, at: 10f);
    peers.Toggle(2, SettingsFields.SelfDestruct, at: 10.1f);
    peers.Toggle(2, SettingsFields.AllowBottle, at: 10.15f);
    peers.Flush(2, at: 10.31f);
    Equal(0, PacketSenderAPI.Pending.Count, "Packets sent before debounce expired");
    peers.Flush(1, at: 10.31f);
    peers.Deliver();
    Equal(true, peers[1].willSpill, "Interim host broadcast");
    peers.Flush(2, at: 10.36f);
    Equal(1, PacketSenderAPI.Pending.Count, "Coalesced client proposals");
    peers.Deliver();
    ExpectSettings(peers, 100, drop: true, spill: true, bottle: true);
}

static void HostEditDuringDebounce()
{
    var peers = new SettingsPeers();
    peers.Toggle(2, SettingsFields.Spill, at: 10f);
    peers.Toggle(1, SettingsFields.SelfDestruct, at: 10.1f);
    peers.Flush(2, at: 10.21f);
    peers.Deliver();
    ExpectSettings(peers, 100, drop: true, spill: true, bottle: false);
    peers.Flush(1, at: 10.31f);
    peers.Deliver();
    ExpectSettings(peers, 100, drop: true, spill: true, bottle: false);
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
        peers.Toggle(2, SettingsFields.AllowBottle, at: 10f);
        peers.Toggle(2, SettingsFields.Spill, at: 10.05f);
        peers.Toggle(3, SettingsFields.SelfDestruct, at: 10f);
        foreach (int peer in order)
        {
            peers.Flush(peer, at: 10.3f);
            peers.Deliver();
        }
        ExpectSettings(peers, 100, drop: true, spill: true, bottle: true);
    }
}

static void InterleavedSettings()
{
    foreach (int author in new[] { 1, 2 })
    {
        var peers = new SettingsPeers();
        int other = 3 - author;
        peers.Toggle(other, SettingsFields.AllowBottle, at: 10f);
        peers.Toggle(author, SettingsFields.SelfDestruct, at: 10.1f);
        var screen = new SelectTool { selected = peers[author].Selectable };
        screen.OnReselect = () => Equal(true, MP.Applying, "Side screen refresh is guarded");
        SelectTool.Instance = screen;
        try
        {
            peers.Flush(other, at: 10.21f);
            peers.Deliver();
            ExpectSettings(peers, 100, drop: author == 1, spill: false, bottle: true);
            peers.Toggle(author, SettingsFields.Spill, at: 10.22f);
            peers.Flush(author, at: 10.35f);
            Equal(0, PacketSenderAPI.Pending.Count, "Second toggle restarts debounce");
            peers.Flush(author, at: 10.43f);
            if (author == 2)
            {
                var proposal = (HaulingPointStatePacket)PacketSenderAPI.Pending.Single().Packet;
                Equal(SettingsFields.SelfDestruct | SettingsFields.Spill, proposal.Fields, "Only edited fields");
            }
            else
            {
                // Host commits immediately and broadcasts the full effective set.
                Equal(2, PacketSenderAPI.Pending.Count, "Host proposal broadcast to both clients");
                foreach (var (_, delivered) in PacketSenderAPI.Pending)
                    Equal(SettingsFields.All, ((HaulingPointStatePacket)delivered).Fields, "Host confirmation");
            }
            peers.Deliver();
            ExpectSettings(peers, 100, drop: true, spill: true, bottle: true);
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

static void EffectiveSettings()
{
    var peers = new SettingsPeers();
    peers[1].allowManualPumpingStationFetching = true;
    foreach (int fields in new[] { (int)SettingsFields.AllowBottle, (int)SettingsFields.SelfDestruct })
    {
        peers.Toggle(2, (SettingsFields)fields, at: 10f);
        peers.Flush(2, at: 10.21f);
        MP.UsePeer(1, peers[1]);
        PacketSenderAPI.Pending.Dequeue().Packet.OnDispatched();
        Equal(2, PacketSenderAPI.Pending.Count, "Confirmation for both clients");
        foreach (var (_, packet) in PacketSenderAPI.Pending)
            Equal(true, packet is HaulingPointStatePacket { Fields: SettingsFields.All }, "Effective snapshot");
        peers.Deliver();
    }
    ExpectSettings(peers, 100, drop: true, spill: false, bottle: true);
}

static void InvalidSettings()
{
    var point = new HaulingPoint(4, "Marker");
    PacketSenderAPI.Pending.Clear();
    MP.UsePeer(1, point);
    var packet = new HaulingPointStatePacket { Cell = 4, Fields = SettingsFields.None };
    HaulingPointNet.ApplyState(packet);
    packet.Fields = (SettingsFields)0x81;
    HaulingPointNet.ApplyState(packet);
    packet.Fields = SettingsFields.Spill;
    MP.UsePeer(2, point);
    HaulingPointNet.ApplyState(packet);
    Equal(false, point.willSpill, "Client ignores proposals");
    Equal(0, PacketSenderAPI.Pending.Count, "No sends for invalid masks or client proposals");
}

static void NativeSliderCapacity()
{
    var point = new HaulingPoint(4, "Marker");
    MP.UsePeer(2, point);
    // The native SliderControlHandler calls SetSliderValue; it is the only capacity writer.
    point.ApplySyncedCapacity(1234.4f);
    Equal(1234f, point.Capacity, "Rounded above 100kg");
    point.ApplySyncedCapacity(0.05f);
    Equal(0.05f, point.Capacity, "Fractions below 100kg kept");
    HaulingPointNet.AfterNativeCapacityApplied(point);
    Equal(false, MP.Applying, "Panel refresh guard restored");
    Equal(0, PacketSenderAPI.Pending.Count, "Native capacity never queues a state packet");
}

static void SliderStaleRelease()
{
    var marker = new HaulingPoint(4, "Marker");
    var leaving = new HaulingPoint(5, "Leaving");
    leaving.Removing = true;
    var other = new UnityEngine.GameObject("Vacuum", 293.15f, null);
    Equal(true, HaulingPointSliderPatch.Prefix(other), "Other building keeps native slider");
    Equal(true, HaulingPointSliderPatch.Prefix(marker.gameObject), "Live marker keeps native slider");
    Equal(false, HaulingPointSliderPatch.Prefix(leaving.gameObject), "Removing marker release suppressed");
    Equal(true, HaulingPointSliderPatch.Prefix(null), "Null target falls through");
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
    private readonly HaulingPointNet.PendingState[] pending = [new(), new(), new()];

    public SettingsPeers() => PacketSenderAPI.Pending.Clear();
    public HaulingPoint this[int peer] => points[peer - 1];

    public void ReplaceTarget(HaulingPoint point) => points[0] = point;

    private HaulingPoint Use(int peer, float at)
    {
        MP.UsePeer((ulong)peer, this[peer]);
        UnityEngine.Time.unscaledTime = at;
        return this[peer];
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

    public void Flush(int peer, float at) => pending[peer - 1].Flush(Use(peer, at));
    public string DebugPending(int peer) => $"pending?={pending[peer - 1].ToString()}";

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
