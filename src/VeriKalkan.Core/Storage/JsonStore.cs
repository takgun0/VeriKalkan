using System.Text.Json;
using System.Text.Json.Serialization;

namespace VeriKalkan.Core.Storage;

/// <summary>
/// %AppData%\VeriKalkan altındaki JSON dosyalarını okur ve yazar.
/// Yazma işlemi önce geçici dosyaya yapılır, sonra yerine taşınır;
/// böylece elektrik kesilse bile yarım yazılmış dosya kalmaz.
/// </summary>
public sealed class JsonStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly object _gate = new();

    public JsonStore(string directory)
    {
        Directory = directory;
        System.IO.Directory.CreateDirectory(directory);
    }

    public string Directory { get; }

    public static string DefaultDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VeriKalkan");

    public string PathOf(string name) => Path.Combine(Directory, name + ".json");

    public T Load<T>(string name) where T : class, new() => TryLoad<T>(name) ?? new T();

    public T? TryLoad<T>(string name) where T : class
    {
        var path = PathOf(name);
        lock (_gate)
        {
            if (!File.Exists(path))
                return null;
            try
            {
                using var stream = File.OpenRead(path);
                return JsonSerializer.Deserialize<T>(stream, Options);
            }
            catch (Exception ex) when (ex is JsonException or IOException)
            {
                // Bozuk dosyayı kenara al ki kullanıcı verisi tamamen kaybolmasın.
                TryBackupCorrupt(path);
                return null;
            }
        }
    }

    public void Save<T>(string name, T value)
    {
        var path = PathOf(name);
        var temp = path + ".tmp";
        lock (_gate)
        {
            using (var stream = File.Create(temp))
            {
                JsonSerializer.Serialize(stream, value, Options);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, path, overwrite: true);
        }
    }

    public void Delete(string name)
    {
        lock (_gate)
        {
            var path = PathOf(name);
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    private static void TryBackupCorrupt(string path)
    {
        try
        {
            File.Copy(path, path + $".bozuk-{DateTime.Now:yyyyMMdd-HHmmss}", overwrite: true);
        }
        catch (IOException)
        {
        }
    }
}
