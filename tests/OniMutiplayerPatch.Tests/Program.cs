using System.Buffers.Binary;
using HarmonyLib;
using OniMutiplayerPatch;
using ONI_Together.Networking;
using ONI_Together.Networking.Packets.Tools.Build;
using ONI_Together.Patches.World.SideScreen;

static void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
    Console.WriteLine("PASS " + name);
}

var folder = args.Single();
Check(Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
    .Select(path => Path.GetRelativePath(folder, path)).ToHashSet()
    .SetEquals(new[] { "OniMutiplayerPatch.dll", "mod.yaml", "mod_info.yaml", "preview.png" })
    && File.ReadAllText(Path.Combine(folder, "mod.yaml")).Contains("staticID: OniMutiplayerPatch"),
    "Standalone mod payload");

var preview = File.ReadAllBytes(Path.Combine(folder, "preview.png"));
Check(preview.Length > 24 && preview.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })
    && BinaryPrimitives.ReadInt32BigEndian(preview.AsSpan(16)) == 600
    && BinaryPrimitives.ReadInt32BigEndian(preview.AsSpan(20)) == 600,
    "Workshop preview is a 600 x 600 PNG");

var harmony = new Harmony();
new ModEntry().OnAllModsLoaded(harmony, Array.Empty<KMod.Mod>());
Check(harmony.Targets.Count == 0, "Absent ONI Together installs no hooks");
var upstream = typeof(MultiplayerSession).Assembly;

var wrongVersionHarmony = new Harmony();
ModEntry.Initialize(wrongVersionHarmony, typeof(object).Assembly);
Check(wrongVersionHarmony.Targets.Count == 0, "Unsupported ONI Together version installs no hooks");

var activeHarmony = new Harmony();
ModEntry.Initialize(activeHarmony, upstream);
Check(activeHarmony.Targets.Count == 7, "Supported ONI Together installs all patch groups");

MP.Bind(upstream);
BuildOrders.Install(harmony, upstream);
var tool = new BuildTool();
var packet = new BuildPacket();
BuildOrders.Begin(tool, 17, tool.def, out var state);
Check(BuildOrders.BeforeSend(packet), "Solo unchanged");
BuildOrders.End(state);
MultiplayerSession.InActiveSession = true;
BuildOrders.Begin(tool, 17, tool.def, out state);
Check(!BuildOrders.BeforeSend(packet), "Repeated drag early return");
BuildOrders.RecordResult(tool, new(17), null);
BuildOrders.RecordResult(tool, new(18), new());
BuildOrders.RecordResult(new(), new(17), new());
Check(!BuildOrders.BeforeSend(packet), "Rejected and unrelated placements");
Check(BuildOrders.BeforeSend(new object())
    && BuildOrders.BeforeSend(new BuildPacket { Cell = 18 })
    && BuildOrders.BeforeSend(new BuildPacket { PrefabID = "Ladder" })
    && BuildOrders.BeforeSend(new BuildPacket { Orientation = Orientation.R90 })
    && BuildOrders.BeforeSend(new BuildPacket { ObjectLayer = ObjectLayer.Wire }), "Unrelated sends pass");
BuildOrders.Begin(tool, 17, tool.def, out var nested);
BuildOrders.RecordResult(tool, new(17), new());
Check(BuildOrders.BeforeSend(packet), "Successful nested build");
BuildOrders.End(nested);
Check(!BuildOrders.BeforeSend(packet), "Nested success does not validate the outer attempt");
BuildOrders.Begin(tool, 17, null, out nested);
Check(BuildOrders.BeforeSend(packet), "A nested call without a definition masks the outer attempt");
BuildOrders.End(nested);
Check(!BuildOrders.BeforeSend(packet), "Outer rejection survives an invalid nested call");
BuildOrders.End(state);
Check(BuildOrders.BeforeSend(packet), "Finalizer restores sender");
for (int i = 0; i < 2; i++)
{
    BuildOrders.Begin(tool, 17, tool.def, out state);
    BuildOrders.RecordResult(tool, new(17), new());
    Check(BuildOrders.BeforeSend(packet), "Independent same-cell placement " + i);
    BuildOrders.End(state);
}

