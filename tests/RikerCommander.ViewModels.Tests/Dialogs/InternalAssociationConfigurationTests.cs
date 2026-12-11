using System;
using System.IO;
using System.Linq;
using RikerCommander.ViewModels.Implementations.Dialogs;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public class InternalAssociationConfigurationTests
{
    [Fact]
    public void ParsePreservesRuleOrderAndIgnoresCommentsAndMalformedRows()
    {
        var rules = InternalAssociationConfiguration.Parse(new[]
        {
            "# comment",
            "*.log | notepad.exe",
            "malformed",
            "*.png|/usr/bin/viewer"
        });

        Assert.Collection(rules,
            rule =>
            {
                Assert.Equal("*.log", rule.Pattern);
                Assert.Equal("notepad.exe", rule.Executable);
            },
            rule => Assert.Equal("*.png", rule.Pattern));
    }

    [Fact]
    public void SaveIsAtomicAndRoundTripsRules()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"rikercommander-associations-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "internal-associations.txt");
        try
        {
            var expected = new[]
            {
                new InternalAssociationRule("*.txt", "editor.exe"),
                new InternalAssociationRule("README*", "/usr/bin/less")
            };

            InternalAssociationConfiguration.Save(path, expected);
            var actual = InternalAssociationConfiguration.Load(path);

            Assert.Equal(expected, actual);
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void DuplicateWildcardsAreRejectedCaseInsensitively()
    {
        var rules = new[]
        {
            new InternalAssociationRule("*.TXT", "first"),
            new InternalAssociationRule("*.txt", "second")
        };

        Assert.Throws<InvalidDataException>(() => InternalAssociationConfiguration.Validate(rules));
    }
}
