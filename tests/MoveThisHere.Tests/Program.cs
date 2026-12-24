using MoveThisHere.Multiplayer;
using ONI_Together.Networking.Packets.Architecture;
using System.Text;

var modFolder = args.Single();
Run("Mod package", () => CheckPackage(modFolder));
Run("Workshop descriptions", () => CheckWorkshopDescriptions(modFolder));

// Fixed payloads check compatibility even if the writer and reader change together.
// 2.6.0 slimmed the packets: one marker per cell means no Key field, and capacity
// is synced by ONI Together's native slider packet instead of this state packet.
Run("State packet carries the three toggles", () => CheckPacket(
    new HaulingPointStatePacket
    {
        Cell = 0x01020304,
        SelfDestruct = true, Spill = false, AllowBottle = false, Sender = 0x1122334455667788,
        Fields = SettingsFields.SelfDestruct | SettingsFields.AllowBottle,
    },
    "04 03 02 01 01 00 00 88 77 66 55 44 33 22 11 0A",
    packet => (packet.Cell, packet.SelfDestruct, packet.Spill, packet.AllowBottle, packet.Sender, packet.Fields)));

Run("State proposal with only the spill edited", () => CheckPacket(
    new HaulingPointStatePacket { Cell = 7, Spill = true, Fields = SettingsFields.Spill },
    "07 00 00 00 00 01 00 00 00 00 00 00 00 00 00 04",
    packet => (packet.Cell, packet.SelfDestruct, packet.Spill, packet.AllowBottle, packet.Sender, packet.Fields)));

Run("State packet with bottle delivery enabled", () => CheckPacket(
    new HaulingPointStatePacket { AllowBottle = true, Fields = SettingsFields.All },
    "00 00 00 00 00 00 01 00 00 00 00 00 00 00 00 0E",
    packet => (packet.Cell, packet.SelfDestruct, packet.Spill, packet.AllowBottle, packet.Sender, packet.Fields)));

Run("Despawn request", () => CheckPacket(
    new HaulingPointDespawnPacket { Cell = 2, Sender = 0x1020304050607080, Request = true },
    "02 00 00 00 80 70 60 50 40 30 20 10 01 00 00 00 00",
    packet => (packet.Cell, packet.Sender, packet.Request, packet.Dropped.Count)));

Run("Despawn broadcast with no drops", () => CheckPacket(
    new HaulingPointDespawnPacket { Cell = 3, Sender = 1 },
    "03 00 00 00 01 00 00 00 00 00 00 00 00 00 00 00 00",
    packet => (packet.Cell, packet.Sender, packet.Request, packet.Dropped.Count)));

Run("Despawn broadcast carries the host's drops", () => CheckPacket(
    new HaulingPointDespawnPacket
    {
        Cell = 4, Sender = 1,
        Dropped = { new HaulingPointStoragePacket.Item { Prefab = "SandStone", Mass = 2.5f, Temperature = 300f, NetId = 9 } },
    },
    "04 00 00 00 01 00 00 00 00 00 00 00 00 01 00 00 00 09 53 61 6E 64 53 74 6F 6E 65 00 00 20 40 00 00 96 43 09 00 00 00",
    packet => (packet.Cell, packet.Sender, packet.Request, DescribeDropped(packet))));

Run("Storage broadcast carries prefab, mass, temperature and NetId", () => CheckPacket(
    new HaulingPointStoragePacket
    {
        Cell = 7, Sender = 5,
        Items = { new HaulingPointStoragePacket.Item { Prefab = "SandStone", Mass = 2.5f, Temperature = 300f, NetId = 9 } },
    },
    "07 00 00 00 00 05 00 00 00 00 00 00 00 01 00 00 00 09 53 61 6E 64 53 74 6F 6E 65 00 00 20 40 00 00 96 43 09 00 00 00",
    packet => (packet.Cell, packet.Request, packet.Sender, DescribeItems(packet))));

Run("Storage request has no items", () => CheckPacket(
    new HaulingPointStoragePacket { Cell = 2, Request = true },
    "02 00 00 00 01 00 00 00 00 00 00 00 00 00 00 00 00",
    packet => (packet.Cell, packet.Request, packet.Sender, DescribeItems(packet))));

static void Run(string name, Action test)
{
    Console.WriteLine($"Checking {name}");
    test();
    Console.WriteLine($"PASS {name}");
}

