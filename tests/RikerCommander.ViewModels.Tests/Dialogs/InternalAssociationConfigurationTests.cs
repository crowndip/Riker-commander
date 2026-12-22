using System;
using System.IO;
using System.Linq;
using RikerCommander.ViewModels.Implementations.Dialogs;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public class InternalAssociationConfigurationTests
{
    [Fact]
    public void ParsePreservesRuleOrderAndIgnoresCommentsAndMalformedRows()
    {
        var rules = InternalAssociationConfiguration.Parse(new[]
        {
            "# comment",
            "*.log | notepad.exe",
            "malformed",
            "*.png|/usr/bin/viewer|--open;{file}"
        });

        Assert.Collection(rules,
            rule =>
            {
                Assert.Equal("*.log", rule.Pattern);
                Assert.Equal("notepad.exe", rule.Executable);
            },
            rule =>
            {
                Assert.Equal("*.png", rule.Pattern);
                Assert.Equal("--open;{file}", rule.Arguments);
            });
    }

    [Fact]
    public void SaveIsAtomicAndRoundTripsRules()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"rikercommander-associations-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "internal-associations.txt");
        try
        {
            var expected = new[]
            {
                new InternalAssociationRule("*.txt", "editor.exe", "--edit;{file}"),
                new InternalAssociationRule("README*", "/usr/bin/less")
            };

            InternalAssociationConfiguration.Save(path, expected);
            var actual = InternalAssociationConfiguration.Load(path);

            Assert.Equal(expected, actual);
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void BuildArgumentsExpandsFileMacrosAsSeparateArguments()
    {
        var rule = new InternalAssociationRule("*.txt", "editor.exe", "--open;{file};{name};{directory}");
        var path = Path.Combine("some folder", "notes.txt");

        var arguments = InternalAssociationConfiguration.BuildArguments(rule, path);

        Assert.Equal(new[] {"--open", path, "notes.txt", "some folder"}, arguments);
    }

    [Fact]
    public void BuildArgumentsExpandsTotalCommanderNameAndPathMacros()
    {
        var path = Path.Combine("some folder", "notes.txt");
        var rule = new InternalAssociationRule("*.txt", "editor.exe", "%P;%N;%E;%B;%L");

        var arguments = InternalAssociationConfiguration.BuildArguments(rule, path);

        Assert.Equal(new[]
        {
            Path.GetDirectoryName(path) + Path.DirectorySeparatorChar, "notes.txt", "txt", "notes", path
        }, arguments);
    }

    [Fact]
    public void BuildArgumentsExpandsExplicitFilesMacroToSeparateArguments()
    {
        var rule = new InternalAssociationRule("*.txt", "editor.exe", "--open;{file};{files}");
        var focusedPath = Path.Combine("second folder", "two.txt");
        var selectedPaths = new[]
        {
            Path.Combine("first folder", "one.txt"),
            focusedPath
        };

        var arguments = InternalAssociationConfiguration.BuildArguments(
            rule, focusedPath, selectedPaths);

        Assert.Equal(new[] {"--open", focusedPath, selectedPaths[0], selectedPaths[1]}, arguments);
    }

    [Fact]
    public void BuildArgumentSetsStartsOneProcessPerSelectedFileForPercentOne()
    {
        var focusedPath = Path.Combine("second folder", "two.txt");
        var selectedPaths = new[]
        {
            Path.Combine("first folder", "one.txt"),
            focusedPath
        };
        var rule = new InternalAssociationRule("*.txt", "editor.exe", "--open;%1");

        var argumentSets = InternalAssociationConfiguration.BuildArgumentSets(rule, focusedPath, selectedPaths);

        Assert.Equal(2, argumentSets.Count);
        Assert.Equal(new[] {"--open", selectedPaths[0]}, argumentSets[0]);
        Assert.Equal(new[] {"--open", selectedPaths[1]}, argumentSets[1]);
    }

    [Fact]
    public void BuildArgumentSetsPassesAllSelectedFilesToOneProcessForPercentTwo()
    {
        var focusedPath = Path.Combine("second folder", "two.txt");
        var selectedPaths = new[]
        {
            Path.Combine("first folder", "one.txt"),
            focusedPath
        };
        var rule = new InternalAssociationRule("*.txt", "editor.exe", "--open;%2");

        var argumentSets = InternalAssociationConfiguration.BuildArgumentSets(rule, focusedPath, selectedPaths);

        Assert.Collection(argumentSets, arguments =>
            Assert.Equal(new[] {"--open", selectedPaths[0], selectedPaths[1]}, arguments));
    }

    [Fact]
    public void PercentTenIsNotMistakenForPercentOne()
    {
        var path = Path.Combine("some folder", "notes.txt");
        var rule = new InternalAssociationRule("*.txt", "editor.exe", "%10");

        var argumentSets = InternalAssociationConfiguration.BuildArgumentSets(rule, path, new[] {path});

        Assert.Collection(argumentSets, arguments => Assert.Equal(new[] {"%10"}, arguments));
    }

    [Fact]
    public void PercentOneAndPercentTwoCannotBeCombined()
    {
        var path = Path.Combine("some folder", "notes.txt");
        var rule = new InternalAssociationRule("*.txt", "editor.exe", "%1;%2");

        Assert.Throws<InvalidDataException>(() =>
            InternalAssociationConfiguration.BuildArgumentSets(rule, path, new[] {path}));
    }

    [Fact]
    public void CommanderPathMacrosExpandInCommandsAndArguments()
    {
        var rule = new InternalAssociationRule("*.txt", "%commander_path%\\editor.exe",
            "--root;%commander_path%;%commander_drive%;{file}");
        var path = Path.Combine("some folder", "notes.txt");
        var installPath = Path.Combine(Path.GetTempPath(), "portable", "commander");
        var expectedDrive = Path.GetPathRoot(installPath) ?? string.Empty;

        var executable = InternalAssociationConfiguration.ExpandCommanderPathMacros(rule.Executable, installPath);
        var arguments = InternalAssociationConfiguration.BuildArguments(rule, path, installPath);

        Assert.Equal(Path.Combine(installPath, "editor.exe"), executable);
        Assert.Equal(new[] {"--root", installPath, expectedDrive, path}, arguments);
    }

    [Fact]
    public void LegacyRuleDefaultsToPassingTheFileAsOneArgument()
    {
        var path = Path.Combine("some folder", "notes.txt");

        var arguments = InternalAssociationConfiguration.BuildArguments(
            new InternalAssociationRule("*.txt", "editor.exe"), path);

        Assert.Equal(new[] {path}, arguments);
    }

    [Fact]
    public void DuplicateWildcardsAreRejectedCaseInsensitively()
    {
        var rules = new[]
        {
            new InternalAssociationRule("*.TXT", "first"),
            new InternalAssociationRule("*.txt", "second")
        };

        Assert.Throws<InvalidDataException>(() => InternalAssociationConfiguration.Validate(rules));
    }
}
