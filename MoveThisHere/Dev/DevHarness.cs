using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Newtonsoft.Json;
using MoveThisHere.Multiplayer;
using UnityEngine;

namespace MoveThisHere.Dev
{
    /// <summary>
    /// File-driven command harness for scripted in-game tests by agents, modelled
    /// on ONI Together's TestHarness. It is dormant unless MOVETHISHERE_TEST_DIR
    /// was set before the game started, so a normal player never creates the
    /// component, never polls a file and gets no log line.
    ///
    /// Every 0.5 s it reads new lines from &lt;dir&gt;\mth_commands.txt (one
    /// "hp ..." command per line) and appends one "&lt;verb&gt; =&gt; result" line
    /// to &lt;dir&gt;\mth_results.txt; dumps go to &lt;dir&gt;\mth_&lt;name&gt;.json.
    /// The commands drive the same entry points the UI uses (BuildTool.TryBuild,
    /// ISingleSliderControl.SetSliderValue, the user-menu toggles, UserNameable.SetName,
    /// DeconstructableHaulingPoint.OnDeconstruct), so what is tested here is what a
    /// player click does.
    ///
    /// It does not replace ONI Together's harness: use its commands for placement
    /// of vanilla buildings, dig/deconstruct/sweep, sandbox edits and region dumps,
    /// and the commands here for hauling-point settings and state.
    /// </summary>
    internal static class DevHarness
    {
        private const float PollSeconds = 0.5f;

        internal static readonly string Dir = Environment.GetEnvironmentVariable("MOVETHISHERE_TEST_DIR");

        private static long consumed;
        private static float nextPoll;

        internal static bool Enabled => !string.IsNullOrEmpty(Dir);

        private static string CommandsPath => Path.Combine(Dir, "mth_commands.txt");
        private static string ResultsPath => Path.Combine(Dir, "mth_results.txt");

        /// <summary>Called once from OnAllModsLoaded; a no-op unless the env var is set.</summary>
        internal static void Init()
        {
            if (!Enabled) return;

            try
            {
                Directory.CreateDirectory(Dir);
                var host = new GameObject("MoveThisHere_DevHarness");
                UnityEngine.Object.DontDestroyOnLoad(host);
                host.AddComponent<DevHarnessBehaviour>();
                Result("harness ready; dir=" + Dir);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MoveThisHere/Dev] harness init failed: " + e);
            }
        }

