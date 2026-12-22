using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.MultiRename;
using Moq;
using Xunit;

namespace RikerCommander.Services.Tests;

public class MultiRenameServiceTests
{
    [Fact]
    public void BuildPreviewExpandsPatternsCountersAndDates()
    {
        var service = CreateService(out _, out _, out _);
        var item = new MultiRenameItem
        {
            FullPath = Path.Combine(Path.GetTempPath(), "report.txt"),
            Name = "report.txt",
            LastModifiedDateTime = new DateTime(2026, 12, 7, 10, 5, 4)
        };
        var rule = new MultiRenameRule
        {
            NamePattern = "[N1-3]_[C]_[Y][M][D]",
            ExtensionPattern = "[E]",
            CounterStart = 7,
            CounterDigits = 3
        };

        var preview = Assert.Single(service.BuildPreview(new[] {item}, rule));

        Assert.Equal("rep_007_20261207.txt", preview.NewName);
        Assert.Null(preview.Error);
    }

    [Theory]
    [InlineData("[N2,2]", "ep")]
    [InlineData("[N-3,2]", "or")]
    [InlineData("[N2-]", "eport")]
    [InlineData("[N-2-1]", "rt")]
    public void BuildPreviewSupportsTotalCommanderSubstringVariants(string pattern, string expected)
    {
        var service = CreateService(out _, out _, out _);
        var item = new MultiRenameItem
        {
            FullPath = Path.Combine(Path.GetTempPath(), "parent", "report.txt"),
            Name = "report.txt"
        };

        var preview = Assert.Single(service.BuildPreview(new[] {item}, new MultiRenameRule
        {
            NamePattern = pattern,
            ExtensionPattern = "[E]"
        }));

        Assert.Equal(expected + ".txt", preview.NewName);
        Assert.Null(preview.Error);
    }

    [Fact]
    public void BuildPreviewSupportsSlicedParentDirectoryPlaceholder()
    {
        var service = CreateService(out _, out _, out _);
        var item = new MultiRenameItem
        {
            FullPath = Path.Combine(Path.GetTempPath(), "parent", "report.txt"),
            Name = "report.txt"
        };

        var preview = Assert.Single(service.BuildPreview(new[] {item}, new MultiRenameRule
        {
            NamePattern = "[P2,2]_[N]",
            ExtensionPattern = "[E]"
        }));

        Assert.Equal("ar_report.txt", preview.NewName);
        Assert.Null(preview.Error);
    }

    [Fact]
    public void BuildPreviewSupportsGrandparentDirectoryPlaceholder()
    {
        var service = CreateService(out _, out _, out _);
        var item = new MultiRenameItem
        {
            FullPath = Path.Combine(Path.GetTempPath(), "grand", "parent", "report.txt"),
            Name = "report.txt"
        };

        var preview = Assert.Single(service.BuildPreview(new[] {item}, new MultiRenameRule
        {
            NamePattern = "[G]_[P]_[N]",
            ExtensionPattern = "[E]"
        }));

        Assert.Equal("grand_parent_report.txt", preview.NewName);
    }

    [Fact]
    public void BuildPreviewSupportsInlineCaseConversionTokensForNameAndExtensionFields()
    {
        var service = CreateService(out _, out _, out _);
        var item = new MultiRenameItem
        {
            FullPath = Path.Combine(Path.GetTempPath(), "miXeD.name"),
            Name = "miXeD.name"
        };

        var preview = Assert.Single(service.BuildPreview(new[] {item}, new MultiRenameRule
        {
            NamePattern = "prefix-[L][N]",
            ExtensionPattern = "[U][E]"
        }));

        Assert.Equal("prefix-mixed.NAME", preview.NewName);
        Assert.Null(preview.Error);
    }

    [Fact]
    public void BuildPreviewSupportsFirstLetterCaseToken()
    {
        var service = CreateService(out _, out _, out _);
        var item = new MultiRenameItem
        {
            FullPath = Path.Combine(Path.GetTempPath(), "mIXeD.txt"),
            Name = "mIXeD.txt"
        };

        var preview = Assert.Single(service.BuildPreview(new[] {item}, new MultiRenameRule
        {
            NamePattern = "[n][N]",
            ExtensionPattern = "[E]"
        }));

        Assert.Equal("Mixed.txt", preview.NewName);
    }

