using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Reactive;
using System.Reactive.Threading.Tasks;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Checksums;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using Moq;
using ReactiveUI.Reactive;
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
    public async Task CreateManifestIncludesFilesFromSelectedDirectoriesRecursively()
    {
        var root = Directory.CreateTempSubdirectory("riker-checksum-directory-");
        try
        {
            var directFile = Path.Combine(root.FullName, "direct.txt");
            var nestedDirectory = Directory.CreateDirectory(Path.Combine(root.FullName, "nested")).FullName;
            var nestedFile = Path.Combine(nestedDirectory, "nested.txt");
            await File.WriteAllTextAsync(directFile, "direct");
            await File.WriteAllTextAsync(nestedFile, "nested");
            var manifestPath = Path.Combine(root.FullName, "checksums.sfv");
            var service = new Mock<IChecksumService>();
            service.Setup(checksum => checksum.CreateManifestAsync(
                    It.IsAny<System.Collections.Generic.IReadOnlyList<string>>(),
                    manifestPath,
                    It.IsAny<ChecksumAlgorithm>(),
                    It.IsAny<CancellationToken>(),
                    It.IsAny<IProgress<ChecksumProgress>>()))
                .ReturnsAsync(new ChecksumManifestResult {ManifestPath = manifestPath, EntriesWritten = 2});
            var viewModel = new ChecksumDialogViewModel(service.Object);
            viewModel.Activate(new ChecksumNavigationParameter(root.FullName, new[] {root.FullName}));

            Assert.True(viewModel.HasSelectedDirectories);
            Assert.True(viewModel.IncludeSubdirectories);
            await ((ReactiveCommand<Unit, Unit>) viewModel.CreateManifestCommand).Execute().ToTask();

            service.Verify(checksum => checksum.CreateManifestAsync(
                It.Is<System.Collections.Generic.IReadOnlyList<string>>(paths =>
                    paths.OrderBy(path => path).SequenceEqual(new[] {directFile, nestedFile}.OrderBy(path => path))),
                manifestPath,
                It.IsAny<ChecksumAlgorithm>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<IProgress<ChecksumProgress>>()), Times.Once);
            Assert.Contains("2 entries", viewModel.StatusMessage);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task CreateManifestCanBeWrittenToAChosenFolder()
    {
        var root = Directory.CreateTempSubdirectory("riker-checksum-source-");
        var destination = Directory.CreateTempSubdirectory("riker-checksum-destination-");
        try
        {
            var sourceFile = Path.Combine(root.FullName, "input.txt");
            var manifestPath = Path.Combine(destination.FullName, "checksums.sfv");
            await File.WriteAllTextAsync(sourceFile, "content");
            var systemDialogs = new Mock<RikerCommander.ViewModels.Services.Interfaces.ISystemDialogService>();
            systemDialogs.Setup(dialogs => dialogs.GetDirectoryAsync(root.FullName)).ReturnsAsync(destination.FullName);
            var checksum = new Mock<IChecksumService>();
            checksum.Setup(service => service.CreateManifestAsync(
                    It.IsAny<System.Collections.Generic.IReadOnlyList<string>>(), manifestPath,
                    It.IsAny<ChecksumAlgorithm>(), It.IsAny<CancellationToken>(),
                    It.IsAny<IProgress<ChecksumProgress>>()))
                .ReturnsAsync(new ChecksumManifestResult {ManifestPath = manifestPath, EntriesWritten = 1});
            var viewModel = new ChecksumDialogViewModel(checksum.Object, systemDialogs.Object);
            viewModel.Activate(new ChecksumNavigationParameter(root.FullName, new[] {sourceFile}));

            await ((ReactiveCommand<Unit, Unit>) viewModel.BrowseManifestDirectoryCommand).Execute().ToTask();
            await ((ReactiveCommand<Unit, Unit>) viewModel.CreateManifestCommand).Execute().ToTask();

            Assert.Equal(destination.FullName, viewModel.ManifestDirectory);
            checksum.Verify(service => service.CreateManifestAsync(
                It.IsAny<System.Collections.Generic.IReadOnlyList<string>>(), manifestPath,
                It.IsAny<ChecksumAlgorithm>(), It.IsAny<CancellationToken>(),
                It.IsAny<IProgress<ChecksumProgress>>()), Times.Once);
        }
        finally
        {
            root.Delete(true);
            destination.Delete(true);
        }
    }

    [Fact]
    public async Task CreateManifestRefusesAnIncompleteSelectedFileSet()
    {
        var root = Directory.CreateTempSubdirectory("riker-checksum-incomplete-");
        try
        {
            var existingFile = Path.Combine(root.FullName, "available.txt");
            var missingFile = Path.Combine(root.FullName, "missing.txt");
            await File.WriteAllTextAsync(existingFile, "content");
            var service = new Mock<IChecksumService>(MockBehavior.Strict);
            var viewModel = new ChecksumDialogViewModel(service.Object);
            viewModel.Activate(new ChecksumNavigationParameter(root.FullName, new[] {existingFile, missingFile}));

            await ((ReactiveCommand<Unit, Unit>) viewModel.CreateManifestCommand).Execute().ToTask();

            Assert.Contains("Cannot create a complete manifest", viewModel.StatusMessage);
            service.VerifyNoOtherCalls();
        }
        finally
        {
            root.Delete(true);
        }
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

    [Fact]
    public void VerificationModeVerifiesEverySelectedManifest()
    {
        var firstManifest = Path.Combine(Path.GetTempPath(), "first.sfv");
        var secondManifest = Path.Combine(Path.GetTempPath(), "second.sha256");
        var service = new Mock<IChecksumService>();
        service.Setup(checksum => checksum.VerifyManifestAsync(
                It.IsAny<string>(), It.IsAny<CancellationToken>(), It.IsAny<IProgress<ChecksumProgress>>()))
            .ReturnsAsync(Array.Empty<ChecksumVerificationResult>());
        var viewModel = new ChecksumDialogViewModel(service.Object);
        viewModel.Activate(new ChecksumNavigationParameter(
            Path.GetTempPath(), new[] {firstManifest, secondManifest}, verificationMode: true));

        Assert.True(viewModel.IsVerificationMode);

        service.Verify(checksum => checksum.VerifyManifestAsync(
            firstManifest, It.IsAny<CancellationToken>(), It.IsAny<IProgress<ChecksumProgress>>()), Times.Once);
        service.Verify(checksum => checksum.VerifyManifestAsync(
            secondManifest, It.IsAny<CancellationToken>(), It.IsAny<IProgress<ChecksumProgress>>()), Times.Once);
        Assert.Contains("2 manifest(s)", viewModel.StatusMessage);
    }

    [Fact]
    public void VerificationModeRejectsSelectionWithoutManifestFiles()
    {
        var service = new Mock<IChecksumService>(MockBehavior.Strict);
        var viewModel = new ChecksumDialogViewModel(service.Object);
        viewModel.Activate(new ChecksumNavigationParameter(
            Path.GetTempPath(), new[] {Path.Combine(Path.GetTempPath(), "notes.txt")}, verificationMode: true));

        Assert.Equal("Select one or more supported checksum manifest files to verify.", viewModel.StatusMessage);
        service.VerifyNoOtherCalls();
    }
}
