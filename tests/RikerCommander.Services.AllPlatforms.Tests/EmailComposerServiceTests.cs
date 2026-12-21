using System.IO;
using RikerCommander.Services.AllPlatforms;
using Xunit;

namespace RikerCommander.Services.AllPlatforms.Tests;

public class EmailComposerServiceTests
{
    [Fact]
    public void LinuxCommandKeepsEachAttachmentAsAnIsolatedArgument()
    {
        var path = CreateAttachmentPath("attachment with spaces;$(not-a-command).txt");
        try
        {
            var command = EmailComposerService.CreateCommand(EmailComposerPlatform.Linux, new[] {path});

            Assert.Equal("xdg-email", command.FileName);
            Assert.Equal(new[] {"--subject", "Files from Riker Commander", "--attach", path}, command.Arguments);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void MacCommandPassesAttachmentPathsOutsideOfAppleScriptSource()
    {
        var path = CreateAttachmentPath("attachment with spaces;$(not-a-command).txt");
        try
        {
            var command = EmailComposerService.CreateCommand(EmailComposerPlatform.MacOS, new[] {path});

            Assert.Equal("osascript", command.FileName);
            Assert.Contains(path, command.Arguments);
            Assert.Equal(0, command.Arguments[2].IndexOf("--", System.StringComparison.Ordinal));
            Assert.DoesNotContain(path, command.Arguments[1]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void CommandBuilderRejectsMissingFilesAndEmptySelections()
    {
        Assert.Throws<InvalidDataException>(() =>
            EmailComposerService.CreateCommand(EmailComposerPlatform.Linux, System.Array.Empty<string>()));
        Assert.Throws<FileNotFoundException>(() =>
            EmailComposerService.CreateCommand(EmailComposerPlatform.Linux, new[] {Path.Combine(Path.GetTempPath(), "missing-riker-email-attachment")}));
    }

    private static string CreateAttachmentPath(string fileName)
    {
        var path = Path.Combine(Path.GetTempPath(), $"{System.Guid.NewGuid():N}-{fileName}");
        File.WriteAllText(path, "attachment test");
        return path;
    }
}