    [Fact]
    public void BuildPreviewRejectsDuplicateAndExistingDestinations()
    {
        var service = CreateService(out var files, out _, out _);
        var root = Path.GetTempPath();
        files.Setup(fileService => fileService.CheckIfExists(Path.Combine(root, "taken.txt")))
            .Returns(true);
        var items = new[]
        {
            new MultiRenameItem {FullPath = Path.Combine(root, "one.txt"), Name = "one.txt"},
            new MultiRenameItem {FullPath = Path.Combine(root, "two.txt"), Name = "two.txt"}
        };

        var duplicates = service.BuildPreview(items, new MultiRenameRule {NamePattern = "same"});
        var existing = service.BuildPreview(
            new[] {items[0]},
            new MultiRenameRule {NamePattern = "taken"});

        Assert.Null(duplicates[0].Error);
        Assert.Contains("same destination", duplicates[1].Error);
        Assert.Contains("unselected item", Assert.Single(existing).Error);
    }

    [Fact]
    public void BuildPreviewSortsByFileSizeBeforeAssigningCounters()
    {
        var service = CreateService(out _, out _, out _);
        var root = Path.GetTempPath();
        var items = new[]
        {
            new MultiRenameItem {FullPath = Path.Combine(root, "large.txt"), Name = "large.txt", Size = 200},
            new MultiRenameItem {FullPath = Path.Combine(root, "small.txt"), Name = "small.txt", Size = 10}
        };

        var preview = service.BuildPreview(items, new MultiRenameRule
        {
            NamePattern = "[C]_[N]",
            ExtensionPattern = "[E]",
            CounterDigits = 2,
            SortBy = MultiRenameSort.Size
        });

        Assert.Equal(new[] {"small.txt", "large.txt"}, preview.Select(item => item.OldName));
        Assert.Equal(new[] {"01_small.txt", "02_large.txt"}, preview.Select(item => item.NewName));
    }

    [Fact]
    public void BuildPreviewReportsInvalidRegularExpression()
    {
        var service = CreateService(out _, out _, out _);
        var item = new MultiRenameItem
        {
            FullPath = Path.Combine(Path.GetTempPath(), "report.txt"),
            Name = "report.txt"
        };
        var rule = new MultiRenameRule
        {
            UseRegex = true,
            SearchFor = "[",
            ReplaceWith = "x"
        };

        var preview = Assert.Single(service.BuildPreview(new[] {item}, rule));

        Assert.Contains("Invalid regular expression", preview.Error);
    }

    [Fact]
    public void BuildPreviewSortsBeforeAssigningCounters()
    {
        var service = CreateService(out _, out _, out _);
        var root = Path.GetTempPath();
        var items = new[]
        {
            new MultiRenameItem {FullPath = Path.Combine(root, "zeta.txt"), Name = "zeta.txt"},
            new MultiRenameItem {FullPath = Path.Combine(root, "alpha.txt"), Name = "alpha.txt"}
        };
        var rule = new MultiRenameRule
        {
            NamePattern = "[C]_[N]",
            ExtensionPattern = "[E]",
            CounterDigits = 2,
            SortBy = MultiRenameSort.Name
        };

        var preview = service.BuildPreview(items, rule);

        Assert.Equal(new[] {"alpha.txt", "zeta.txt"}, preview.Select(item => item.OldName));
        Assert.Equal(new[] {"01_alpha.txt", "02_zeta.txt"}, preview.Select(item => item.NewName));
    }

