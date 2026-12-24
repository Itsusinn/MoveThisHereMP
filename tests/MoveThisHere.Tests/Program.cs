using MoveThisHere.Multiplayer;
using ONI_Together.Networking.Packets.Architecture;
using System.Text;

var modFolder = args.Single();
Run("Mod package", () => CheckPackage(modFolder));
Run("Workshop descriptions", () => CheckWorkshopDescriptions(modFolder));

// Fixed payloads check compatibility even if the writer and reader change together.
Run("State packet with a Unicode name", () => CheckPacket(
    new HaulingPointStatePacket
    {
        Cell = 0x01020304, Key = "点#2", Capacity = 3.5f,
        SelfDestruct = true, Spill = false, AllowBottle = false, Sender = 0x1122334455667788,
        Fields = SettingsFields.Capacity | SettingsFields.SelfDestruct,
    },
    "04 03 02 01 05 E7 82 B9 23 32 00 00 60 40 01 00 00 88 77 66 55 44 33 22 11 03",
    packet => (packet.Cell, packet.Key, packet.Capacity, packet.SelfDestruct, packet.Spill, packet.AllowBottle, packet.Sender, packet.Fields)));

Run("State proposal with only the capacity edited", () => CheckPacket(
    new HaulingPointStatePacket { Capacity = 100f, Fields = SettingsFields.Capacity },
    "00 00 00 00 00 00 00 C8 42 00 00 00 00 00 00 00 00 00 00 00 01",
    packet => (packet.Capacity, packet.Fields)));

Run("State packet with an unnamed point and zero capacity", () => CheckPacket(
    new HaulingPointStatePacket { Cell = 1, Key = null, Spill = true, Fields = SettingsFields.Spill },
    "01 00 00 00 00 00 00 00 00 00 01 00 00 00 00 00 00 00 00 00 04",
    packet => (packet.Cell, packet.Key ?? "", packet.Capacity, packet.SelfDestruct, packet.Spill, packet.AllowBottle, packet.Sender, packet.Fields)));

Run("State packet with bottle delivery enabled", () => CheckPacket(
    new HaulingPointStatePacket { Capacity = 20000f, AllowBottle = true, Fields = SettingsFields.All },
    "00 00 00 00 00 00 40 9C 46 00 00 01 00 00 00 00 00 00 00 00 0F",
    packet => (packet.Cell, packet.Key, packet.Capacity, packet.SelfDestruct, packet.Spill, packet.AllowBottle, packet.Sender, packet.Fields)));

Run("Spawn broadcast carries the host name and initial settings", () => CheckPacket(
    new HaulingPointSpawnPacket { Cell = 7, Key = "A", Capacity = 123.5f, SelfDestruct = true, Spill = false, AllowBottle = true },
    "07 00 00 00 01 41 00 00 F7 42 01 00 01",
    packet => (packet.Cell, packet.Key, packet.Capacity, packet.SelfDestruct, packet.Spill, packet.AllowBottle)));

Run("Despawn request", () => CheckPacket(
    new HaulingPointDespawnPacket { Cell = 2, Key = "#2", Sender = 0x1020304050607080, Request = true },
    "02 00 00 00 02 23 32 80 70 60 50 40 30 20 10 01 00 00 00 00",
    packet => (packet.Cell, packet.Key, packet.Sender, packet.Request, packet.Dropped.Count)));

Run("Despawn broadcast with an unnamed point", () => CheckPacket(
    new HaulingPointDespawnPacket { Cell = 3, Key = null, Sender = 1 },
    "03 00 00 00 00 01 00 00 00 00 00 00 00 00 00 00 00 00",
    packet => (packet.Cell, packet.Key ?? "", packet.Sender, packet.Request, packet.Dropped.Count)));

Run("Despawn broadcast carries the host's drops", () => CheckPacket(
    new HaulingPointDespawnPacket
    {
        Cell = 4, Key = "A", Sender = 1,
        Dropped = { new HaulingPointStoragePacket.Item { Prefab = "SandStone", Mass = 2.5f, Temperature = 300f, NetId = 9 } },
    },
    "04 00 00 00 01 41 01 00 00 00 00 00 00 00 00 01 00 00 00 09 53 61 6E 64 53 74 6F 6E 65 00 00 20 40 00 00 96 43 09 00 00 00",
    packet => (packet.Cell, packet.Key ?? "", packet.Sender, packet.Request, DescribeDropped(packet))));

Run("Rename request carries both names", () => CheckPacket(
    new HaulingPointRenamePacket { Cell = 6, Key = "#2", Name = "Box", Request = true },
    "06 00 00 00 02 23 32 03 42 6F 78 01",
    packet => (packet.Cell, packet.Key, packet.Name, packet.Request)));

Run("Filter query is distinct from a clear request", () => CheckPacket(
    new HaulingPointFilterPacket { Cell = 7, Key = "A", Request = true },
    "07 00 00 00 01 41 01 FF FF FF FF",
    packet => (packet.Cell, packet.Key, packet.Request, packet.Tags?.Count)));

Run("Filter clear request", () => CheckPacket(
    new HaulingPointFilterPacket { Cell = 7, Key = "A", Request = true, Tags = [] },
    "07 00 00 00 01 41 01 00 00 00 00",
    packet => (packet.Cell, packet.Key, packet.Request, packet.Tags?.Count)));

Run("Filter broadcast with two materials", () => CheckPacket(
    new HaulingPointFilterPacket { Cell = 7, Key = "点", Tags = ["SandStone", "Water"] },
    "07 00 00 00 03 E7 82 B9 00 02 00 00 00 09 53 61 6E 64 53 74 6F 6E 65 05 57 61 74 65 72",
    packet => (packet.Cell, packet.Key, packet.Request, string.Join(",", packet.Tags))));

Run("Storage broadcast carries prefab, mass, temperature and NetId", () => CheckPacket(
    new HaulingPointStoragePacket
    {
        Cell = 7, Key = "A", Sender = 5,
        Items = { new HaulingPointStoragePacket.Item { Prefab = "SandStone", Mass = 2.5f, Temperature = 300f, NetId = 9 } },
    },
    "07 00 00 00 01 41 00 05 00 00 00 00 00 00 00 01 00 00 00 09 53 61 6E 64 53 74 6F 6E 65 00 00 20 40 00 00 96 43 09 00 00 00",
    packet => (packet.Cell, packet.Key ?? "", packet.Request, packet.Sender, DescribeItems(packet))));

Run("Storage request has no items", () => CheckPacket(
    new HaulingPointStoragePacket { Cell = 2, Key = null, Request = true },
    "02 00 00 00 00 01 00 00 00 00 00 00 00 00 00 00 00 00",
    packet => (packet.Cell, packet.Key ?? "", packet.Request, packet.Sender, DescribeItems(packet))));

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
