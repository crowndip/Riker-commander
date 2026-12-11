using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using RikerCommander.Extensions;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Abstractions.Specifications;
using RikerCommander.Services.Environment.Interfaces;
using RikerCommander.Services.Environment.Implementations;
using RikerCommander.Tests.Shared.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.Services.Tests;

public class FileServiceTests : IDisposable
{
    private const string DirectoryName = "Dir";
    private const string FileName = "File";
    private const string NewFileName = "NewFile";
    private const string NewFilePath = "NewFilePath";

    private readonly AutoMocker _autoMocker;
    private readonly string[] _files;

    public FileServiceTests()
    {
        _autoMocker = new AutoMocker();
        _files = new[] {"1", "2", "3"};

        _files.ForEach(Create);
    }

    [Theory]
    [InlineData("", 3)]
    [InlineData("1", 1)]
    [InlineData("4", 0)]
    public void TestGetFiles(string patternToSearch, int resultsCount)
    {
        _autoMocker
            .Setup<IEnvironmentFileService, string[]>(m => m.GetFiles(DirectoryName))
            .Returns(_files);
        _autoMocker
            .Setup<IEnvironmentFileService, FileInfo>(m => m.GetFile(It.IsAny<string>()))
            .Returns<string>(f => new FileInfo(f));
        var fileService = _autoMocker.CreateInstance<FileService>();
        var fileModels = fileService.GetFiles(DirectoryName, GetSpecification(patternToSearch));

        Assert.NotNull(fileModels);
        Assert.Equal(resultsCount, fileModels.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TestCheckIfExists(bool exists)
    {
        _autoMocker
            .Setup<IEnvironmentFileService, bool>(m => m.CheckIfExists(FileName))
            .Returns(exists);
        var fileService = _autoMocker.CreateInstance<FileService>();
        var result = fileService.CheckIfExists(FileName);

        Assert.Equal(exists, result);
    }

    [Fact]
    public async Task TestCopyNoOverwrite()
    {
        _autoMocker
            .Setup<IEnvironmentFileService>(m => m.OpenRead(FileName))
            .Verifiable();
        _autoMocker
            .Setup<IEnvironmentFileService, bool>(m => m.CheckIfExists(NewFileName))
            .Returns(true);

        var fileService = _autoMocker.CreateInstance<FileService>();
        var result = await fileService.CopyAsync(FileName, NewFileName, default, false);

        Assert.False(result);

        _autoMocker
            .Verify<IEnvironmentFileService>(m => m.OpenRead(FileName),
                Times.Never);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task TestCopy(bool throws, bool expected)
    {
        var inStream = new MemoryStream();
        var outStream = new MemoryStream();

        _autoMocker
            .Setup<IEnvironmentFileService, Stream>(m => m.OpenRead(FileName))
            .Returns(inStream)
            .Verifiable();
        _autoMocker
            .Setup<IEnvironmentFileService, Stream>(m => m.OpenWrite(
                It.Is<string>(path => path.StartsWith(NewFileName + ".rikercommander-copy-"))))
            .Returns(outStream)
            .Verifiable();
        _autoMocker
            .Setup<IEnvironmentFileService, Stream>(m => m.OpenRead(
                It.Is<string>(path => path.StartsWith(NewFileName + ".rikercommander-copy-"))))
            .Returns(() => new MemoryStream(outStream.ToArray()));
        if (throws)
        {
            _autoMocker
                .Setup<IEnvironmentFileService>(m => m.OpenRead(FileName))
                .Throws<InvalidOperationException>();
        }

        var fileService = _autoMocker.CreateInstance<FileService>();
        var result = await fileService.CopyAsync(FileName, NewFileName, default, false);

        Assert.Equal(expected, result);

        if (!throws)
        {
            _autoMocker
                .Verify<IEnvironmentFileService, Stream>(m => m.OpenRead(FileName),
                    Times.Once);
            _autoMocker
                .Verify<IEnvironmentFileService, Stream>(m => m.OpenWrite(
                        It.Is<string>(path => path.StartsWith(NewFileName + ".rikercommander-copy-"))),
                    Times.Once);
            _autoMocker
                .Verify<IEnvironmentFileService>(m => m.Move(
                        It.Is<string>(path => path.StartsWith(NewFileName + ".rikercommander-copy-")),
                        NewFileName,
                        false),
                    Times.Once);
        }
    }
    
    [Fact]
    public async Task TestCopyMetadata()
    {
        var inStream = new MemoryStream();
        var outStream = new MemoryStream();
        
        const FileAttributes attributes = FileAttributes.Compressed | FileAttributes.Hidden | FileAttributes.Archive;
        var creationTime = DateTime.Now.AddDays(-1);
        var lastWriteTime = DateTime.Now.AddHours(-1);

        _autoMocker
            .Setup<IEnvironmentFileService, Stream>(m => m.OpenRead(FileName))
            .Returns(inStream)
            .Verifiable();
        _autoMocker
            .Setup<IEnvironmentFileService, FileAttributes>(m => m.GetAttributes(FileName))
            .Returns(attributes)
            .Verifiable();
        _autoMocker
            .Setup<IEnvironmentFileService, DateTime>(m => m.GetCreationTimeUtc(FileName))
            .Returns(creationTime)
            .Verifiable();
        _autoMocker
            .Setup<IEnvironmentFileService, DateTime>(m => m.GetLastWriteTimeUtc(FileName))
            .Returns(lastWriteTime)
            .Verifiable();
        _autoMocker
            .Setup<IEnvironmentFileService, Stream>(m => m.OpenWrite(
                It.Is<string>(path => path.StartsWith(NewFileName + ".rikercommander-copy-"))))
            .Returns(outStream)
            .Verifiable();
        _autoMocker
            .Setup<IEnvironmentFileService, Stream>(m => m.OpenRead(
                It.Is<string>(path => path.StartsWith(NewFileName + ".rikercommander-copy-"))))
            .Returns(() => new MemoryStream(outStream.ToArray()));

        var fileService = _autoMocker.CreateInstance<FileService>();
        var result = await fileService.CopyAsync(FileName, NewFileName, default, false);

        Assert.True(result);

        _autoMocker
            .Verify<IEnvironmentFileService>(m => m.SetAttributes(
                    It.Is<string>(path => path.StartsWith(NewFileName + ".rikercommander-copy-")), attributes),
                Times.Once);
        _autoMocker
            .Verify<IEnvironmentFileService>(m => m.SetCreationTimeUtc(
                    It.Is<string>(path => path.StartsWith(NewFileName + ".rikercommander-copy-")), creationTime),
                Times.Once);
        _autoMocker
            .Verify<IEnvironmentFileService>(m => m.SetLastWriteTimeUtc(
                    It.Is<string>(path => path.StartsWith(NewFileName + ".rikercommander-copy-")), lastWriteTime),
                Times.Once);
    }

    [Fact]
    public async Task TestCopyOverwriteIsTransactionalAndTruncatesDestination()
    {
        var root = Path.Combine(Path.GetTempPath(), $"rikercommander-copy-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        var source = Path.Combine(root, "source.txt");
        var destination = Path.Combine(root, "destination.txt");
        await File.WriteAllTextAsync(source, "short");
        await File.WriteAllTextAsync(destination, "a much longer existing destination");

        try
        {
            var service = new FileService(
                Mock.Of<IPathService>(),
                new EnvironmentFileService(),
                NullLogger.Instance);

            var copied = await service.CopyAsync(source, destination, default, true);

            Assert.True(copied);
            Assert.Equal("short", await File.ReadAllTextAsync(destination));
            Assert.Empty(Directory.GetFiles(root, "*.rikercommander-copy-*.tmp"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task TestCopyVerificationFailureDoesNotCommitDestination()
    {
        var source = new MemoryStream(new byte[] {1, 2, 3, 4});
        var staged = new MemoryStream();
        _autoMocker
            .Setup<IEnvironmentFileService, Stream>(m => m.OpenRead(FileName))
            .Returns(source);
        _autoMocker
            .Setup<IEnvironmentFileService, Stream>(m => m.OpenWrite(
                It.Is<string>(path => path.StartsWith(NewFileName + ".rikercommander-copy-"))))
            .Returns(staged);
        _autoMocker
            .Setup<IEnvironmentFileService, Stream>(m => m.OpenRead(
                It.Is<string>(path => path.StartsWith(NewFileName + ".rikercommander-copy-"))))
            .Returns(new MemoryStream(new byte[] {1, 2, 3, 5}));

        var fileService = _autoMocker.CreateInstance<FileService>();
        var copied = await fileService.CopyAsync(FileName, NewFileName, default, false);

        Assert.False(copied);
        _autoMocker.Verify<IEnvironmentFileService>(m => m.Move(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task TestCopyReportsMonotonicByteProgress()
    {
        var root = Path.Combine(Path.GetTempPath(), $"rikercommander-copy-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        var source = Path.Combine(root, "source.bin");
        var destination = Path.Combine(root, "destination.bin");
        await File.WriteAllBytesAsync(source, new byte[256 * 1024]);
        var reported = new List<double>();

        try
        {
            var service = new FileService(
                Mock.Of<IPathService>(),
                new EnvironmentFileService(),
                NullLogger.Instance);

            var copied = await service.CopyAsync(
                source,
                destination,
                default,
                false,
                new ImmediateProgress<double>(reported.Add));

            Assert.True(copied);
            Assert.NotEmpty(reported);
            Assert.Equal(0, reported[0]);
            Assert.Equal(1, reported[^1]);
            Assert.Contains(reported, value => value > 0 && value < 1);
            for (var index = 1; index < reported.Count; index++)
            {
                Assert.True(reported[index] >= reported[index - 1]);
            }
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task TestCancelledCopyPreservesExistingDestination()
    {
        var root = Path.Combine(Path.GetTempPath(), $"rikercommander-copy-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        var source = Path.Combine(root, "source.txt");
        var destination = Path.Combine(root, "destination.txt");
        await File.WriteAllTextAsync(source, "replacement");
        await File.WriteAllTextAsync(destination, "original");
        using var cancellation = new System.Threading.CancellationTokenSource();
        cancellation.Cancel();

        try
        {
            var service = new FileService(
                Mock.Of<IPathService>(),
                new EnvironmentFileService(),
                NullLogger.Instance);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => service.CopyAsync(source, destination, cancellation.Token, true));

            Assert.Equal("original", await File.ReadAllTextAsync(destination));
            Assert.Empty(Directory.GetFiles(root, "*.rikercommander-copy-*.tmp"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void TestRemove(bool throws, bool expected)
    {
        _autoMocker
            .Setup<IEnvironmentFileService>(m => m.Delete(FileName))
            .Verifiable();
        if (throws)
        {
            _autoMocker
                .Setup<IEnvironmentFileService>(m => m.Delete(FileName))
                .Throws<InvalidOperationException>();
        }

        var fileService = _autoMocker.CreateInstance<FileService>();
        var result = fileService.Remove(FileName);

        Assert.Equal(expected, result);
        _autoMocker
            .Verify<IEnvironmentFileService>(m => m.Delete(FileName));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TestCreateFile(bool throws)
    {
        _autoMocker
            .Setup<IEnvironmentFileService>(m => m.Create(FileName))
            .Verifiable();
        if (throws)
        {
            _autoMocker
                .Setup<IEnvironmentFileService>(m => m.Create(FileName))
                .Throws<InvalidOperationException>();
        }

        _autoMocker.MockLogError();

        var fileService = _autoMocker.CreateInstance<FileService>();
        fileService.CreateFile(FileName);

        _autoMocker
            .Verify<IEnvironmentFileService>(m => m.Create(FileName), Times.Once);
        _autoMocker.VerifyLogError(throws ? Times.Once() : Times.Never());
    }

    [Fact]
    public async Task TestWriteText()
    {
        const string text = "text";
        _autoMocker
            .Setup<IEnvironmentFileService>(m => m.WriteTextAsync(FileName, text))
            .Verifiable();
        var fileService = _autoMocker.CreateInstance<FileService>();
        await fileService.WriteTextAsync(FileName, text);

        _autoMocker
            .Verify<IEnvironmentFileService>(m => m.WriteTextAsync(FileName, text),
                Times.Once);
    }

    [Fact]
    public async Task TestWriteBytes()
    {
        var bytes = new byte[] {1, 2, 5};
        _autoMocker
            .Setup<IEnvironmentFileService>(m => m.WriteBytesAsync(FileName, bytes))
            .Verifiable();
        var fileService = _autoMocker.CreateInstance<FileService>();
        await fileService.WriteBytesAsync(FileName, bytes);

        _autoMocker
            .Verify<IEnvironmentFileService>(m => m.WriteBytesAsync(FileName, bytes),
                Times.Once);
    }

    [Fact]
    public void TestOpenRead()
    {
        _autoMocker
            .Setup<IEnvironmentFileService, Stream>(m => m.OpenRead(FileName))
            .Verifiable();
        var fileService = _autoMocker.CreateInstance<FileService>();
        fileService.OpenRead(FileName);

        _autoMocker
            .Verify<IEnvironmentFileService>(m => m.OpenRead(FileName),
                Times.Once);
    }

    [Fact]
    public void TestRename()
    {
        _autoMocker
            .Setup<IEnvironmentFileService>(m => m.Move(FileName, NewFilePath))
            .Verifiable();
        _autoMocker
            .Setup<IPathService, string>(m => m.GetParentDirectory(FileName))
            .Returns(DirectoryName);
        _autoMocker
            .Setup<IPathService, string>(m => m.Combine(DirectoryName, NewFileName))
            .Returns(NewFilePath);
        _autoMocker.MockLogError();

        var fileService = _autoMocker.CreateInstance<FileService>();
        var result = fileService.Rename(FileName, NewFileName);

        Assert.True(result);

        _autoMocker
            .Verify<IEnvironmentFileService>(m => m.Move(FileName, NewFilePath),
                Times.Once);
        _autoMocker.VerifyLogError(Times.Never());
    }

    [Fact]
    public void TestRenameFailed()
    {
        _autoMocker
            .Setup<IEnvironmentFileService>(m => m.Move(FileName, NewFilePath))
            .Throws<InvalidOperationException>()
            .Verifiable();
        _autoMocker
            .Setup<IPathService, string>(m => m.GetParentDirectory(FileName))
            .Returns(DirectoryName);
        _autoMocker
            .Setup<IPathService, string>(m => m.Combine(DirectoryName, NewFileName))
            .Returns(NewFilePath);
        _autoMocker.MockLogError();

        var fileService = _autoMocker.CreateInstance<FileService>();
        var result = fileService.Rename(FileName, NewFileName);

        Assert.False(result);

        _autoMocker
            .Verify<IEnvironmentFileService>(m => m.Move(FileName, NewFilePath),
                Times.Once);
        _autoMocker.VerifyLogError(Times.Once());
    }

    [Fact]
    public void TestOpenWrite()
    {
        _autoMocker
            .Setup<IEnvironmentFileService>(m => m.OpenWrite(FileName))
            .Verifiable();
        var fileService = _autoMocker.CreateInstance<FileService>();
        fileService.OpenWrite(FileName);

        _autoMocker
            .Verify<IEnvironmentFileService>(m => m.OpenWrite(FileName),
                Times.Once);
    }

    public void Dispose()
    {
        _files.ForEach(File.Delete);
    }

    private static void Create(string file) => File.Create(file).Dispose();

    private static ISpecification<NodeModelBase> GetSpecification(string pattern) =>
        new TestSpecification(pattern);

    private class TestSpecification : ISpecification<NodeModelBase>
    {
        private readonly string _text;

        public TestSpecification(string text)
        {
            _text = text;
        }

        public bool IsSatisfiedBy(NodeModelBase nodeModel) =>
            _text == string.Empty || nodeModel.Name == _text;
    }

    private sealed class ImmediateProgress<T> : IProgress<T>
    {
        private readonly Action<T> _callback;

        public ImmediateProgress(Action<T> callback)
        {
            _callback = callback;
        }

        public void Report(T value) => _callback(value);
    }
}