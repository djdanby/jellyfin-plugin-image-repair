using System.Diagnostics;

// "Plugin erstellen.exe" - liegt im Plugin-Projektordner. Doppelklick baut das Plugin
// und öffnet den fertigen Ordner, der nur noch nach Jellyfin kopiert werden muss.

Console.Title = "Image Repair - Plugin erstellen";
var projectDir = AppContext.BaseDirectory.TrimEnd('\\');
var packScript = Path.Combine(projectDir, "build", "pack.ps1");

Console.WriteLine("==============================================");
Console.WriteLine("  Image Repair - Jellyfin Plugin wird erstellt");
Console.WriteLine("==============================================");
Console.WriteLine();

if (!File.Exists(packScript))
{
    Fail($"build\\pack.ps1 nicht gefunden.\nDie Datei 'Plugin erstellen.exe' muss im Ordner Jellyfin.Plugin.ImageRepair liegen.\n(Aktueller Ort: {projectDir})");
    return 1;
}

var psi = new ProcessStartInfo("powershell.exe",
    $"-NoProfile -ExecutionPolicy Bypass -File \"{packScript}\"")
{
    WorkingDirectory = projectDir,
    UseShellExecute = false
};

Console.WriteLine("Baue das Plugin ... (das dauert beim ersten Mal ca. 1 Minute)");
Console.WriteLine();
using (var p = Process.Start(psi)!)
{
    p.WaitForExit();
    if (p.ExitCode != 0)
    {
        Fail("Das Erstellen ist fehlgeschlagen. Bitte die Meldungen oben an Claude schicken.");
        return 1;
    }
}

var outDir = Directory.GetDirectories(Path.Combine(projectDir, "dist"), "Image Repair_*")
    .OrderByDescending(Directory.GetLastWriteTime)
    .FirstOrDefault();

Console.WriteLine();
Console.ForegroundColor = ConsoleColor.Green;
Console.WriteLine("FERTIG! Das Plugin wurde erstellt.");
Console.ResetColor();
Console.WriteLine();
Console.WriteLine("So installierst du es:");
Console.WriteLine("  1. Jellyfin-Server stoppen.");
Console.WriteLine($"  2. Den Ordner \"{Path.GetFileName(outDir)}\" (wird gleich geöffnet)");
Console.WriteLine("     komplett in den 'plugins'-Ordner von Jellyfin kopieren:");
Console.WriteLine("       Windows: C:\\ProgramData\\Jellyfin\\Server\\plugins");
Console.WriteLine("       Docker:  /config/plugins");
Console.WriteLine("  3. Jellyfin starten -> Dashboard -> Plugins -> Image Repair.");
Console.WriteLine();

// Läuft Jellyfin auf diesem PC? Den zuletzt benutzten Datenordner finden (neuestes Log) und Kopieren anbieten.
var localPlugins = FindActiveJellyfinPlugins();
if (outDir is not null && localPlugins is not null)
{
    Console.Write($"Jellyfin wurde auf diesem PC gefunden. Plugin direkt nach\n  {localPlugins}\nkopieren? (Jellyfin vorher stoppen!)  [j/n]: ");
    var answer = Console.ReadLine()?.Trim().ToLowerInvariant();
    if (answer is "j" or "ja" or "y")
    {
        try
        {
            var target = Path.Combine(localPlugins, Path.GetFileName(outDir));
            Directory.CreateDirectory(target);
            foreach (var file in Directory.GetFiles(outDir))
            {
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite: true);
            }

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("Kopiert. Jetzt Jellyfin wieder starten.");
            Console.ResetColor();
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Kopieren fehlgeschlagen: " + ex.Message);
            Console.WriteLine("(Läuft Jellyfin noch? Oder 'Plugin erstellen.exe' per Rechtsklick 'Als Administrator ausführen'.)");
            Console.ResetColor();
        }
    }
}

if (outDir is not null && !Console.IsInputRedirected)
{
    Process.Start("explorer.exe", $"\"{Path.Combine(projectDir, "dist")}\"");
}

Console.WriteLine();
Console.WriteLine("Taste drücken zum Schließen ...");
if (!Console.IsInputRedirected) { Console.ReadKey(true); }
return 0;

static string? FindActiveJellyfinPlugins()
{
    var candidates = new List<string>
    {
        @"C:\Jellyfin\Server\Data",
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "jellyfin"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Jellyfin", "Server")
    };

    // Datenordner neben einer laufenden jellyfin.exe (z.B. <Installordner>\Data).
    foreach (var proc in Process.GetProcessesByName("jellyfin"))
    {
        try
        {
            var dir = Path.GetDirectoryName(proc.MainModule?.FileName);
            if (dir is not null)
            {
                candidates.Insert(0, Path.Combine(dir, "Data"));
            }
        }
        catch (Exception)
        {
            // Kein Zugriff auf den Prozess - ignorieren.
        }
    }

    return candidates
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Where(d => Directory.Exists(Path.Combine(d, "plugins")) && Directory.Exists(Path.Combine(d, "log")))
        .Select(d => new
        {
            Plugins = Path.Combine(d, "plugins"),
            LastLog = Directory.GetFiles(Path.Combine(d, "log"), "*.log").Select(File.GetLastWriteTime).DefaultIfEmpty(DateTime.MinValue).Max()
        })
        .OrderByDescending(x => x.LastLog)
        .FirstOrDefault()?.Plugins;
}

static void Fail(string message)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine(message);
    Console.ResetColor();
    Console.WriteLine();
    Console.WriteLine("Taste drücken zum Schließen ...");
    if (!Console.IsInputRedirected) { Console.ReadKey(true); }
}
