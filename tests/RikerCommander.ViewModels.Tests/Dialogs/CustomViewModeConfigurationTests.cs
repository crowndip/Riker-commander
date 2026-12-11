using System;
using System.IO;
using RikerCommander.ViewModels.Implementations.Dialogs;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public class CustomViewModeConfigurationTests
{
    [Fact]
    public void ParseAcceptsLegacyAndAutomaticModeRows()
    {
        var modes = CustomViewModeConfiguration.Parse(new[]
        {
            "compact|extension,size",
            "source review|date,comment|*/source/*"
        });

        Assert.Equal(2, modes.Count);
        Assert.Empty(modes[0].DirectoryMask);
        Assert.Equal("*/source/*", modes[1].DirectoryMask);
        Assert.Equal(new[] {"date", "comment"}, modes[1].Columns);
    }

    [Fact]
    public void FirstMatchingAutomaticModeWinsAcrossPathSeparators()
    {
        var modes = new[]
        {
            new CustomViewModeDefinition("source", new[] {"extension", "size"}, "*/repos/*/src/*;*/source/*"),
            new CustomViewModeDefinition("fallback", new[] {"date"}, "*")
        };

        var match = CustomViewModeConfiguration.FindAutomaticMode(modes, @"C:\Users\dev\repos\RikerCommander\src\RikerCommander");

        Assert.NotNull(match);
        Assert.Equal("source", match.Name);
    }

    [Fact]
    public void SaveRoundTripsColumnsAndDirectoryMasks()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"rikercommander-view-modes-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "view-modes.txt");
        try
        {
            var expected = new[]
            {
                new CustomViewModeDefinition("images", new[] {"extension", "size", "date"}, "*/Pictures/*")
            };

            CustomViewModeConfiguration.Save(path, expected);
            var actual = CustomViewModeConfiguration.Load(path);

            Assert.Single(actual);
            Assert.Equal(expected[0].Name, actual[0].Name);
            Assert.Equal(expected[0].DirectoryMask, actual[0].DirectoryMask);
            Assert.Equal(expected[0].Columns, actual[0].Columns);
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void ModeWithoutColumnsIsRejected()
    {
        var invalid = new[] {new CustomViewModeDefinition("empty", Array.Empty<string>())};

        Assert.Throws<InvalidDataException>(() => CustomViewModeConfiguration.Validate(invalid));
    }
}
