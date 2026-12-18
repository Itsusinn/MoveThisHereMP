using MoveThisHere;
using MoveThisHere.Dev;
using MoveThisHere.Multiplayer;
using ONI_Together_API.Networking;

var failures = 0;
Run("Repeated TryBuild does not create a remote marker", RepeatedBuild);
Run("A new marker on a cell with an existing marker is sent", StackedBuild);
Run("A repeated vanilla TryBuild sends no packet", RepeatedVanillaBuild);
Run("A queued vanilla placement is still sent", QueuedVanillaBuild);
Run("Duplicate incoming vanilla build orders are skipped", DuplicateVanillaPackets);
Run("A solid cell is rejected locally and on the receiving peer", SolidCellBuild);
Run("Local and remote markers both use Vacuum", PlacementMaterial);
Run("Native instant build uses the same material and temperature", InstantPlacementMaterial);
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
    Equal(true, packet != null && packet.InstantBuild, "New placement sent despite the occupied layer");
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

static void RepeatedVanillaBuild()
{
    MP.UsePeer(1);
    const int cell = 7;
    Grid.Objects[cell, (int)ObjectLayer.Building] = null;

    var first = TryBuildDef(Assets.Drywall, cell, createsBuilding: true, viaInstantiate: true);
    Equal(true, first != null, "The actual placement was sent");
    Equal(false, first.InstantBuild, "A vanilla placement keeps its real instant-build flag");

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

    var packet = new BuildPacket(cell, false) { PrefabID = Assets.Drywall.PrefabID };
    Equal(true, BuildPacketPatch.Prefix(packet), "The first order was allowed");
    Equal(false, BuildPacketPatch.Prefix(packet), "A repeat in the same frame was skipped");

    Grid.Objects[cell, (int)ObjectLayer.Building] = new UnityEngine.GameObject("Unobtanium", 293f, null)
    {
        BuildingComponent = new Building { Def = Assets.Drywall },
        ConstructableComponent = new Constructable(),
    };
    UnityEngine.Time.frameCount++;
    Equal(false, BuildPacketPatch.Prefix(packet), "An existing blueprint on the cell was skipped");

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
    Equal(true, packet.InstantBuild, "The outgoing placement describes a complete marker");
    var local = Grid.Objects[cell, 0];
    Grid.Objects[cell, 0] = null;
    BuildPacketPatch.Prefix(packet);
    return (local, Grid.Objects[cell, 0]);
}

static BuildPacket TryBuildDef(BuildingDef def, int cell, bool createsBuilding, bool viaInstantiate)
{
    var tool = new BuildTool { Def = def };
    BuildTool_HaulingPointPlacement_Patch.Prefix(tool, cell, def, out var previous);
    try
    {
        if (createsBuilding)
        {
            if (viaInstantiate)
                BuildTool_HaulingPointPlacement_Patch.NoteInstantiated();
            else
                def.Build(cell, Orientation.Default, null, [new Tag("Vacuum")], 293.15f, "DEFAULT_FACADE", false, 0);
        }

        bool send = BuildTool_HaulingPointPlacement_Patch.BeforeMultiplayerPostfix(tool, cell, out var savedFlag);
        try { return send ? new BuildPacket(cell, false) { PrefabID = def.PrefabID } : null; }
        finally { BuildTool_HaulingPointPlacement_Patch.AfterMultiplayerPostfix(savedFlag); }
    }
    finally { BuildTool_HaulingPointPlacement_Patch.Finalizer(previous); }
}

// Model the two TryBuild paths and ONI Together's postfix as
// observed in the installed assemblies. Unity object creation is represented
// by a Grid entry so the test can observe local and remote placements.
static BuildPacket TryBuild(int cell, bool createsBuilding)
{
    var tool = new BuildTool();
    bool instantBuild = DebugHandler.InstantBuildMode;
    BuildTool_HaulingPointPlacement_Patch.Prefix(tool, cell, tool.Def, out var previous);
    try
    {
        Equal(instantBuild, DebugHandler.InstantBuildMode, "Debug flag during local placement");
        if (createsBuilding)
        {
            var material = DebugHandler.InstantBuildMode ? "Unobtanium" : "Vacuum";
            var temperature = DebugHandler.InstantBuildMode ? 500f : 293.15f;
            tool.Def.Build(cell, Orientation.Default, null, [new Tag(material)], temperature, "DEFAULT_FACADE", false, 0);
        }

        bool send = BuildTool_HaulingPointPlacement_Patch.BeforeMultiplayerPostfix(tool, cell, out var savedFlag);
        try { return send ? new BuildPacket(cell, DebugHandler.InstantBuildMode) : null; }
        finally { BuildTool_HaulingPointPlacement_Patch.AfterMultiplayerPostfix(savedFlag); }
    }
    finally { BuildTool_HaulingPointPlacement_Patch.Finalizer(previous); }
}

static void StaleName()
{
    var other = new HaulingPoint(3, "Marker #1");
    var renamed = new HaulingPoint(3, "New name");
    MP.UsePeer(1, other, renamed);
    PacketSenderAPI.Pending.Clear();

    HaulingPointNet.ApplyState(new HaulingPointStatePacket { Cell = 3, Key = "Old name", Capacity = 200, Sender = 2 });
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

    HaulingPointNet.ApplyState(new HaulingPointStatePacket { Cell = 3, Key = "Unique name", Capacity = 200, Sender = 1 });
    HaulingPointNet.ApplyState(new HaulingPointStatePacket { Cell = 3, Key = null, Capacity = 0, Sender = 1 });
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
    HaulingPointNet.RequestRename(clientTarget, "Renamed");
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

    PacketSenderAPI.Pending.Clear();
    MP.UsePeer(1, hostNeighbor, hostTarget);
    HaulingPointNet.RequestRename(hostTarget, "Neighbor");
    Equal("Renamed", HaulingPointNet.NameOf(hostTarget), "Target name after collision");
    Equal(0, PacketSenderAPI.Pending.Count, "Rebroadcasts for a rejected rename");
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

sealed class BuildPacket(int cell, bool instantBuild)
{
    public string PrefabID = HaulingPointConfig.Id;
    public int Cell = cell;
    public Orientation Orientation = Orientation.Default;
    public bool InstantBuild = instantBuild;
}

sealed class SettingsPeers
{
    private readonly HaulingPoint[] points = [new(4, "Marker"), new(4, "Marker"), new(4, "Marker")];
    private readonly HaulingPointNet.PendingState[] pending = new HaulingPointNet.PendingState[3];

    public SettingsPeers() => PacketSenderAPI.Pending.Clear();

    public (float, float, float) Capacities => (points[0].Capacity, points[1].Capacity, points[2].Capacity);

    public void Edit(int peer, float capacity, float at)
    {
        var point = points[peer - 1];
        MP.UsePeer((ulong)peer, point);
        UnityEngine.Time.unscaledTime = at;
        point.Capacity = capacity;
        pending[peer - 1].Capture(point);
    }

    public void Flush(int peer, float at)
    {
        var point = points[peer - 1];
        MP.UsePeer((ulong)peer, point);
        UnityEngine.Time.unscaledTime = at;
        pending[peer - 1].Flush(point);
    }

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
