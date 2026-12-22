using System;
using System.Linq;
using RikerCommander.Services.Abstractions.Models.Archive;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public sealed class ExtractArchiveDialogViewModelTests
{
    [Fact]
    public void MaskCommandsSelectAndUnselectMatchingEntries()
    {
        var viewModel = new ExtractArchiveDialogViewModel();
        viewModel.Activate(new ExtractArchiveNavigationParameter(
            "archive.zip",
            new[]
            {
                new ArchiveEntryInfo("docs/readme.txt", false, 10, 5),
                new ArchiveEntryInfo("images/logo.png", false, 20, 15),
                new ArchiveEntryInfo("src/main.cs", false, 30, 20)
            }));

        viewModel.SelectNoneCommand.Execute(null);
        viewModel.Mask = "*.txt;*.cs";
        viewModel.SelectMatchingCommand.Execute(null);

        Assert.True(viewModel.Entries.Single(entry => entry.Key.EndsWith("readme.txt")).IsSelected);
        Assert.True(viewModel.Entries.Single(entry => entry.Key.EndsWith("main.cs")).IsSelected);
        Assert.False(viewModel.Entries.Single(entry => entry.Key.EndsWith("logo.png")).IsSelected);
        Assert.True(viewModel.CanExtract);
        Assert.Contains("2 of 3", viewModel.StatusMessage);
    }

    [Fact]
    public void MaskCommandsApplyIncludeAndExcludePatternsToArchivePaths()
    {
        var viewModel = CreateViewModel();
        viewModel.SelectNoneCommand.Execute(null);
        viewModel.Mask = "*.txt;*.cs|private/*;*.cs";

        viewModel.SelectMatchingCommand.Execute(null);

        Assert.True(viewModel.Entries.Single(entry => entry.Key == "docs/readme.txt").IsSelected);
        Assert.False(viewModel.Entries.Single(entry => entry.Key == "src/main.cs").IsSelected);
        Assert.False(viewModel.Entries.Single(entry => entry.Key == "private/notes.txt").IsSelected);
        Assert.False(viewModel.Entries.Single(entry => entry.Key == "images/logo.png").IsSelected);
    }

    [Fact]
    public void ExtractingSelectedDirectoryIncludesAllDescendantEntries()
    {
        var viewModel = new ExtractArchiveDialogViewModel();
        viewModel.Activate(new ExtractArchiveNavigationParameter(
            "archive.zip",
            new[]
            {
                new ArchiveEntryInfo("docs/", true, 0, 0),
                new ArchiveEntryInfo("docs/readme.txt", false, 10, 5),
                new ArchiveEntryInfo("docs/nested/", true, 0, 0),
                new ArchiveEntryInfo("docs/nested/details.txt", false, 20, 10),
                new ArchiveEntryInfo("docs-old/notes.txt", false, 25, 15),
                new ArchiveEntryInfo("images/logo.png", false, 30, 20)
            }));
        viewModel.SelectNoneCommand.Execute(null);
        viewModel.Entries.Single(entry => entry.Key == "docs/").IsSelected = true;
        ExtractArchiveDialogResult result = null;
        viewModel.CloseRequested += (_, args) => result = args.Result;

        viewModel.ExtractCommand.Execute(null);

        Assert.NotNull(result);
        Assert.Equal(new[] {"docs/", "docs/nested/", "docs/nested/details.txt", "docs/readme.txt"},
            result.SelectedEntries.OrderBy(key => key, StringComparer.Ordinal));
    }

    [Fact]
    public void ExcludeOnlyMaskStartsFromAllArchiveEntries()
    {
        var viewModel = CreateViewModel();
        viewModel.Mask = "*|*.tmp";

        viewModel.UnselectMatchingCommand.Execute(null);

        Assert.False(viewModel.Entries.Single(entry => entry.Key == "docs/readme.txt").IsSelected);
        Assert.True(viewModel.Entries.Single(entry => entry.Key == "cache/state.tmp").IsSelected);
    }

    private static ExtractArchiveDialogViewModel CreateViewModel()
    {
        var viewModel = new ExtractArchiveDialogViewModel();
        viewModel.Activate(new ExtractArchiveNavigationParameter(
            "archive.zip",
            new[]
            {
                new ArchiveEntryInfo("docs/readme.txt", false, 10, 5),
                new ArchiveEntryInfo("src/main.cs", false, 20, 10),
                new ArchiveEntryInfo("private/notes.txt", false, 30, 15),
                new ArchiveEntryInfo("images/logo.png", false, 40, 20),
                new ArchiveEntryInfo("cache/state.tmp", false, 50, 25)
            }));
        return viewModel;
    }
}
