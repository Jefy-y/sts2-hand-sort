using System.Diagnostics;
using System.IO.Compression;

// dotnet run supplies GameDir and sets the working directory to tests/Integration.
var temp = Directory.CreateTempSubdirectory("sts2-check-");
try
{
    if (args is not [var gameDir])
        throw new ArgumentException("Pass the path to the game's data_sts2_* folder.");
    var libraries = new DirectoryInfo(gameDir);
    if (!libraries.Exists || libraries.Parent == null || !libraries.Name.StartsWith("data_sts2_", StringComparison.Ordinal))
        throw new InvalidOperationException("Set GameDir to the native game's data_sts2_* folder.");
    var root = libraries.Parent.FullName;
    var engine = OperatingSystem.IsMacOS() ? Path.Combine(root, "..", "MacOS", "Slay the Spire 2")
        : Path.Combine(root, OperatingSystem.IsWindows() ? "SlayTheSpire2.exe" : "SlayTheSpire2");
    if (!File.Exists(engine))
        throw new FileNotFoundException($"Game executable not found at {engine}. Check GameDir.");

    // Godot locates the assembly by project name and the installed platform suffix.
    string data = Local(libraries.Name.Replace("data_sts2_", "data_HandSortCheck_"));
    Directory.CreateDirectory(data);
    string executable = Local(OperatingSystem.IsWindows() ? "Check.exe" : "Check");
    File.Copy(engine, executable);
    foreach (var file in libraries.EnumerateFiles())
    {
        if (file.Extension is not (".dll" or ".dylib" or ".so")
            || file.Name.Contains("steam_api", StringComparison.OrdinalIgnoreCase)
            || file.Name is "HandSortCheck.dll" or "HandSort.dll") continue;
        File.Copy(file.FullName, Path.Combine(data, file.Name));
    }
    foreach (string suffix in new[] { "runtimeconfig.json", "deps.json" })
        File.Copy(Path.Combine(libraries.FullName, $"sts2.{suffix}"), Path.Combine(data, $"HandSortCheck.{suffix}"));
    File.Copy(Path.Combine(AppContext.BaseDirectory, "HandSortCheck.dll"), Path.Combine(data, "HandSortCheck.dll"));
    var mod = Directory.CreateDirectory(Local("mods/HandSort"));
    foreach (string file in new[] { "HandSort.dll", "HandSort.json" })
        File.Copy(Path.Combine(AppContext.BaseDirectory, file), Path.Combine(mod.FullName, file));
    File.Copy(Path.Combine(root, "release_info.json"), Local("release_info.json"));

    // Start in an empty scene, then mount the local pack to exercise the combat HUD.
    using (var pack = ZipFile.Open(Local("empty.zip"), ZipArchiveMode.Create))
    {
        pack.CreateEntryFromFile("scene/project.godot", "project.godot");
        pack.CreateEntryFromFile("scene/empty.tscn", "empty.tscn");
        using var cache = new StreamWriter(pack.CreateEntry(".godot/global_script_class_cache.cfg").Open());
        cache.WriteLine("list=Array[Dictionary]([])");
    }

    var gamePack = Directory.EnumerateFiles(root, "*.pck")
        .Single(path => Path.GetFileNameWithoutExtension(path).Replace(" ", "")
            .ToLowerInvariant() is "slaythespire2" or "sts2");
    await RunEngine(executable, gamePack, restart: false);
    await RunEngine(executable, gamePack, restart: true);
    return 0;
}
catch (Exception e)
{
    Console.Error.WriteLine($"Mod check failed. {e.Message}");
    return 1;
}
finally
{
    temp.Delete(recursive: true);
}

string Local(string name) => Path.Combine(temp.FullName, name);

async Task RunEngine(string executable, string gamePack, bool restart)
{
    string logPath = Local(restart ? "restart.log" : "engine.log");
    var start = new ProcessStartInfo(executable)
    {
        WorkingDirectory = temp.FullName,
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        ArgumentList =
        {
            "--headless", "--main-pack", Local("empty.zip"), "--log-file", logPath,
            "--fixed-fps", "60", "--disable-crash-handler"
        }
    };
    foreach (string key in new[] { "SteamAppId", "SteamGameId", "SteamOverlayGameId" })
        start.Environment.Remove(key);
    start.Environment["HAND_SORT_PACK"] = gamePack;
    start.Environment["HAND_SORT_RESTART"] = restart ? "1" : "0";
    var home = Directory.CreateDirectory(Local("home"));
    foreach (string key in new[] { "HOME", "CFFIXED_USER_HOME", "USERPROFILE", "APPDATA", "LOCALAPPDATA",
        "XDG_DATA_HOME", "XDG_CONFIG_HOME", "XDG_CACHE_HOME" })
        start.Environment[key] = home.FullName;

    using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start the game engine.");
    var output = process.StandardOutput.ReadToEndAsync();
    var errors = process.StandardError.ReadToEndAsync();
    if (!process.WaitForExit(90_000))
    {
        process.Kill();
        await process.WaitForExitAsync();
        throw new TimeoutException("The game engine did not finish in 90 seconds.");
    }

    // On Windows the engine may write Godot messages only to its log.
    const string marker = "MOD CHECK PASS ";
    string log = await output;
    if (!log.Contains(marker) && File.Exists(logPath))
        log += "\n" + File.ReadAllText(logPath);
    var lines = (log + "\n" + await errors).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
    if (System.Environment.GetEnvironmentVariable("HAND_SORT_VERBOSE") == "1")
        Console.WriteLine(string.Join(Environment.NewLine, lines));
    var result = lines.FirstOrDefault(line => line.StartsWith(marker, StringComparison.Ordinal));
    if (process.ExitCode != 0 || result == null || lines.Any(line => line.Contains("Exception:", StringComparison.Ordinal)))
        throw new InvalidOperationException(string.Join(Environment.NewLine, lines.TakeLast(55)));
    Console.WriteLine(restart ? $"{result} Saved state restored on restart." : result);
}