        internal static void Tick()
        {
            if (!Enabled) return;
            if (Time.realtimeSinceStartup < nextPoll) return;
            nextPoll = Time.realtimeSinceStartup + PollSeconds;

            try
            {
                if (!File.Exists(CommandsPath)) return;

                string text;
                long end;
                using (var stream = new FileStream(CommandsPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    // The file may have been replaced by a shorter one between polls.
                    if (stream.Length < consumed) consumed = 0;
                    if (stream.Length == consumed) return;

                    stream.Seek(consumed, SeekOrigin.Begin);
                    using var reader = new StreamReader(stream, Encoding.UTF8);
                    text = reader.ReadToEnd();
                    // Position, not Length: bytes appended while we were reading are
                    // not in `text` and must be read on the next poll.
                    end = stream.Position;
                }
                consumed = end;

                // A writer may be mid-line (the file is appended to, not replaced).
                // Keep the incomplete tail for the next poll instead of parsing it.
                if (text.Length > 0 && !text.EndsWith("\n", StringComparison.Ordinal))
                {
                    int lastNewline = text.LastIndexOf('\n');
                    string partial = lastNewline >= 0 ? text.Substring(lastNewline + 1) : text;
                    text = lastNewline >= 0 ? text.Substring(0, lastNewline) : string.Empty;
                    consumed -= Encoding.UTF8.GetByteCount(partial);
                }

                foreach (string raw in text.Split('\n'))
                {
                    string line = raw.TrimEnd('\r');
                    if (!HarnessCommand.TryParse(line, out var command, out string error))
                    {
                        if (!string.IsNullOrEmpty(error)) Result(line.Trim() + " => bad command: " + error);
                        continue;
                    }

                    string result;
                    try { result = Execute(command); }
                    catch (Exception e) { result = "EXCEPTION " + e.GetType().Name + ": " + e.Message; }
                    Result(command.Verb + " => " + result);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MoveThisHere/Dev] poll failed: " + e);
            }
        }

        private static void Result(string text)
        {
            // Fully qualified: ONI ships a global DateTime type that shadows System.DateTime.
            string line = "[" + System.DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + "] " + text;
            Debug.Log("[MoveThisHere/Dev] " + text);
            try { File.AppendAllText(ResultsPath, line + "\n"); } catch { }
        }

        private static string Execute(HarnessCommand command)
        {
            switch (command.Verb)
            {
                case "help":
                    return "help | status | list [cell] | dump [name] | build <cell> [drag] | "
                         + "vbuild <prefab> <cell> <element> [drag] | vcount <prefab> <cell> | "
                         + "vname <cell> [new] | vfilter <cell> [add|remove <tag>|clear] | panel | "
                         + "cap <cell> <name|-> <kg> | toggle <cell> <name|-> bottle|drop|spill <0|1> | "
                         + "rename <cell> <name> <new> | remove <cell> <name> | "
                         + "fill <cell> <name> <element|prefab> <kg> | select <cell> <name> | "
                         + "filter <cell> <name> [add|remove <tag>|clear] | "
                         + "slider <cell> <name> | tags <cell> <name> | copy <srcCell> <srcName> <dstCell> <dstName> | log <text>";

                case "status":
                {
                    var speed = SpeedControlScreen.Instance;
                    return string.Format(
                        CultureInfo.InvariantCulture,
                        "role={0} session={1} host={2} client={3} localId={4} game={5} paused={6} speed={7} "
                        + "cycle={8:F3} time={9:F1} points={10} dir={11}",
                        MP.Role, MP.InSession, MP.IsHost, MP.IsClient, MP.LocalId, InGame(),
                        speed != null ? speed.IsPaused.ToString() : "?",
                        speed != null ? speed.GetSpeed().ToString(CultureInfo.InvariantCulture) : "?",
                        Cycle(), TimeInCycle(), SortedPoints(null).Count, Dir);
                }

                case "list":
                {
                    int? cell = command.Arguments.Length > 0 ? CellArg(command.Arguments, 0) : (int?)null;
                    var points = SortedPoints(cell);
                    if (points.Count == 0) return cell.HasValue ? "no hauling point at cell " + cell.Value : "no hauling points";

                    var parts = new List<string>(points.Count);
                    foreach (var point in points) parts.Add(DescribePoint(point));
                    return string.Join(" | ", parts);
                }

                case "dump":
                {
                    string name = Arg(command.Arguments, 0) ?? "state";
                    string path = WriteJson("mth_" + SafeName(name), Snapshot());
                    return "wrote " + path;
                }

                case "build":
                {
                    if (!InGame()) return "not in game";
                    int cell = CellArg(command.Arguments, 0);
                    // "drag" continues the drag the previous build started: TryBuild
                    // then skips the same cell/orientation, exactly as a drag does.
                    bool keepDragCell = command.Arguments.Length > 1
                        && string.Equals(command.Arguments[1], "drag", StringComparison.OrdinalIgnoreCase);
                    return Build(cell, keepDragCell);
                }

                case "vbuild":
                {
                    if (!InGame()) return "not in game";
                    string prefab = Arg(command.Arguments, 0);
                    if (prefab == null) throw new ArgumentException("prefab is required");
                    int cell = CellArg(command.Arguments, 1);
                    string element = Arg(command.Arguments, 2) ?? "SandStone";
                    bool keepDragCell = command.Arguments.Length > 3
                        && string.Equals(command.Arguments[3], "drag", StringComparison.OrdinalIgnoreCase);
                    return BuildVanilla(prefab, cell, element, keepDragCell);
                }

                case "vcount":
                {
                    if (!InGame()) return "not in game";
                    string prefab = Arg(command.Arguments, 0);
                    if (prefab == null) throw new ArgumentException("prefab is required");
                    int cell = CellArg(command.Arguments, 1);
                    return "count=" + CountBuildings(prefab, cell) + " prefab=" + prefab + " cell=" + cell;
                }

                case "cap":
                {
                    if (!InGame()) return "not in game";
                    int cell = CellArg(command.Arguments, 0);
                    var point = RequirePoint(cell, Arg(command.Arguments, 1));
                    float value = FloatArg(command.Arguments, 2);
                    float clamped = Mathf.Clamp(value, 0f, point.totalMaxCapacity);

                    // The same two things a KSlider release does: the vanilla
                    // SliderSet callback calls SetSliderValue locally, and ONI
                    // Together's release hook sends the BuildingConfigPacket
                    // through SideScreenSyncHelper.SyncSliderChange to the other
                    // peer (the host also relays it to remaining clients).
                    point.SetSliderValue(clamped, 0);
                    if (MP.InSession)
                    {
                        var helper = AccessTools.TypeByName(
                            "ONI_Together.Patches.World.SideScreen.SideScreenSyncHelper");
                        var sync = helper == null ? null : AccessTools.Method(helper, "SyncSliderChange",
                            new[] { typeof(Component), typeof(float), typeof(int) });
                        if (sync == null) return "ONI Together SyncSliderChange not found";
                        try { sync.Invoke(null, new object[] { point, clamped, 0 }); }
                        catch (TargetInvocationException e) { return "slider sync failed: " + (e.InnerException ?? e); }
                    }

                    var screen = FindHaulingPointSliderScreen(point);
                    if (screen != null && screen.sliderSets.Count > 0)
                    {
                        var set = screen.sliderSets[0];
                        var slider = Traverse.Create(set).Field("valueSlider").GetValue();
                        var input = Traverse.Create(set).Field("numberInput").GetValue();
                        if (slider != null) Traverse.Create(slider).Property("value").SetValue(clamped);
                        if (input != null)
                        {
                            Traverse.Create(input).Method("SetDisplayValue", new[] { typeof(string) })
                                .GetValue(clamped.ToString(CultureInfo.InvariantCulture));
                        }
                    }
                    return string.Format(CultureInfo.InvariantCulture, "cap={0:F3}", point.GetSliderValue(0));
                }

                case "toggle":
                {
                    if (!InGame()) return "not in game";
                    int cell = CellArg(command.Arguments, 0);
                    var point = RequirePoint(cell, Arg(command.Arguments, 1));
                    string field = (Arg(command.Arguments, 2) ?? string.Empty).ToLowerInvariant();
                    bool value = BoolArg(command.Arguments, 3);

                    // The user-menu buttons toggle, so only press them when the value differs.
                    switch (field)
                    {
                        case "bottle":
                            if (point.allowManualPumpingStationFetching != value) point.OnChangeAllowManualPumpingStationFetching();
                            return "bottle=" + (point.allowManualPumpingStationFetching ? 1 : 0);
                        case "drop":
                            if (point.WillSelfDestruct != value) point.ToggleWillSelfDestruct();
                            return "drop=" + (point.WillSelfDestruct ? 1 : 0);
                        case "spill":
                            if (point.willSpill != value) point.OnChangeWillSpill();
                            return "spill=" + (point.willSpill ? 1 : 0);
                        default:
                            throw new ArgumentException("toggle expects bottle, drop or spill");
                    }
                }

                case "rename":
                {
                    if (!InGame()) return "not in game";
                    int cell = CellArg(command.Arguments, 0);
                    var point = RequirePoint(cell, Arg(command.Arguments, 1));
                    string name = Arg(command.Arguments, 2);
                    if (name == null) throw new ArgumentException("new name is required");

                    var named = point.GetComponent<UserNameable>();
                    if (named == null) return "no UserNameable";

                    // The rename dialog's entry point; a client asks the host from here.
                    named.SetName(name);
                    return "requested=\"" + Escape(name) + "\" now=\"" + Escape(HaulingPointNet.NameOf(point)) + "\"";
                }

                case "remove":
                {
                    if (!InGame()) return "not in game";
                    int cell = CellArg(command.Arguments, 0);
                    var point = RequirePoint(cell, Arg(command.Arguments, 1));
                    var deconstructable = point.GetComponent<DeconstructableHaulingPoint>();
                    if (deconstructable == null) return "no DeconstructableHaulingPoint";

                    deconstructable.OnDeconstruct();
                    return MP.Role == SessionRole.Client ? "requested" : "removed";
                }

                case "fill":
                {
                    if (!InGame()) return "not in game";
                    int cell = CellArg(command.Arguments, 0);
                    var point = RequirePoint(cell, Arg(command.Arguments, 1));
                    string elementName = Arg(command.Arguments, 2) ?? throw new ArgumentException("element is required");
                    float mass = FloatArg(command.Arguments, 3);

                    var element = ElementLoader.FindElementByName(elementName);
                    var storage = point.GetComponent<Storage>();
                    if (storage == null) return "no Storage";

                    // Not an element? Accept a prefab such as BottledWater/Canister, so
                    // the Auto-Spill test can store what duplicants actually deliver.
                    if (element == null)
                    {
                        var prefab = Assets.GetPrefab(TagManager.Create(elementName));
                        if (prefab == null) return "unknown element or prefab " + elementName;

                        var instance = Util.KInstantiate(prefab, Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore));
                        if (instance == null) return "could not instantiate " + elementName;
                        var primary = instance.GetComponent<PrimaryElement>();
                        if (primary != null)
                        {
                            primary.Mass = mass;
                            primary.Temperature = 293.15f;
                        }
                        instance.SetActive(true);
                        storage.Store(instance, true, false, true, false);
                        return string.Format(CultureInfo.InvariantCulture, "stored={0:F3}", storage.MassStored());
                    }
                    if (element.IsVacuum) return "vacuum cannot be stored";

                    // Spawn a real item and let Storage.Store receive it: that is the
                    // path duplicants take, and the one ONI Together's StorageStore
                    // patch broadcasts from. Writing the storage directly would only
                    // change this peer.
                    var substance = element.substance;
                    if (substance == null) return "element has no substance";

                    var item = substance.SpawnResource(
                        Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore),
                        mass, 293.15f, 0, 0, true, false, false);
                    if (item == null) return "could not spawn " + elementName;

                    storage.Store(item, true, false, true, false);

                    return string.Format(CultureInfo.InvariantCulture, "stored={0:F3}", storage.MassStored());
                }

                case "store":
                {
                    if (!InGame()) return "not in game";
                    int cell = CellArg(command.Arguments, 0);
                    var point = RequirePoint(cell, Arg(command.Arguments, 1));
                    int itemCell = CellArg(command.Arguments, 2);
                    var item = FirstGroundItem(itemCell);
                    if (item == null) return "no item at cell " + itemCell;
                    var storage = point.GetComponent<Storage>();
                    if (storage == null) return "no Storage";

                    // The same Storage.Store call a duplicant's delivery ends in;
                    // only how the item reached this point differs.
                    string prefab = item.name;
                    var primary = item.GetComponent<PrimaryElement>();
                    float mass = primary != null ? primary.Mass : 0f;
                    storage.Store(item, true, false, true, false);
                    return string.Format(CultureInfo.InvariantCulture,
                        "stored {0} {1:F3} => stored={2:F3}", prefab, mass, storage.MassStored());
                }

                case "select":
                {
                    if (!InGame()) return "not in game";
                    int cell = CellArg(command.Arguments, 0);
                    var point = RequirePoint(cell, Arg(command.Arguments, 1));
                    var selectable = point.GetComponent<KSelectable>();
                    if (selectable == null) return "no KSelectable";
                    if (SelectTool.Instance == null) return "no SelectTool";

                    // Opens the side screen, for "change it elsewhere while the panel is open".
                    SelectTool.Instance.Select(selectable, true);
                    return "selected " + Escape(HaulingPointNet.NameOf(point));
                }

                case "panel":
                {
                    // Observe the open controls independently of the marker's model.
                    foreach (var screen in UnityEngine.Object.FindObjectsOfType<SingleSliderSideScreen>())
                    {
                        if (!screen.isActiveAndEnabled || screen.sliderSets.Count == 0) continue;
                        if (!(Traverse.Create(screen).Field("target").GetValue() is HaulingPoint target)) continue;
                        var set = screen.sliderSets[0];
                        var slider = Traverse.Create(set).Field("valueSlider").Property("value").GetValue();
                        // SliderSet.UpdateLabel calls SetDisplayValue, bypassing currentValue.
                        var input = Traverse.Create(set.numberInput).Property("field").Property("text").GetValue();
                        return $"name={HaulingPointNet.NameOf(target)} slider={slider} input={input}";
                    }
                    return "no active hauling point slider";
                }

                case "slider":
                {
                    if (!InGame()) return "not in game";
                    int cell = CellArg(command.Arguments, 0);
                    var point = RequirePoint(cell, Arg(command.Arguments, 1));
                    var screen = FindHaulingPointSliderScreen(point);
                    if (screen == null) return "no active hauling point slider";
                    var set = screen.sliderSets[0];
                    var slider = Traverse.Create(set).Field("valueSlider").GetValue();
                    var input = Traverse.Create(set).Field("numberInput").GetValue();
                    float sliderValue = 0f, inputValue = 0f;
                    if (slider != null) sliderValue = Traverse.Create(slider).Property("value").GetValue<float>();
                    if (input != null) inputValue = Traverse.Create(input).Property("currentValue").GetValue<float>();
                    return string.Format(CultureInfo.InvariantCulture,
                        "target={0} slider={1:F3} input={2:F3} model={3:F3}",
                        HaulingPointNet.NameOf(point), sliderValue, inputValue, point.GetSliderValue(0));
                }

                case "vname":
                {
                    if (!InGame()) return "not in game";
                    var args = command.Arguments;
                    int cell = CellArg(args, 0);
                    if (!Grid.IsValidCell(cell)) return "invalid cell " + cell;
                    var building = Grid.Objects[cell, (int)ObjectLayer.Building];
                    var named = building != null ? building.GetComponent<UserNameable>() : null;
                    if (named == null) return "no UserNameable";
                    if (args.Length == 2) named.SetName(args[1]);
                    return "name=" + named.savedName;
                }

                case "vfilter":
                case "filter":
                {
                    if (!InGame()) return "not in game";
                    var args = command.Arguments;
                    int cell = CellArg(args, 0);
                    if (!Grid.IsValidCell(cell)) return "invalid cell " + cell;
                    bool vanilla = command.Verb == "vfilter";
                    var building = vanilla ? Grid.Objects[cell, (int)ObjectLayer.Building]
                        : RequirePoint(cell, Arg(args, 1)).gameObject;
                    var filter = building != null ? building.GetComponent<TreeFilterable>() : null;
                    if (filter == null) return "no TreeFilterable";
                    int index = vanilla ? 1 : 2;
                    string action = Arg(args, index);
                    if (action == "clear" && args.Length == index + 1) filter.UpdateFilters(new HashSet<Tag>());
                    else if ((action == "add" || action == "remove") && args.Length == index + 2 && args[index + 1].Length > 0)
                    {
                        var tag = new Tag(args[index + 1]);
                        if (action == "add") filter.AddTagToFilter(tag);
                        else filter.RemoveTagFromFilter(tag);
                    }
                    else if (args.Length != index) return "expected add|remove <tag> or clear";

                    var names = new List<string>();
                    foreach (var tag in filter.GetTags()) names.Add(tag.Name);
                    names.Sort(StringComparer.Ordinal);
                    return "accepted=" + (names.Count == 0 ? "<none>" : string.Join(",", names));
                }

                case "tags":
                {
                    if (!InGame()) return "not in game";
                    int cell = CellArg(command.Arguments, 0);
                    var point = RequirePoint(cell, Arg(command.Arguments, 1));
                    var tags = Traverse.Create(point).Field("forbidden_tags").GetValue<Tag[]>();
                    if (tags == null || tags.Length == 0) return "forbidden=<none>";

                    var names = new List<string>(tags.Length);
                    foreach (var tag in tags) names.Add(tag.Name);
                    return "forbidden=" + string.Join(",", names);
                }

                case "copy":
                {
                    if (!InGame()) return "not in game";
                    var source = RequirePoint(CellArg(command.Arguments, 0), Arg(command.Arguments, 1));
                    int targetCell = CellArg(command.Arguments, 2);
                    RequirePoint(targetCell, Arg(command.Arguments, 3));

                    var tool = CopySettingsTool.Instance;
                    if (tool == null) return "no CopySettingsTool";

                    // The same flow as the copy-settings tool: pick a source, then drag
                    // onto the target. OnCopySettings applies the whole settings set.
                    tool.SetSourceObject(source.gameObject);
                    PlayerController.Instance.ActivateTool(tool);

                    // DragTool's handlers are protected in the non-publicized assemblies.
                    var onDrag = AccessTools.Method(typeof(CopySettingsTool), "OnDragTool", new[] { typeof(int), typeof(int) });
                    var onComplete = AccessTools.Method(typeof(CopySettingsTool), "OnDragComplete", new[] { typeof(Vector3), typeof(Vector3) });
                    if (onDrag == null || onComplete == null) return "CopySettingsTool handlers not found";
                    onDrag.Invoke(tool, new object[] { targetCell, 0 });
                    onComplete.Invoke(tool, new object[] { Vector3.zero, Vector3.zero });
                    PlayerController.Instance.ActivateTool(SelectTool.Instance);

                    var copied = RequirePoint(targetCell, Arg(command.Arguments, 3));
                    return "target=" + DescribePoint(copied);
                }

                case "log":
                    return string.Join(" ", command.Arguments);

                default:
                    return "unknown command (try 'hp help')";
            }
        }

        private static SingleSliderSideScreen FindHaulingPointSliderScreen(HaulingPoint point)
        {
            foreach (var screen in UnityEngine.Object.FindObjectsOfType<SingleSliderSideScreen>())
            {
                if (!screen.isActiveAndEnabled || screen.sliderSets.Count == 0) continue;
                if (Traverse.Create(screen).Field("target").GetValue() is HaulingPoint target && target == point)
                    return screen;
            }
            return null;
        }

        private static string Build(int cell, bool keepDragCell)
        {
            var def = Assets.GetBuildingDef(HaulingPointConfig.Id);
            if (def == null) return "no HaulingPoint def";

            var tool = BuildTool.Instance;
            if (tool == null) return "no BuildTool";
            if (!Grid.IsValidCell(cell)) return "invalid cell " + cell;

            var before = new HashSet<HaulingPoint>(SortedPoints(null));

            var tryBuild = AccessTools.Method(typeof(BuildTool), "TryBuild", new[] { typeof(int) });
            if (tryBuild == null) return "BuildTool.TryBuild not found";

            var traverse = Traverse.Create(tool);
            // A continued drag must not re-activate the tool: Activate resets the
            // drag cell, and TryBuild would then build the same cell a second time.
            bool active = keepDragCell && traverse.Field("def").GetValue<BuildingDef>() == def;
            if (!active)
            {
                // The same steps a click performs: select the building in the plan
                // screen (BuildTool's post-processing reads the priority and the
                // product info panel from there), activate the tool, then the private
                // TryBuild. Reflection is required for TryBuild because the mod is
                // compiled against the non-publicized game assembly.
                try { PlanScreen.Instance?.CopyBuildingOrder(def, "DEFAULT_FACADE"); }
                catch (Exception e) { Debug.LogWarning("[MoveThisHere/Dev] plan screen selection failed: " + e); }

                var elements = new List<Tag> { SimHashes.Unobtanium.CreateTag() };
                tool.Activate(def, elements, "DEFAULT_FACADE");
                traverse = Traverse.Create(tool);
                // A fresh click starts with no previous drag cell.
                traverse.Field("lastDragCell").SetValue(-1);
            }

            traverse.Field("buildingOrientation").SetValue(Orientation.Neutral);

            string warning = null;
            try { tryBuild.Invoke(tool, new object[] { cell }); }
            catch (Exception e) { warning = DescribeException(e); }

            foreach (var point in SortedPoints(null))
            {
                if (before.Contains(point)) continue;
                // TryBuild can throw after BuildingDef.Build created the object; the
                // marker still spawns and syncs, so report it with the warning.
                return "placed " + DescribePoint(point) + (warning != null ? " (warning: " + warning + ")" : string.Empty);
            }
            if (warning != null) return "nothing placed, BuildTool threw: " + warning;
            return "nothing placed (invalid location?)";
        }

        /// <summary>
        /// Same TryBuild path a click takes, for any building def, so a drag test
        /// can run against a vanilla building (for example a Tile blueprint).
        /// On a continued drag the element argument is ignored because the tool
        /// keeps the selected elements and orientation from its activation.
        /// </summary>
        private static string BuildVanilla(string prefab, int cell, string element, bool keepDragCell)
        {
            var def = Assets.GetBuildingDef(prefab);
            if (def == null) return "unknown def " + prefab;
            if (!Grid.IsValidCell(cell)) return "invalid cell " + cell;

            var tool = BuildTool.Instance;
            if (tool == null) return "no BuildTool";

            int before = CountBuildings(prefab, cell);

            var tryBuild = AccessTools.Method(typeof(BuildTool), "TryBuild", new[] { typeof(int) });
            if (tryBuild == null) return "BuildTool.TryBuild not found";

            var traverse = Traverse.Create(tool);
            bool active = keepDragCell && traverse.Field("def").GetValue<BuildingDef>() == def;
            if (!active)
            {
                try { PlanScreen.Instance?.CopyBuildingOrder(def, "DEFAULT_FACADE"); }
                catch (Exception e) { Debug.LogWarning("[MoveThisHere/Dev] plan screen selection failed: " + e); }

                var elements = new List<Tag> { TagManager.Create(element) };
                tool.Activate(def, elements, "DEFAULT_FACADE");
                traverse = Traverse.Create(tool);
                traverse.Field("lastDragCell").SetValue(-1);
            }
            traverse.Field("buildingOrientation").SetValue(Orientation.Neutral);

            string warning = null;
            try { tryBuild.Invoke(tool, new object[] { cell }); }
            catch (Exception e) { warning = DescribeException(e); }

            int after = CountBuildings(prefab, cell);
            return "vbuild " + prefab + " cell=" + cell + " count " + before + "->" + after
                + (warning != null ? " (warning: " + warning + ")" : string.Empty);
        }

        /// <summary>
        /// Counts real blueprints/completed buildings of one prefab on a cell.
        /// Building previews also carry a Building component, so only objects with
        /// Constructable or BuildingComplete are counted.
        /// </summary>
        private static int CountBuildings(string prefab, int cell)
        {
            int count = 0;
            foreach (var building in UnityEngine.Object.FindObjectsOfType<Building>())
            {
                if (building == null || building.Def == null) continue;
                if (building.Def.PrefabID != prefab) continue;
                if (Grid.PosToCell(building) != cell) continue;
                if (building.GetComponent<Constructable>() == null
                    && building.GetComponent<BuildingComplete>() == null) continue;
                count++;
            }
            return count;
        }

        private static bool InGame() => Game.Instance != null;

        private static float Cycle() =>
            GameClock.Instance != null ? GameClock.Instance.GetTimeInCycles() : -1f;

        private static float TimeInCycle() =>
            GameClock.Instance != null ? GameClock.Instance.GetTime() : -1f;

        private static List<HaulingPoint> SortedPoints(int? cell)
        {
            var points = new List<HaulingPoint>();
            foreach (var point in UnityEngine.Object.FindObjectsOfType<HaulingPoint>())
            {
                if (point == null) continue;
                if (cell.HasValue && Grid.PosToCell(point) != cell.Value) continue;
                points.Add(point);
            }

            points.Sort((a, b) =>
            {
                int byCell = Grid.PosToCell(a).CompareTo(Grid.PosToCell(b));
                return byCell != 0 ? byCell : string.CompareOrdinal(HaulingPointNet.NameOf(a), HaulingPointNet.NameOf(b));
            });
            return points;
        }

        /// <summary>
        /// Finds the one marker matching cell + exact name. "-" or no name means
        /// "the only marker on that cell"; ambiguity is an error rather than a
        /// silent guess, because stacked markers are a case under test.
        /// </summary>
        private static HaulingPoint RequirePoint(int cell, string key)
        {
            if (!Grid.IsValidCell(cell)) throw new ArgumentException("invalid cell " + cell);

            var matches = new List<HaulingPoint>();
            foreach (var point in SortedPoints(cell))
            {
                if (string.IsNullOrEmpty(key) || key == "-" || HaulingPointNet.NameOf(point) == key) matches.Add(point);
            }

            if (matches.Count == 1) return matches[0];
            if (matches.Count == 0)
                throw new ArgumentException("no hauling point at cell " + cell
                    + (string.IsNullOrEmpty(key) || key == "-" ? string.Empty : " named \"" + key + "\""));
            throw new ArgumentException(matches.Count + " hauling points at cell " + cell + " match; pass the exact name");
        }

        /// <summary>First pickupable lying on a cell, through the same layer list the game sweeps from.</summary>
        private static GameObject FirstGroundItem(int cell)
        {
            if (!Grid.IsValidCell(cell)) throw new ArgumentException("invalid cell " + cell);

            var head = Grid.Objects[cell, (int)ObjectLayer.Pickupables];
            var pickupable = head != null ? head.GetComponent<Pickupable>() : null;
            var item = pickupable != null ? pickupable.objectLayerListItem : null;
            while (item != null)
            {
                if (item.gameObject != null) return item.gameObject;
                item = item.nextItem;
            }
            return null;
        }

        private static string DescribePoint(HaulingPoint point)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "cell={0} name=\"{1}\" cap={2:F3} stored={3:F3} drop={4} spill={5} bottle={6} netId={7}",
                Grid.PosToCell(point),
                Escape(HaulingPointNet.NameOf(point)),
                point.GetSliderValue(0),
                point.AmountStored,
                point.WillSelfDestruct ? 1 : 0,
                point.willSpill ? 1 : 0,
                point.allowManualPumpingStationFetching ? 1 : 0,
                NetIdOf(point.gameObject));
        }

        private static Dictionary<string, object> Snapshot()
        {
            var points = new List<Dictionary<string, object>>();
            foreach (var point in SortedPoints(null))
            {
                var items = new List<Dictionary<string, object>>();
                var storage = point.GetComponent<Storage>();
                if (storage != null && storage.items != null)
                {
                    foreach (var item in storage.items)
                    {
                        if (item == null) continue;
                        var primary = item.GetComponent<PrimaryElement>();
                        items.Add(new Dictionary<string, object>
                        {
                            ["prefab"] = item.PrefabID().ToString(),
                            ["element"] = primary != null ? primary.ElementID.ToString() : string.Empty,
                            ["mass"] = primary != null ? Math.Round(primary.Mass, 3) : 0,
                        });
                    }
                }

                int cell = Grid.PosToCell(point);
                Grid.CellToXY(cell, out int x, out int y);
                points.Add(new Dictionary<string, object>
                {
                    ["cell"] = cell,
                    ["x"] = x,
                    ["y"] = y,
                    ["name"] = HaulingPointNet.NameOf(point),
                    ["material"] = point.GetComponent<PrimaryElement>()?.ElementID.ToString(),
                    ["capacity"] = Math.Round(point.GetSliderValue(0), 3),
                    ["stored"] = Math.Round(point.AmountStored, 3),
                    ["selfDestruct"] = point.WillSelfDestruct,
                    ["spill"] = point.willSpill,
                    ["allowBottle"] = point.allowManualPumpingStationFetching,
                    ["netId"] = NetIdOf(point.gameObject),
                    ["items"] = items,
                });
            }

            return new Dictionary<string, object>
            {
                // Split so a peer-to-peer diff can ignore this block and compare
                // only `points`: role, clock and local id legitimately differ.
                ["meta"] = new Dictionary<string, object>
                {
                    ["role"] = MP.Role.ToString(),
                    ["session"] = MP.InSession,
                    ["host"] = MP.IsHost,
                    ["localId"] = MP.LocalId,
                    ["cycle"] = Math.Round(Cycle(), 3),
                    ["time"] = Math.Round(TimeInCycle(), 1),
                },
                ["points"] = points,
            };
        }

        /// <summary>
        /// Best effort: ONI Together's NetworkIdentity is resolved by name so the
        /// harness also runs, and dumps, without ONI Together installed.
        /// </summary>
        private static int NetIdOf(GameObject go)
        {
            if (go == null) return 0;

            for (var transform = go.transform; transform != null; transform = transform.parent)
            {
                foreach (var component in transform.GetComponents<Component>())
                {
                    if (component == null) continue;
                    var type = component.GetType();
                    if (type.Name != "NetworkIdentity") continue;

                    // Upstream stores it as a public field, not a property.
                    var field = type.GetField("NetId", BindingFlags.Public | BindingFlags.Instance);
                    if (field != null)
                    {
                        try { return Convert.ToInt32(field.GetValue(component), CultureInfo.InvariantCulture); }
                        catch (Exception) { return 0; }
                    }

                    var property = type.GetProperty("NetId", BindingFlags.Public | BindingFlags.Instance);
                    if (property == null) continue;

                    try { return Convert.ToInt32(property.GetValue(component), CultureInfo.InvariantCulture); }
                    catch (Exception) { return 0; }
                }
            }
            return 0;
        }

        private static string WriteJson(string name, object data)
        {
            string path = Path.Combine(Dir, SafeName(name) + ".json");
            File.WriteAllText(path, JsonConvert.SerializeObject(data, Formatting.Indented));
            return path;
        }

        private static string SafeName(string name)
        {
            var builder = new StringBuilder(name.Length);
            foreach (char c in name)
                builder.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
            return builder.Length == 0 ? "state" : builder.ToString();
        }

        private static string Escape(string text) =>
            (text ?? string.Empty).Replace('"', '\'').Replace('|', '/').Replace('\n', ' ').Replace('\r', ' ');

        /// <summary>Innermost message: reflection and Unity wrap the useful one.</summary>
        private static string DescribeException(Exception error)
        {
            var inner = error;
            while (inner.InnerException != null) inner = inner.InnerException;
            return inner.GetType().Name + ": " + inner.Message;
        }

        private static string Arg(string[] arguments, int index) =>
            index < arguments.Length ? arguments[index] : null;

        private static int CellArg(string[] arguments, int index)
        {
            string raw = Arg(arguments, index);
            if (raw == null) throw new ArgumentException("cell is required");

            int comma = raw.IndexOf(',');
            if (comma < 0) return int.Parse(raw, CultureInfo.InvariantCulture);

            var parts = raw.Split(',');
            if (parts.Length != 2) throw new ArgumentException("cell must be an index or x,y: " + raw);
            return Grid.XYToCell(
                int.Parse(parts[0], CultureInfo.InvariantCulture),
                int.Parse(parts[1], CultureInfo.InvariantCulture));
        }

        private static float FloatArg(string[] arguments, int index)
        {
            string raw = Arg(arguments, index);
            if (raw == null) throw new ArgumentException("number is required");
            return float.Parse(raw, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static bool BoolArg(string[] arguments, int index)
        {
            string raw = (Arg(arguments, index) ?? "1").Trim();
            if (raw == "1" || raw.Equals("true", StringComparison.OrdinalIgnoreCase) || raw.Equals("on", StringComparison.OrdinalIgnoreCase)) return true;
            if (raw == "0" || raw.Equals("false", StringComparison.OrdinalIgnoreCase) || raw.Equals("off", StringComparison.OrdinalIgnoreCase)) return false;
            throw new ArgumentException("expected 0 or 1: " + raw);
        }
    }

    /// <summary>Main-thread pump for <see cref="DevHarness"/>; only created when the harness is enabled.</summary>
    internal sealed class DevHarnessBehaviour : MonoBehaviour
    {
        private void Update() => DevHarness.Tick();
    }
}
