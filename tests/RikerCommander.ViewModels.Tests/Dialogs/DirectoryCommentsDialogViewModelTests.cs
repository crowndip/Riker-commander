using System.Collections.Generic;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.Models;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public class DirectoryCommentsDialogViewModelTests
{
    [Fact]
    public void SaveReturnsEditsMadeAcrossNavigatedEntries()
    {
        var entries = new List<DirectoryCommentEntry>
        {
            new("C:\\Work\\first.txt", "first.txt", "first comment"),
            new("C:\\Work\\second.txt", "second.txt", "second comment")
        };
        var viewModel = new DirectoryCommentsDialogViewModel();
        DirectoryCommentsDialogResult result = null;
        viewModel.CloseRequested += (_, args) => result = args.Result;
        viewModel.Activate(new DirectoryCommentsNavigationParameter(entries));

        viewModel.CommentText = "updated first";
        viewModel.SelectedEntry = viewModel.Entries[1];
        viewModel.CommentText = string.Empty;
        viewModel.SaveCommand.Execute(null);

        Assert.NotNull(result);
        Assert.Equal("updated first", result.Entries[0].Comment);
        Assert.Equal(string.Empty, result.Entries[1].Comment);
        Assert.Equal("C:\\Work\\first.txt", result.Entries[0].FullPath);
        Assert.Equal("C:\\Work\\second.txt", result.Entries[1].FullPath);
    }
}
