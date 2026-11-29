using System.Text;
using System.Text.Json;
using Unarchived.Core.Storage;

// Decrypts gallery.dat to readable JSON and encrypts it back, so the manual checklist step
// "set an exhibit's saved theme to a name that doesn't exist (edit the save file)" can be done.
// Close Unarchived first: the app rewrites gallery.dat on every change.

const string Usage = """
    Usage:
      unarchived-savefile decrypt [gallery.dat] [gallery.json]
      unarchived-savefile encrypt [gallery.json] [gallery.dat]

    Defaults to %LOCALAPPDATA%\Unarchived (or UNARCHIVED_DATA_DIR when set).
    Only the Windows account that created gallery.dat can decrypt it.
    """;

string root = Environment.GetEnvironmentVariable("UNARCHIVED_DATA_DIR") is { Length: > 0 } custom
    ? new AppPaths(custom).Root
    : AppPaths.Default.Root;
string datPath = Path.Combine(root, "gallery.dat");
string jsonPath = Path.Combine(root, "gallery.json");

if (args.Length == 0 || args[0] is not ("decrypt" or "encrypt"))
{
    Console.WriteLine(Usage);
    return 1;
}

try
{
    if (args[0] == "decrypt")
    {
        string from = args.Length > 1 ? args[1] : datPath;
        string to = args.Length > 2 ? args[2] : jsonPath;
        byte[] plain = DpapiProtector.Instance.Unprotect(File.ReadAllBytes(from));
        using var doc = JsonDocument.Parse(plain);
        File.WriteAllText(to, JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        Console.WriteLine($"Decrypted {from}\n       to {to}");
    }
    else
    {
        string from = args.Length > 1 ? args[1] : jsonPath;
        string to = args.Length > 2 ? args[2] : datPath;
        byte[] json = File.ReadAllBytes(from);
        // Notepad may add a UTF-8 byte-order mark; the app expects plain JSON.
        if (json.AsSpan().StartsWith(Encoding.UTF8.Preamble))
            json = json[Encoding.UTF8.Preamble.Length..];
        using (JsonDocument.Parse(json))
        {
            // Only checks that it is JSON; the app itself decides whether the content is valid.
        }
        AtomicFile.WriteAllBytes(to, DpapiProtector.Instance.Protect(json));
        Console.WriteLine($"Encrypted {from}\n       to {to}");
    }
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Failed: {ex.Message}");
    return 2;
}