    [Fact]
    public void ApplyUsesTwoPhaseRenameSoNamesCanBeSwapped()
    {
        var service = CreateService(out var files, out _, out _);
        var root = Path.GetTempPath();
        var first = Path.Combine(root, "A.txt");
        var second = Path.Combine(root, "B.txt");
        var existing = new HashSet<string>(new[] {first, second}, StringComparer.Ordinal);

        files.Setup(fileService => fileService.CheckIfExists(It.IsAny<string>()))
            .Returns<string>(existing.Contains);
        files.Setup(fileService => fileService.Rename(It.IsAny<string>(), It.IsAny<string>()))
            .Returns<string, string>((source, newName) =>
            {
                var destination = Path.Combine(Path.GetDirectoryName(source) ?? string.Empty, newName);
                if (!existing.Remove(source) || existing.Contains(destination))
                {
                    return false;
                }

                existing.Add(destination);
                return true;
            });

        var previews = new[]
        {
            new MultiRenamePreview
            {
                Item = new MultiRenameItem {FullPath = first, Name = "A.txt"},
                OldName = "A.txt",
                NewName = "B.txt"
            },
            new MultiRenamePreview
            {
                Item = new MultiRenameItem {FullPath = second, Name = "B.txt"},
                OldName = "B.txt",
                NewName = "A.txt"
            }
        };

        var result = service.Apply(previews);

        Assert.True(result.Succeeded);
        Assert.Equal(2, result.Renamed);
        Assert.Equal(new[] {first, second}.OrderBy(path => path), existing.OrderBy(path => path));
        files.Verify(fileService => fileService.Rename(It.IsAny<string>(), It.IsAny<string>()),
            Times.Exactly(4));
    }

    [Fact]
    public void ApplyRollsBackStagedRenamesWhenStagingFails()
    {
        var service = CreateService(out var files, out _, out _);
        var root = Path.GetTempPath();
        var first = Path.Combine(root, "A.txt");
        var second = Path.Combine(root, "B.txt");
        var calls = 0;

        files.Setup(fileService => fileService.CheckIfExists(It.IsAny<string>())).Returns(false);
        files.Setup(fileService => fileService.Rename(It.IsAny<string>(), It.IsAny<string>()))
            .Returns(() => ++calls != 2);
        var previews = new[]
        {
            Preview(first, "A.txt", "A1.txt"),
            Preview(second, "B.txt", "B1.txt")
        };

        var result = service.Apply(previews);

        Assert.False(result.Succeeded);
        Assert.Equal(0, result.Renamed);
        Assert.Equal(3, calls); // first stage, failed second stage, rollback first stage
    }

