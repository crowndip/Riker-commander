using System;
using System.IO;
using RikerCommander.Services.Abstractions.Models.MultiRename;
using Xunit;

namespace RikerCommander.Services.Tests;

public sealed class MultiRenamePresetServiceTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "rikercommander-preset-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void SaveAndReloadRoundTripsCompleteRule()
    {
        var path = Path.Combine(_directory, "presets.json");
        var service = new MultiRenamePresetService(path);
        var rule = new MultiRenameRule
        {
            NamePattern = "release_[C]_[N]",
            ExtensionPattern = "[E]",
            SearchFor = "draft",
            ReplaceWith = "final",
            UseRegex = true,
            CaseSensitive = true,
            Case = MultiRenameCase.TitleCase,
            CounterStart = 5,
            CounterStep = 2,
            CounterDigits = 4,
            SortBy = MultiRenameSort.ModifiedDate,
            SortDescending = true
        };

        service.SavePreset("Release files", rule);
        var reloaded = new MultiRenamePresetService(path);

        Assert.True(reloaded.TryGetPreset("release files", out var saved));
        Assert.Equal(rule.NamePattern, saved.NamePattern);
        Assert.Equal(rule.ExtensionPattern, saved.ExtensionPattern);
        Assert.Equal(rule.SearchFor, saved.SearchFor);
        Assert.Equal(rule.ReplaceWith, saved.ReplaceWith);
        Assert.Equal(rule.UseRegex, saved.UseRegex);
        Assert.Equal(rule.CaseSensitive, saved.CaseSensitive);
        Assert.Equal(rule.Case, saved.Case);
        Assert.Equal(rule.CounterStart, saved.CounterStart);
        Assert.Equal(rule.CounterStep, saved.CounterStep);
        Assert.Equal(rule.CounterDigits, saved.CounterDigits);
        Assert.Equal(rule.SortBy, saved.SortBy);
        Assert.Equal(rule.SortDescending, saved.SortDescending);
    }

    [Fact]
    public void SavingSameNameReplacesPresetAndDeletePersists()
    {
        var path = Path.Combine(_directory, "presets.json");
        var service = new MultiRenamePresetService(path);
        service.SavePreset("Photos", new MultiRenameRule {NamePattern = "old_[N]"});
        service.SavePreset("photos", new MultiRenameRule {NamePattern = "new_[N]"});

        Assert.Single(service.GetPresets());
        Assert.True(service.TryGetPreset("PHOTOS", out var rule));
        Assert.Equal("new_[N]", rule.NamePattern);
        Assert.True(service.DeletePreset("photos"));
        Assert.Empty(new MultiRenamePresetService(path).GetPresets());
    }

    [Fact]
    public void InvalidPresetNameIsRejectedWithoutCreatingAFile()
    {
        var path = Path.Combine(_directory, "presets.json");
        var service = new MultiRenamePresetService(path);

        Assert.Throws<ArgumentException>(() =>
            service.SavePreset("../unsafe", new MultiRenameRule()));
        Assert.False(File.Exists(path));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }
}