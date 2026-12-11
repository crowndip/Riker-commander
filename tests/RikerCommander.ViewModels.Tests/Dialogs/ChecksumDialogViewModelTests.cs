using System.IO;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using Moq;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public sealed class ChecksumDialogViewModelTests
{
    [Fact]
    public void ActivateShowsSelectedFiles()
    {
        var viewModel = new ChecksumDialogViewModel(new Mock<IChecksumService>().Object);
        var directory = Path.GetTempPath();
        var first = Path.Combine(directory, "first.txt");
        var second = Path.Combine(directory, "second.txt");

        viewModel.Activate(new ChecksumNavigationParameter(
            directory,
            new[] {first, second}));

        Assert.Equal(2, viewModel.Items.Count);
        Assert.Equal("first.txt", viewModel.Items[0].FileName);
        Assert.Contains("2 file(s) selected", viewModel.StatusMessage);
    }

    [Fact]
    public void ActivateUsesSelectedManifestName()
    {
        var viewModel = new ChecksumDialogViewModel(new Mock<IChecksumService>().Object);
        var directory = Path.GetTempPath();
        var manifest = Path.Combine(directory, "release.sha512");

        viewModel.Activate(new ChecksumNavigationParameter(
            directory,
            new[] {manifest}));

        Assert.Equal("release.sha512", viewModel.ManifestFileName);
    }
}
