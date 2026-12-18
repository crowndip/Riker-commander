using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Moq;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.Operations;
using RikerCommander.Services.Abstractions.Operations;
using Xunit;

namespace RikerCommander.Services.Operations.Tests;

public sealed class TransferSafetyTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "rc-transfer-" + Guid.NewGuid().ToString("N"));
    private readonly Mock<ITransferQueueService> _queue = new();
    private readonly Mock<IFileService> _files = new();
    private readonly Mock<IDirectoryService> _directories = new();
    private readonly OperationsService _service;

    public TransferSafetyTests()
    {
        Directory.CreateDirectory(_root);
        _files.Setup(f => f.CheckIfExists(It.IsAny<string>())).Returns<string>(File.Exists);
        _files.Setup(f => f.Rename(It.IsAny<string>(), It.IsAny<string>()))
            .Returns<string, string>((path, name) =>
            {
                File.Move(path, Path.Combine(Path.GetDirectoryName(path)!, name));
                return true;
            });
        _directories.Setup(d => d.CheckIfExists(It.IsAny<string>())).Returns<string>(Directory.Exists);
        _directories.Setup(d => d.Create(It.IsAny<string>())).Returns<string>(path =>
        {
            Directory.CreateDirectory(path);
            return true;
        });
        _directories.Setup(d => d.Rename(It.IsAny<string>(), It.IsAny<string>()))
            .Returns<string, string>((path, name) =>
            {
                Directory.Move(path, Path.Combine(Path.GetDirectoryName(path)!, name));
                return true;
            });
        _queue.Setup(q => q.EnqueueAsync(It.IsAny<OperationType>(), It.IsAny<BinaryFileSystemOperationSettings>()))
            .ReturnsAsync(true);
        _service = new OperationsService(
            Mock.Of<IOperationsFactory>(), _directories.Object, Mock.Of<IResourceOpeningService>(),
            _files.Object, Mock.Of<IPathService>(), Mock.Of<IOperationsStateService>(), _queue.Object);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }

    [Fact]
    public async Task CaseOnlyFileRenameRenamesInPlaceWithoutQueueing()
    {
        var source = Path.Combine(_root, "report.txt");
        File.WriteAllText(source, "data");

        var result = await _service.MoveAsync(
            new Dictionary<string, string> { [source] = Path.Combine(_root, "REPORT.txt") },
            TransferConflictPolicy.Ask);

        Assert.True(result);
        Assert.Equal("REPORT.txt", Directory.GetFiles(_root).Select(Path.GetFileName).Single());
        Assert.Equal("data", File.ReadAllText(Path.Combine(_root, "REPORT.txt")));
        _queue.Verify(q => q.EnqueueAsync(It.IsAny<OperationType>(), It.IsAny<BinaryFileSystemOperationSettings>()),
            Times.Never);
    }

    [Fact]
    public async Task CaseOnlyDirectoryRenameKeepsContent()
    {
        var source = Path.Combine(_root, "docs");
        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "a.txt"), "a");

        var result = await _service.MoveAsync(
            new Dictionary<string, string> { [source] = Path.Combine(_root, "Docs") },
            TransferConflictPolicy.Ask);

        Assert.True(result);
        Assert.Equal("Docs", Directory.GetDirectories(_root).Select(Path.GetFileName).Single());
        Assert.True(File.Exists(Path.Combine(_root, "Docs", "a.txt")));
        _queue.Verify(q => q.EnqueueAsync(It.IsAny<OperationType>(), It.IsAny<BinaryFileSystemOperationSettings>()),
            Times.Never);
    }

    [Fact]
    public async Task CopyOfDirectoryIntoItselfIsRejectedBeforeQueueing()
    {
        var source = Path.Combine(_root, "tree");
        var child = Path.Combine(source, "child");
        Directory.CreateDirectory(child);

        Assert.False(await _service.CopyAsync(new[] { source }, child));
        Assert.False(await _service.MoveAsync(new[] { source }, source));
        _queue.Verify(q => q.EnqueueAsync(It.IsAny<OperationType>(), It.IsAny<BinaryFileSystemOperationSettings>()),
            Times.Never);
    }

    [Fact]
    public void EnsureDirectoryCreatesMissingDirectoryAndThrowsOnFailure()
    {
        var created = Path.Combine(_root, "a", "b");
        _service.EnsureDirectory(created);
        Assert.True(Directory.Exists(created));

        _directories.Setup(d => d.Create(It.IsAny<string>())).Returns(false);
        Assert.Throws<IOException>(() => _service.EnsureDirectory(Path.Combine(_root, "x")));
    }

    [Fact]
    public void PhysicalPathDetectsCaseVariantsAndDescendants()
    {
        var directory = Path.Combine(_root, "Tree");
        Directory.CreateDirectory(Path.Combine(directory, "Sub"));

        Assert.True(PhysicalPath.AreSame(directory, directory + Path.DirectorySeparatorChar));
        Assert.True(PhysicalPath.IsInside(Path.Combine(directory, "Sub"), directory));
        Assert.False(PhysicalPath.IsInside(directory, directory));
        Assert.False(PhysicalPath.AreSame(directory, Path.Combine(directory, "Sub")));
        Assert.True(PhysicalPath.IsCaseOnlyRename(Path.Combine(_root, "a.txt"), Path.Combine(_root, "A.TXT")));
        Assert.False(PhysicalPath.IsCaseOnlyRename(Path.Combine(_root, "a.txt"), Path.Combine(_root, "b.txt")));
        if (OperatingSystem.IsWindows())
        {
            Assert.True(PhysicalPath.AreSame(directory, directory.ToUpperInvariant()));
        }
    }

    [Fact]
    public void CaseOnlyRenameDoesNotAliasDistinctExistingFiles()
    {
        var source = Path.Combine(_root, "case.txt");
        var destination = Path.Combine(_root, "CASE.txt");
        File.WriteAllText(source, "source");

        Assert.True(PhysicalPath.IsCaseOnlyRename(source, destination));
        if (File.Exists(destination))
        {
            Assert.True(PhysicalPath.AreSame(source, destination));
        }
        else
        {
            File.WriteAllText(destination, "destination");
            Assert.False(PhysicalPath.IsCaseOnlyRename(source, destination));
            Assert.Equal("source", File.ReadAllText(source));
            Assert.Equal("destination", File.ReadAllText(destination));
        }
    }

    [Fact]
    public void CaseOnlyRenameDoesNotAliasDistinctExistingDirectories()
    {
        var source = Path.Combine(_root, "folder");
        var destination = Path.Combine(_root, "FOLDER");
        Directory.CreateDirectory(source);

        Assert.True(PhysicalPath.IsCaseOnlyRename(source, destination));
        if (Directory.Exists(destination))
        {
            Assert.True(PhysicalPath.AreSame(source, destination));
        }
        else
        {
            Directory.CreateDirectory(destination);
            Assert.False(PhysicalPath.IsCaseOnlyRename(source, destination));
            Assert.True(Directory.Exists(source));
            Assert.True(Directory.Exists(destination));
        }

        var otherParent = Path.Combine(_root, "other");
        Directory.CreateDirectory(otherParent);
        Assert.False(PhysicalPath.IsCaseOnlyRename(source, Path.Combine(otherParent, "FOLDER")));
    }

    [Fact]
    public void PhysicalPathResolvesDirectoryLinksToTheirTarget()
    {
        var target = Path.Combine(_root, "target");
        var link = Path.Combine(_root, "link");
        Directory.CreateDirectory(target);
        try
        {
            Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return;
        }

        Assert.True(PhysicalPath.AreSame(link, target));
        Assert.True(PhysicalPath.IsInside(Path.Combine(link, "child"), target));
    }

    [Theory]
    [InlineData(TransferConflictPolicy.Ask)]
    [InlineData(TransferConflictPolicy.Skip)]
    [InlineData(TransferConflictPolicy.Overwrite)]
    [InlineData(TransferConflictPolicy.OverwriteIfOlder)]
    public async Task ConflictPolicyFlowsIntoQueuedSettings(TransferConflictPolicy policy)
    {
        var source = Path.Combine(_root, "one.txt");
        File.WriteAllText(source, "1");
        BinaryFileSystemOperationSettings captured = null;
        _queue.Setup(q => q.EnqueueAsync(It.IsAny<OperationType>(), It.IsAny<BinaryFileSystemOperationSettings>()))
            .Callback<OperationType, BinaryFileSystemOperationSettings>((_, s) => captured = s)
            .ReturnsAsync(true);

        Assert.True(await _service.CopyAsync(
            new Dictionary<string, string> { [source] = Path.Combine(_root, "two.txt") }, policy));

        Assert.Equal(policy, captured.ConflictPolicy);
    }
}
