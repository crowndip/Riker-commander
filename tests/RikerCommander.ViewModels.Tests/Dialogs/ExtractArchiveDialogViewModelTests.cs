using System.Linq;
using RikerCommander.Services.Abstractions.Models.Archive;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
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
}
