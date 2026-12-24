using System.Text.Json;
using System.Xml.Serialization;
using Moonfin.Server.Models;
using Moonfin.Server.Services;
using Xunit;

namespace Moonfin.Server.Tests;

/// <summary>
/// The alphabetical jump bar default travels in the synced profile and admin defaults,
/// and each device profile can override the global choice.
/// </summary>
public sealed class AlphabetFilterProfileTests : IDisposable
{
    private static readonly JsonSerializerOptions CamelCase =
        new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly string _dataPath;
    private readonly MoonfinSettingsService _service;

    public AlphabetFilterProfileTests()
    {
        _dataPath = Path.Combine(Path.GetTempPath(), "moonfin-alphabet-filter-tests-" + Guid.NewGuid().ToString("N"));
        _service = new MoonfinSettingsService(new NoOpLogger<MoonfinSettingsService>(), _dataPath);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dataPath))
        {
            Directory.Delete(_dataPath, recursive: true);
        }
    }

    private MoonfinUserSettings Read(Guid userId) =>
        JsonSerializer.Deserialize<MoonfinUserSettings>(
            File.ReadAllText(Path.Combine(_dataPath, userId + ".json")),
            CamelCase)!;

    [Fact]
    public void TheFieldUsesTheClientsWireName()
    {
        var json = JsonSerializer.Serialize(new MoonfinSettingsProfile { ShowAlphabeticalFilters = true });

        Assert.Contains("\"showAlphabeticalFilters\":true", json);
        Assert.True(JsonSerializer.Deserialize<MoonfinSettingsProfile>(json)!.ShowAlphabeticalFilters);
    }

    [Fact]
    public async Task APushWithoutTheFieldKeepsWhatWasStored()
    {
        var userId = Guid.NewGuid();
        await _service.SaveProfileAsync(
            userId,
            "global",
            new MoonfinSettingsProfile { ShowAlphabeticalFilters = true },
            "new-client",
            notifySettingsChanged: false);

        // An older client that does not sync showAlphabeticalFilters must not clear it.
        await _service.SaveProfileAsync(
            userId,
            "global",
            new MoonfinSettingsProfile { LibraryCardTitles = false },
            "old-client",
            notifySettingsChanged: false);

        Assert.True(Read(userId).GetProfile("global")!.ShowAlphabeticalFilters);
    }

    [Fact]
    public void AdminDefaultsSurviveXmlRoundTripAndResolveForUsers()
    {
        var config = new PluginConfiguration
        {
            DefaultUserSettings = new MoonfinSettingsProfile { ShowAlphabeticalFilters = true },
            DefaultDeviceSettings = new MoonfinDeviceDefaults
            {
                Mobile = new MoonfinSettingsProfile { ShowAlphabeticalFilters = false },
            },
        };

        var serializer = new XmlSerializer(typeof(PluginConfiguration));
        using var stream = new MemoryStream();
        serializer.Serialize(stream, config);
        stream.Position = 0;
        var roundTripped = (PluginConfiguration)serializer.Deserialize(stream)!;

        Assert.True(_service.ResolveProfile(new MoonfinUserSettings(), "tv", roundTripped).ShowAlphabeticalFilters);
        Assert.True(_service.ResolveProfile(new MoonfinUserSettings(), "global", roundTripped).ShowAlphabeticalFilters);
        Assert.False(_service.ResolveProfile(new MoonfinUserSettings(), "mobile", roundTripped).ShowAlphabeticalFilters);
    }
}
