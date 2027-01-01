using System.Text.Json;
using System.Text.Json.Serialization;

namespace Meridian.Services;

/// <summary>How often each app has been opened from Meridian, in a small file of its own. It never leaves this computer,
/// and agents are not told of it.</summary>
public sealed class FrequentApps
{
    private readonly string _file;
    private readonly bool _keeps;
    private readonly Dictionary<string, int> _counts;

    public FrequentApps(string folder, bool keeps)
    {
        _file = Path.Combine(folder, "frequent.json");
        _keeps = keeps;
        try
        {
            _counts = JsonSerializer.Deserialize(File.ReadAllText(_file), FrequentJson.Default.DictionaryStringInt32) ?? [];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            _counts = [];
        }
    }

    public void Count(string id)
    {
        _counts[id] = _counts.GetValueOrDefault(id) + 1;
        Save();
    }

    public void Forget(string id)
    {
        if (_counts.Remove(id))
        {
            Save();
        }
    }

    /// <summary>The ids opened, the most often first.</summary>
    public IEnumerable<string> Most => _counts.OrderByDescending(c => c.Value).ThenBy(c => c.Key, StringComparer.Ordinal).Select(c => c.Key);

    private void Save()
    {
        if (!_keeps)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, JsonSerializer.Serialize(_counts, FrequentJson.Default.DictionaryStringInt32));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Only a convenience: the menu shows other apps in its place.
        }
    }
}

[JsonSerializable(typeof(Dictionary<string, int>))]
internal sealed partial class FrequentJson : JsonSerializerContext;