    [Fact]
    public void ApplyRejectsDestinationCreatedAfterPreview()
    {
        var service = CreateService(out var files, out _, out _);
        var root = Path.GetTempPath();
        var source = Path.Combine(root, "A.txt");
        var destination = Path.Combine(root, "B.txt");
        files.Setup(fileService => fileService.CheckIfExists(destination)).Returns(true);
        var preview = Preview(source, "A.txt", "B.txt");

        var result = service.Apply(new[] {preview});

        Assert.False(result.Succeeded);
        Assert.Contains("unselected item", Assert.Single(result.Errors));
        files.Verify(fileService => fileService.Rename(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void ApplySkipsExcludedRows()
    {
        var service = CreateService(out var files, out _, out _);
        var root = Path.GetTempPath();
        files.Setup(fileService => fileService.CheckIfExists(It.IsAny<string>())).Returns(false);
        files.Setup(fileService => fileService.Rename(It.IsAny<string>(), It.IsAny<string>()))
            .Returns(true);
        var included = Preview(Path.Combine(root, "A.txt"), "A.txt", "A1.txt");
        var excluded = Preview(Path.Combine(root, "B.txt"), "B.txt", "B1.txt");
        excluded.Included = false;

        var result = service.Apply(new[] {included, excluded});

        Assert.True(result.Succeeded);
        Assert.Equal(1, result.Renamed);
        files.Verify(fileService => fileService.Rename(It.IsAny<string>(), It.IsAny<string>()),
            Times.Exactly(2));
    }

    [Fact]
    public void UndoLastRestoresCompletedRenameBatch()
    {
        var service = CreateService(out var files, out _, out _);
        var root = Path.GetTempPath();
        var first = Path.Combine(root, "A.txt");
        var second = Path.Combine(root, "B.txt");
        var firstRenamed = Path.Combine(root, "A1.txt");
        var secondRenamed = Path.Combine(root, "B1.txt");
        var existing = new HashSet<string>(new[] {first, second}, StringComparer.Ordinal);
        files.Setup(fileService => fileService.CheckIfExists(It.IsAny<string>()))
            .Returns<string>(existing.Contains);
        files.Setup(fileService => fileService.Rename(It.IsAny<string>(), It.IsAny<string>()))
            .Returns<string, string>((source, newName) =>
            {
                var destination = Path.Combine(Path.GetDirectoryName(source) ?? string.Empty, newName);
                if (!existing.Remove(source) || existing.Contains(destination))
                {
                    return false;
                }

                existing.Add(destination);
                return true;
            });

        var apply = service.Apply(new[]
        {
            Preview(first, "A.txt", "A1.txt"),
            Preview(second, "B.txt", "B1.txt")
        });

        Assert.True(apply.Succeeded);
        Assert.True(service.CanUndo);
        Assert.Contains(firstRenamed, existing);
        Assert.Contains(secondRenamed, existing);

        var undo = service.UndoLast();

        Assert.True(undo.Succeeded);
        Assert.Equal(2, undo.Renamed);
        Assert.False(service.CanUndo);
        Assert.Equal(new[] {first, second}.OrderBy(path => path), existing.OrderBy(path => path));
    }

    [Fact]
    public void UndoLastRefusesToOverwriteItemCreatedAfterRename()
    {
        var service = CreateService(out var files, out _, out _);
        var root = Path.GetTempPath();
        var original = Path.Combine(root, "A.txt");
        var renamed = Path.Combine(root, "B.txt");
        var existing = new HashSet<string>(new[] {original}, StringComparer.Ordinal);
        files.Setup(fileService => fileService.CheckIfExists(It.IsAny<string>()))
            .Returns<string>(existing.Contains);
        files.Setup(fileService => fileService.Rename(It.IsAny<string>(), It.IsAny<string>()))
            .Returns<string, string>((source, newName) =>
            {
                var destination = Path.Combine(Path.GetDirectoryName(source) ?? string.Empty, newName);
                if (!existing.Remove(source) || existing.Contains(destination)) return false;
                existing.Add(destination);
                return true;
            });
        Assert.True(service.Apply(new[] {Preview(original, "A.txt", "B.txt")}).Succeeded);
        existing.Add(original);

        var undo = service.UndoLast();

        Assert.False(undo.Succeeded);
        Assert.Contains("occupied", Assert.Single(undo.Errors));
        Assert.True(service.CanUndo);
        Assert.Contains(renamed, existing);
    }

    [Fact]
    public void RevalidateTreatsExcludedSourceAsAnExistingDestination()
    {
        var service = CreateService(out var files, out _, out _);
        var root = Path.GetTempPath();
        var first = Path.Combine(root, "A.txt");
        var second = Path.Combine(root, "B.txt");
        files.Setup(fileService => fileService.CheckIfExists(second)).Returns(true);
        var included = Preview(first, "A.txt", "B.txt");
        var excluded = Preview(second, "B.txt", "A.txt");
        excluded.Included = false;

        service.Revalidate(new[] {included, excluded});

        Assert.Contains("unselected item", included.Error);
        Assert.Null(excluded.Error);
    }

    private static MultiRenamePreview Preview(string fullPath, string oldName, string newName) =>
        new()
        {
            Item = new MultiRenameItem {FullPath = fullPath, Name = oldName},
            OldName = oldName,
            NewName = newName
        };

    private static MultiRenameService CreateService(
        out Mock<IFileService> files,
        out Mock<IDirectoryService> directories,
        out Mock<IPathService> paths)
    {
        files = new Mock<IFileService>();
        directories = new Mock<IDirectoryService>();
        paths = new Mock<IPathService>();
        paths.Setup(pathService => pathService.GetParentDirectory(It.IsAny<string>()))
            .Returns<string>(path => Path.GetDirectoryName(path));
        paths.Setup(pathService => pathService.Combine(It.IsAny<string>(), It.IsAny<string>()))
            .Returns<string, string>((first, second) => Path.Combine(first, second));
        paths.Setup(pathService => pathService.GetFileName(It.IsAny<string>()))
            .Returns<string>(Path.GetFileName);
        paths.Setup(pathService => pathService.GetFileNameWithoutExtension(It.IsAny<string>()))
            .Returns<string>(Path.GetFileNameWithoutExtension);
        paths.Setup(pathService => pathService.GetExtension(It.IsAny<string>()))
            .Returns<string>(path => Path.GetExtension(path).TrimStart('.'));

        return new MultiRenameService(files.Object, directories.Object, paths.Object);
    }
}