void CheckPanel(object panel, Action<Action> bind, Action trigger, int expected)
{
    var type = panel.GetType();
    SideScreens.Install(harmony, upstream, type);
    var target = type.GetMethod("SetTarget");
    var received = new List<int>();
    for (int i = 0; i < 20; i++)
    {
        int index = i;
        SideScreens.BeforeTarget(panel, target);
        bind(() => received.Add(index));
    }
    trigger();
    Check(received.SequenceEqual(Enumerable.Repeat(19, expected)), type.Name + " only sends for current target");
    SideScreens.BeforeTarget(panel, target);
    trigger();
    Check(received.Count == expected, type.Name + " clears stale callbacks on unbind");
}

var single = new SingleSliderSideScreen();
var integer = new IntSliderSideScreen();
var checkbox = new SingleCheckboxSideScreen();
int other = 0;
void TestSlider(object panel, SliderSet set, Action<SliderSet, Action> bind)
{
    set.valueSlider.onReleaseHandle += () => other++;
    set.numberInput.onEndEdit += () => other++;
    CheckPanel(panel, callback => bind(set, callback), () => { set.valueSlider.Release(); set.numberInput.Edit(); }, 2);
}
TestSlider(single, single.sliderSets[0], SingleSliderSideScreen_SetTarget_Patch.Postfix);
TestSlider(integer, integer.sliderSets[0], IntSliderSideScreen_SetTarget_Patch.Postfix);
checkbox.toggle.onValueChanged += _ => other++;
CheckPanel(checkbox, callback => SingleCheckboxSideScreen_SetTarget_Patch.Postfix(checkbox.toggle, callback),
    checkbox.toggle.Toggle, 1);
Check(other == 10, "Game and third-party listeners preserved");

MultiplayerSession.InActiveSession = false;
int soloCallbacks = 0;
SingleCheckboxSideScreen_SetTarget_Patch.Postfix(checkbox.toggle, () => soloCallbacks++);
var checkboxTarget = typeof(SingleCheckboxSideScreen).GetMethod("SetTarget");
SideScreens.BeforeTarget(checkbox, checkboxTarget);
checkbox.toggle.Toggle();
Check(soloCallbacks == 1, "Solo rebinding leaves existing callbacks alone");
MultiplayerSession.InActiveSession = true;
SideScreens.BeforeTarget(checkbox, checkboxTarget);
checkbox.toggle.Toggle();
Check(soloCallbacks == 1 && other == 12, "First session bind removes only stale upstream callbacks");

var write = new CodeInstruction(System.Reflection.Emit.OpCodes.Call, typeof(SimMessages).GetMethod("ModifyCell"));
var otherCall = new CodeInstruction(System.Reflection.Emit.OpCodes.Call, typeof(Grid).GetMethod("IsValidCell"));
var rewritten = TileUpdates.Transpile(new[] { otherCall, write }).ToArray();
Check(rewritten[0].operand.Equals(typeof(Grid).GetMethod("IsValidCell")) &&
    ((System.Reflection.MethodInfo)rewritten[1].operand).Name == nameof(TileUpdates.ApplyCell),
    "World update rewrites only the simulation cell write");

static bool Writes(int cell = 0, SimMessages.ReplaceType mode = SimMessages.ReplaceType.Replace)
{
    int before = SimMessages.Calls;
    TileUpdates.ApplyCell(cell, 1, 293f, 1f, 0, 0, mode, false, -1);
    return SimMessages.Calls == before + 1;
}
var tile = new UnityEngine.GameObject { Occupier = new() };
Grid.Objects[0, (int)ObjectLayer.FoundationTile] = tile;
Check(Writes(), "Blueprint does not protect the cell");
tile.Building = new();
Check(!Writes() && Writes(1), "Completed tile rejects stale world data only in its cell");
Check(Writes(mode: SimMessages.ReplaceType.Other), "Other simulation modes unaffected");
MultiplayerSession.InActiveSession = false;
Check(Writes(), "No cell filtering outside multiplayer");
MultiplayerSession.InActiveSession = true;
tile.Building.Def.PrefabID = "Other";
Check(Writes(), "Other buildings unaffected");
tile.Building.Def.PrefabID = TileConfig.ID;
tile.Occupier = null;
Check(Writes(), "Tile without a simulation occupier is not protected");
tile.Occupier = new();
tile.Occupier.doReplaceElement = false;
Check(Writes(), "Non-occupying foundation unaffected");
Grid.Objects[0, (int)ObjectLayer.FoundationTile] = null;
Check(Writes(), "World data applies again after removal");
