using System;
using System.IO;
using RikerCommander.Services.Abstractions.Operations;
using Xunit;

namespace RikerCommander.Services.AllPlatforms.Tests;

public class ClipboardTransferValidatorTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "RikerPaste_" + Guid.NewGuid().ToString("N"));

    public ClipboardTransferValidatorTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "src", "child"));
        Directory.CreateDirectory(Path.Combine(_root, "other"));
        File.WriteAllText(Path.Combine(_root, "src", "a.txt"), "a");
    }

    public void Dispose() => Directory.Delete(_root, true);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SourceEqualToDestinationLeafIsRejected(bool isMove)
    {
        var source = Path.Combine(_root, "src", "a.txt");

        Assert.Throws<IOException>(() =>
            ClipboardTransferValidator.Validate(new[] {source}, Path.Combine(_root, "src"), isMove));
    }

    [Fact]
    public void DirectoryIntoItselfOrDescendantIsRejected()
    {
        var source = Path.Combine(_root, "src");

        Assert.Throws<IOException>(() => ClipboardTransferValidator.Validate(new[] {source}, source, false));
        Assert.Throws<IOException>(() => ClipboardTransferValidator.Validate(
            new[] {source}, Path.Combine(_root, "src", "child"), true));
    }

    [Fact]
    public void DirectoryIntoItsParentIsRejectedAsSameLeaf()
    {
        var source = Path.Combine(_root, "src", "child");

        Assert.Throws<IOException>(() =>
            ClipboardTransferValidator.Validate(new[] {source}, Path.Combine(_root, "src"), true));
    }

    [Fact]
    public void CaseVariantOfSameSourceIsRejectedOnCaseInsensitiveSystems()
    {
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS())
        {
            return;
        }

        var source = Path.Combine(_root, "src", "a.txt");

        Assert.Throws<IOException>(() => ClipboardTransferValidator.Validate(
            new[] {source}, Path.Combine(_root, "SRC"), true));
    }

    [Fact]
    public void LinkedDestinationInsideSourceIsRejected()
    {
        var link = Path.Combine(_root, "other", "link");
        try
        {
            Directory.CreateSymbolicLink(link, Path.Combine(_root, "src"));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        Assert.Throws<IOException>(() => ClipboardTransferValidator.Validate(
            new[] {Path.Combine(_root, "src")}, link, false));
    }

    [Fact]
    public void UnrelatedDestinationIsAccepted()
    {
        ClipboardTransferValidator.Validate(
            new[] {Path.Combine(_root, "src", "a.txt"), Path.Combine(_root, "src", "child")},
            Path.Combine(_root, "other"),
            true);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void UnknownDestinationIsRejected(string destination)
    {
        Assert.Throws<InvalidOperationException>(() =>
            ClipboardTransferValidator.Validate(new[] {"x"}, destination, false));
    }
}