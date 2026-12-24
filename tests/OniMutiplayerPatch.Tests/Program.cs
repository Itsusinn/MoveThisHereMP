using System.Buffers.Binary;
using HarmonyLib;
using OniMutiplayerPatch;
using ONI_Together.Networking;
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
Check(ConfirmDialogScreen.LastTitle == "OniMutiplayerPatch" &&
    ConfirmDialogScreen.LastMessage != null &&
    ConfirmDialogScreen.LastMessage.Contains("is not supported") &&
    ConfirmDialogScreen.LastMessage.Contains("requires 0.9.1-alpha"),
    "Unsupported ONI Together version shows a warning popup");

var activeHarmony = new Harmony();
ModEntry.Initialize(activeHarmony, upstream);
Check(activeHarmony.Targets.Count == 3, "Supported ONI Together installs all side-screen hooks");

var infoPath = Path.Combine(Path.GetTempPath(), "oni-mutiplayer-" + Guid.NewGuid().ToString("N") + ".yaml");
try
{
    File.WriteAllText(infoPath, "minimumSupportedBuild: 764025\nversion: 0.9.1-alpha\nAPIVersion: 2\n");
    Check(ModEntry.VersionFromModInfo(infoPath) == "0.9.1-alpha", "Workshop mod_info version is used");
}
finally { File.Delete(infoPath); }

MP.Bind(upstream);
MultiplayerSession.InActiveSession = true;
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