static string DescribeItems(HaulingPointStoragePacket packet) =>
    string.Join(";", packet.Items.Select(item => item.Prefab + "/" + item.Mass + "/" + item.Temperature + "/" + item.NetId));

static string DescribeDropped(HaulingPointDespawnPacket packet) =>
    string.Join(";", packet.Dropped.Select(item => item.Prefab + "/" + item.Mass + "/" + item.Temperature + "/" + item.NetId));

static void CheckPacket<TPacket, TFields>(TPacket packet, string expectedHex, Func<TPacket, TFields> fields)
    where TPacket : IPacket, new()
{
    var expectedBytes = Convert.FromHexString(expectedHex.Replace(" ", ""));
    using var output = new MemoryStream();
    using var writer = new BinaryWriter(output);
    packet.Serialize(writer);
    writer.Flush();
    var actualBytes = output.ToArray();
    if (!actualBytes.AsSpan().SequenceEqual(expectedBytes))
        throw new InvalidOperationException($"Expected {expectedHex}, got {Convert.ToHexString(actualBytes)}.");

    using var input = new MemoryStream(expectedBytes);
    using var reader = new BinaryReader(input);
    var decoded = new TPacket();
    decoded.Deserialize(reader);

    var expectedFields = fields(packet);
    var actualFields = fields(decoded);
    if (!EqualityComparer<TFields>.Default.Equals(expectedFields, actualFields))
        throw new InvalidOperationException($"Expected {expectedFields}, got {actualFields}.");
    if (input.Position != input.Length)
        throw new InvalidOperationException("The decoder left bytes unread.");
}

static void CheckPackage(string folder)
{
    string[] requiredFiles =
    [
        "MoveThisHere.dll",
        "ONI_Together_API.dll",
        "mod.yaml",
        "mod_info.yaml",
        "preview.png",
        "locales/en.po",
        "locales/zh.po",
        "anim/assets/haulingpoint/haulingpoint_0.png",
        "anim/assets/haulingpoint/haulingpoint_anim.bytes",
        "anim/assets/haulingpoint/haulingpoint_build.bytes",
    ];
    foreach (string file in requiredFiles)
    {
        var info = new FileInfo(Path.Combine(folder, file));
        if (!info.Exists || info.Length == 0)
            throw new InvalidOperationException($"Missing or empty package file {info.FullName}.");
    }

    foreach (string dll in Directory.EnumerateFiles(folder, "*.dll", SearchOption.AllDirectories))
    {
        string relativePath = Path.GetRelativePath(folder, dll);
        if (relativePath is not ("MoveThisHere.dll" or "ONI_Together_API.dll"))
            throw new InvalidOperationException($"Unexpected DLL in the mod package: {relativePath}.");
    }
}

// Steam measures a Workshop description in UTF-8 bytes, not characters
// (k_cchPublishedDocumentDescriptionMax = 8000), so the Chinese text hits the cap three
// times as fast as the Latin text. Over the cap the Workshop page only says "there was an
// error saving your title and description", so each pasted file is checked here instead.
static void CheckWorkshopDescriptions(string folder)
{
    const int descriptionLimit = 8000;

    // The package is assembled into dist/MoveThisHere, so workshop/ sits two levels up.
    var descriptionsFolder = new DirectoryInfo(Path.GetFullPath(Path.Combine(folder, "..", "..", "workshop")));
    FileInfo[] descriptions = descriptionsFolder.Exists
        ? descriptionsFolder.GetFiles("desc*.txt")
        : Array.Empty<FileInfo>();
    if (descriptions.Length == 0)
    {
        Console.WriteLine($"SKIP no desc*.txt in {descriptionsFolder.FullName}, install the package next to the repository to check it");
        return;
    }

    foreach (FileInfo description in descriptions)
    {
        string text = File.ReadAllText(description.FullName);
        int bytes = Encoding.UTF8.GetByteCount(text);
        if (bytes > descriptionLimit)
            throw new InvalidOperationException(
                $"{description.Name} is {bytes} bytes; Steam rejects a Workshop description over {descriptionLimit}. Trim at least {bytes - descriptionLimit} bytes.");
        Console.WriteLine($"  {description.Name}: {bytes}/{descriptionLimit} bytes, {descriptionLimit - bytes} spare");
    }
}
