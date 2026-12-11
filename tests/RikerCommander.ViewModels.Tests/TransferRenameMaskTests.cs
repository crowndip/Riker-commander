using RikerCommander.ViewModels.Implementations.Dialogs;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public sealed class TransferRenameMaskTests
{
    [Theory]
    [InlineData("*.*", "report.txt", false, "report.txt")]
    [InlineData("*.bak", "report.txt", false, "report.bak")]
    [InlineData("new_*.*", "report.txt", false, "new_report.txt")]
    [InlineData("*_old", "report.txt", false, "report_old.txt")]
    [InlineData("r??.*", "report.txt", false, "rep.txt")]
    [InlineData("??x*.t?t", "abcd.txt", false, "abxabcd.txt")]
    [InlineData("plain.md", "report.txt", false, "plain.md")]
    [InlineData("*.cfg", "archive.tar.gz", false, "archive.tar.cfg")]
    [InlineData("*", "folder.v1", true, "folder.v1")]
    [InlineData("*_copy", "folder.v1", true, "folder.v1_copy")]
    public void ApplyProducesDeterministicNames(string mask, string source, bool isDirectory, string expected) =>
        Assert.Equal(expected, TransferRenameMask.Apply(mask, source, isDirectory));

    [Theory]
    [InlineData("*", true)]
    [InlineData("a?b", true)]
    [InlineData("name.txt", false)]
    public void HasWildcardsDetectsMaskCharacters(string mask, bool expected) =>
        Assert.Equal(expected, TransferRenameMask.HasWildcards(mask));
}
