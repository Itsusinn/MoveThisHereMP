using MoveThisHere.Multiplayer;
using ONI_Together.Networking.Packets.Architecture;

var modFolder = args.Single();
Run("Mod package", () => CheckPackage(modFolder));

// Fixed payloads check compatibility even if the writer and reader change together.
Run("State packet with a Unicode name", () => CheckPacket(
    new HaulingPointStatePacket
    {
        Cell = 0x01020304, Key = "点#2", Capacity = 3.5f,
        SelfDestruct = true, Spill = false, AllowBottle = false, Sender = 0x1122334455667788,
    },
    "04 03 02 01 05 E7 82 B9 23 32 00 00 60 40 01 00 00 88 77 66 55 44 33 22 11",
    packet => (packet.Cell, packet.Key, packet.Capacity, packet.SelfDestruct, packet.Spill, packet.AllowBottle, packet.Sender)));

Run("State packet with an unnamed point and zero capacity", () => CheckPacket(
    new HaulingPointStatePacket { Cell = 1, Key = null, Spill = true },
    "01 00 00 00 00 00 00 00 00 00 01 00 00 00 00 00 00 00 00 00",
    packet => (packet.Cell, packet.Key ?? "", packet.Capacity, packet.SelfDestruct, packet.Spill, packet.AllowBottle, packet.Sender)));

Run("State packet with bottle delivery enabled", () => CheckPacket(
    new HaulingPointStatePacket { Capacity = 20000f, AllowBottle = true },
    "00 00 00 00 00 00 40 9C 46 00 00 01 00 00 00 00 00 00 00 00",
    packet => (packet.Cell, packet.Key, packet.Capacity, packet.SelfDestruct, packet.Spill, packet.AllowBottle, packet.Sender)));

Run("Despawn request", () => CheckPacket(
    new HaulingPointDespawnPacket { Cell = 2, Key = "#2", Sender = 0x1020304050607080, Request = true },
    "02 00 00 00 02 23 32 80 70 60 50 40 30 20 10 01",
    packet => (packet.Cell, packet.Key, packet.Sender, packet.Request)));

Run("Despawn broadcast with an unnamed point", () => CheckPacket(
    new HaulingPointDespawnPacket { Cell = 3, Key = null, Sender = 1 },
    "03 00 00 00 00 01 00 00 00 00 00 00 00 00",
    packet => (packet.Cell, packet.Key ?? "", packet.Sender, packet.Request)));

Run("Rename request carries both names", () => CheckPacket(
    new HaulingPointRenamePacket { Cell = 6, Key = "#2", Name = "Box", Request = true },
    "06 00 00 00 02 23 32 03 42 6F 78 01",
    packet => (packet.Cell, packet.Key, packet.Name, packet.Request)));

static void Run(string name, Action test)
{
    Console.WriteLine($"Checking {name}");
    test();
    Console.WriteLine($"PASS {name}");
}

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
