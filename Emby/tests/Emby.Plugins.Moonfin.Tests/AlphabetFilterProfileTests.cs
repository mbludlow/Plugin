using System.Text.Json;
using System.Xml.Serialization;
using Emby.Plugins.Moonfin.Models;
using Emby.Plugins.Moonfin.Services;
using Xunit;

namespace Emby.Plugins.Moonfin.Tests;

/// <summary>
/// The alphabetical jump bar default travels in the synced profile and admin defaults,
/// and each device profile can override the global choice.
/// </summary>
public sealed class AlphabetFilterProfileTests : IDisposable
{
    private readonly string _dataPath;
    private readonly MoonfinSettingsService _service;

    public AlphabetFilterProfileTests()
    {
        _dataPath = Path.Combine(Path.GetTempPath(), "moonfin-alphabet-filter-tests-" + Guid.NewGuid().ToString("N"));
        _service = new MoonfinSettingsService(AdminDefaultsMergeTests.NoOpLogger.Create(), _dataPath);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dataPath))
        {
            Directory.Delete(_dataPath, recursive: true);
        }
    }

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

        var stored = await _service.GetUserSettingsAsync(userId);
        Assert.True(stored!.GetProfile("global")!.ShowAlphabeticalFilters);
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
