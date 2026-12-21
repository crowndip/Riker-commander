using System;
using System.IO;
using System.Linq;
using RikerCommander.ViewModels.Implementations.Dialogs;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public class PrintSupportTests
{
    [Fact]
    public void UnixPrinterParsingMarksAndOrdersTheDefaultQueue()
    {
        var printers = NativePrintService.ParseUnixPrinters(
            "office accepting requests since today\nlabel accepting requests since today\n",
            "system default destination: label\n");

        Assert.Equal(2, printers.Count);
        Assert.Equal("label", printers[0].Name);
        Assert.True(printers[0].IsDefault);
        Assert.Equal("office", printers[1].Name);
    }

    [Fact]
    public void WindowsPrinterParsingPreservesNamesContainingSpaces()
    {
        var printers = NativePrintService.ParseWindowsPrinters(
            "0\tMicrosoft Print to PDF\r\n1\tOffice Floor 2\r\n");

        Assert.Equal("Office Floor 2", printers[0].Name);
        Assert.True(printers[0].IsDefault);
        Assert.Equal("Microsoft Print to PDF", printers[1].Name);
    }

    [Fact]
    public void UnixArgumentsKeepPrinterAndPathAsIndependentProcessArguments()
    {
        var arguments = NativePrintService.BuildUnixArguments(
            "/tmp/report;touch injected", "Office Printer;rm", 3, "Letter", true);

        Assert.Equal(new[]
        {
            "-d", "Office Printer;rm", "-n", "3", "-o", "media=Letter", "-o",
            "orientation-requested=4", "--", "/tmp/report;touch injected"
        }, arguments);
    }

    [Fact]
    public void WindowsArgumentsEscapeSingleQuotesInLiteralValues()
    {
        var arguments = NativePrintService.BuildWindowsArguments(
            @"C:\Users\O'Brien\report.txt", "Director's printer", 2);
        var script = arguments.Last();

        Assert.Contains(@"O''Brien", script);
        Assert.Contains("Director''s printer", script);
        Assert.Contains("1..2", script);
    }

    [Fact]
    public void PrintParameterPreservesDistinctSelectedFiles()
    {
        var parameter = new RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters.PrintNavigationParameter(
            RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters.PrintSourceKind.File,
            new[] {"one.txt", "two.txt"});

        Assert.Equal(2, parameter.SourcePaths.Count);
        Assert.Equal("one.txt", parameter.SourcePath);
        Assert.Equal(new[] {"one.txt", "two.txt"}, parameter.SourcePaths);
    }

    [Fact]
    public void DirectoryListingHonorsRecursiveChoice()
    {
        var root = Path.Combine(Path.GetTempPath(), $"rikercommander-print-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "nested"));
            File.WriteAllText(Path.Combine(root, "top.txt"), "top");
            File.WriteAllText(Path.Combine(root, "nested", "child.txt"), "child");

            var shallow = DirectoryPrintDocument.Build(root, false);
            var recursive = DirectoryPrintDocument.Build(root, true);

            Assert.Contains("top.txt", shallow);
            Assert.DoesNotContain(Path.Combine("nested", "child.txt"), shallow);
            Assert.Contains(Path.Combine("nested", "child.txt"), recursive);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public void DirectoryListingOptionsFilterEntriesAndMetadataWhileTraversingRecursively()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-options-");
        try
        {
            Directory.CreateDirectory(Path.Combine(root.FullName, "nested"));
            File.WriteAllText(Path.Combine(root.FullName, "top.txt"), "top");
            File.WriteAllText(Path.Combine(root.FullName, ".hidden.txt"), "hidden");
            File.WriteAllText(Path.Combine(root.FullName, "nested", "child.txt"), "child");
            var options = new DirectoryPrintOptions(
                IncludeFiles: true,
                IncludeDirectories: false,
                IncludeHidden: false,
                IncludeModified: false,
                IncludeSize: false);

            var listing = DirectoryPrintDocument.Build(root.FullName, true, options: options);

            Assert.Contains("Name", listing);
            Assert.Contains("top.txt", listing);
            Assert.Contains(Path.Combine("nested", "child.txt"), listing);
            Assert.DoesNotContain(".hidden.txt", listing);
            Assert.DoesNotContain("Modified\tSize", listing);
            Assert.DoesNotContain("\tnested", listing);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void DirectoryListingMasksEntriesButStillTraversesNonmatchingDirectories()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-mask-");
        try
        {
            var nested = Directory.CreateDirectory(Path.Combine(root.FullName, "nested"));
            File.WriteAllText(Path.Combine(root.FullName, "keep.txt"), "keep");
            File.WriteAllText(Path.Combine(root.FullName, "skip.log"), "skip");
            File.WriteAllText(Path.Combine(nested.FullName, "child.txt"), "child");
            var listing = DirectoryPrintDocument.Build(root.FullName, true, options:
                new DirectoryPrintOptions(NameMask: "*.txt"));

            Assert.Contains("keep.txt", listing);
            Assert.Contains(Path.Combine("nested", "child.txt"), listing);
            Assert.DoesNotContain("skip.log", listing);
            Assert.Single(listing.Split(Environment.NewLine), line => line.Contains("nested", StringComparison.Ordinal));
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingUsesCaseSensitiveOrInsensitiveComparerAsConfigured()
    {
        var ordinal = DirectoryPrintDocument.GetNameComparer(caseSensitive: true);
        var insensitive = DirectoryPrintDocument.GetNameComparer(caseSensitive: false);

        Assert.True(ordinal.Compare("A.txt", "a.txt") < 0);
        Assert.Equal(0, insensitive.Compare("A.txt", "a.txt"));
    }

    [Fact]
    public void DirectoryListingHonorsSelectedEntryLimitWithoutExceedingSafetyBound()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-entry-limit-");
        try
        {
            File.WriteAllText(Path.Combine(root.FullName, "a.txt"), "a");
            File.WriteAllText(Path.Combine(root.FullName, "b.txt"), "b");
            var listing = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(MaximumEntries: 1));

            Assert.Contains("a.txt", listing);
            Assert.Contains("safety limit of 1", listing);
            Assert.DoesNotContain("b.txt", listing);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingDistinguishesEntryLimitFromDepthLimit()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-limit-reason-");
        try
        {
            Directory.CreateDirectory(Path.Combine(root.FullName, "first"));
            Directory.CreateDirectory(Path.Combine(root.FullName, "second"));
            File.WriteAllText(Path.Combine(root.FullName, "first", "child.txt"), "child");

            var listing = DirectoryPrintDocument.Build(root.FullName, true, options:
                new DirectoryPrintOptions(MaximumEntries: 1));

            Assert.Contains("safety limit of 1", listing);
            Assert.DoesNotContain("maximum depth", listing);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingDoesNotReportTruncationWhenExactlyAtTheEntryLimit()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-exact-limit-");
        try
        {
            File.WriteAllText(Path.Combine(root.FullName, "only.txt"), "only");

            var listing = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(MaximumEntries: 1));

            Assert.Contains("only.txt", listing);
            Assert.DoesNotContain("safety limit", listing);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingCanExcludeSystemEntriesWithoutHidingOtherEntries()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-system-");
        var regular = Path.Combine(root.FullName, "regular.txt");
        var system = Path.Combine(root.FullName, "system.txt");
        try
        {
            File.WriteAllText(regular, "regular");
            File.WriteAllText(system, "system");
            File.SetAttributes(system, File.GetAttributes(system) | FileAttributes.System);
            var listing = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(IncludeSystem: false));

            Assert.Contains("regular.txt", listing);
            Assert.DoesNotContain("system.txt", listing);
        }
        finally
        {
            File.SetAttributes(system, FileAttributes.Normal);
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingCanRenderDateOnlyColumns()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-date-format-");
        try
        {
            File.WriteAllText(Path.Combine(root.FullName, "dated.txt"), "content");
            var listing = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(DateFormat: DirectoryPrintDateFormat.DateOnly));
            var entry = listing.Split(Environment.NewLine).Single(line => line.Contains("dated.txt", StringComparison.Ordinal));

            Assert.DoesNotContain(":", entry);
            Assert.Contains("dated.txt", entry);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingCanFormatFileSizesAsBinaryUnits()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-readable-size-");
        try
        {
            File.WriteAllBytes(Path.Combine(root.FullName, "large.bin"), new byte[1536]);
            var listing = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(IncludeModified: false, HumanReadableSizes: true));

            Assert.Contains("1.5 KiB", listing);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingCanIncludeCreationAndAccessDates()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-dates-");
        try
        {
            var file = Path.Combine(root.FullName, "dates.txt");
            File.WriteAllText(file, "date");
            var listing = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(IncludeModified: false, IncludeCreated: true, IncludeAccessed: true));

            Assert.Contains("Created", listing);
            Assert.Contains("Accessed", listing);
            Assert.Contains("dates.txt", listing);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingCanSeparateFilenameAndExtension()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-extension-");
        try
        {
            File.WriteAllText(Path.Combine(root.FullName, "report.final.txt"), "report");
            var listing = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(IncludeModified: false, IncludeSize: false, SeparateExtension: true));

            Assert.Contains("Name\tExtension", listing);
            Assert.Contains("report.final\ttxt", listing);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingCanShowDirectoriesWithoutFilesOrMetadata()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-directories-");
        try
        {
            Directory.CreateDirectory(Path.Combine(root.FullName, "nested"));
            File.WriteAllText(Path.Combine(root.FullName, "file.txt"), "file");
            var options = new DirectoryPrintOptions(
                IncludeFiles: false,
                IncludeDirectories: true,
                IncludeModified: false,
                IncludeSize: false);

            var listing = DirectoryPrintDocument.Build(root.FullName, false, options: options);

            Assert.Contains("nested", listing);
            Assert.DoesNotContain("file.txt", listing);
            Assert.DoesNotContain("Modified\tSize", listing);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void DirectoryListingSortsByExtensionAndByFileSize()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-sort-");
        try
        {
            File.WriteAllText(Path.Combine(root.FullName, "z.txt"), "1234");
            File.WriteAllText(Path.Combine(root.FullName, "a.log"), "1");
            var byExtension = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(IncludeModified: false, IncludeSize: false,
                    SortOrder: DirectoryPrintSortOrder.Extension));
            var bySize = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(IncludeModified: false, IncludeSize: false,
                    SortOrder: DirectoryPrintSortOrder.Size));

            Assert.True(byExtension.IndexOf("a.log", StringComparison.Ordinal) < byExtension.IndexOf("z.txt", StringComparison.Ordinal));
            Assert.True(bySize.IndexOf("a.log", StringComparison.Ordinal) < bySize.IndexOf("z.txt", StringComparison.Ordinal));
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingCanReverseSortAndKeepDirectoriesFirst()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-order-");
        try
        {
            Directory.CreateDirectory(Path.Combine(root.FullName, "z-folder"));
            File.WriteAllText(Path.Combine(root.FullName, "a-file.txt"), "a");
            File.WriteAllText(Path.Combine(root.FullName, "z-file.txt"), "z");
            var listing = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(IncludeModified: false, IncludeSize: false,
                    SortDescending: true, DirectoriesFirst: true));

            Assert.True(listing.IndexOf("z-folder", StringComparison.Ordinal) < listing.IndexOf("z-file.txt", StringComparison.Ordinal));
            Assert.True(listing.IndexOf("z-file.txt", StringComparison.Ordinal) < listing.IndexOf("a-file.txt", StringComparison.Ordinal));
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingCanPrintAbsolutePaths()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-fullpath-");
        try
        {
            var file = Path.Combine(root.FullName, "report.txt");
            File.WriteAllText(file, "report");
            var listing = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(IncludeModified: false, IncludeSize: false, ShowFullPaths: true));

            Assert.Contains(file, listing);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingCanIncludePortableAttributeColumn()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-attributes-");
        try
        {
            var file = Path.Combine(root.FullName, "readonly.txt");
            File.WriteAllText(file, "content");
            File.SetAttributes(file, File.GetAttributes(file) | FileAttributes.ReadOnly);
            var listing = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(IncludeModified: false, IncludeSize: false, IncludeAttributes: true));

            Assert.Contains("Attributes", listing);
            Assert.Contains(listing.Split(Environment.NewLine), line =>
                line.StartsWith("R", StringComparison.Ordinal) && line.Contains("readonly.txt", StringComparison.Ordinal));
        }
        finally
        {
            File.SetAttributes(Path.Combine(root.FullName, "readonly.txt"), FileAttributes.Normal);
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingSortSupportsCreatedAccessedAttributesAndNameLength()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-sort-extra-");
        try
        {
            var longName = Path.Combine(root.FullName, "long-name.txt");
            var shortName = Path.Combine(root.FullName, "a.txt");
            File.WriteAllText(longName, "1");
            File.WriteAllText(shortName, "1");
            File.SetCreationTimeUtc(longName, DateTime.UnixEpoch);
            File.SetCreationTimeUtc(shortName, DateTime.UnixEpoch.AddDays(1));
            File.SetAttributes(longName, File.GetAttributes(longName) | FileAttributes.ReadOnly);
            var names = new[] {"Created", "Accessed", "Attributes", "NameLength"};
            Assert.All(names, name => Assert.True(Enum.TryParse<DirectoryPrintSortOrder>(name, out _)));
            var listing = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(IncludeModified: false, IncludeSize: false,
                    SortOrder: DirectoryPrintSortOrder.NameLength));

            Assert.True(listing.IndexOf("a.txt", StringComparison.Ordinal) <
                        listing.IndexOf("long-name.txt", StringComparison.Ordinal));
            var byCreation = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(IncludeModified: false, IncludeSize: false,
                    SortOrder: DirectoryPrintSortOrder.Created));
            var byAttributes = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(IncludeModified: false, IncludeSize: false,
                    SortOrder: DirectoryPrintSortOrder.Attributes));

            Assert.True(byCreation.IndexOf("long-name.txt", StringComparison.Ordinal) <
                        byCreation.IndexOf("a.txt", StringComparison.Ordinal));
            Assert.True(byAttributes.IndexOf("a.txt", StringComparison.Ordinal) <
                        byAttributes.IndexOf("long-name.txt", StringComparison.Ordinal));
        }
        finally
        {
            var readonlyPath = Path.Combine(root.FullName, "long-name.txt");
            if (File.Exists(readonlyPath)) File.SetAttributes(readonlyPath, FileAttributes.Normal);
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingMaximumDepthAndHeadingsAreExplicit()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-depth-");
        try
        {
            var nested = Directory.CreateDirectory(Path.Combine(root.FullName, "nested"));
            Directory.CreateDirectory(Path.Combine(nested.FullName, "deep"));
            File.WriteAllText(Path.Combine(nested.FullName, "child.txt"), "child");
            File.WriteAllText(Path.Combine(nested.FullName, "deep", "deep.txt"), "deep");
            var listing = DirectoryPrintDocument.Build(root.FullName, true, options:
                new DirectoryPrintOptions(MaximumDepth: 1, IncludeDirectoryHeadings: true));

            Assert.Contains("[nested]", listing);
            Assert.Contains("child.txt", listing);
            Assert.DoesNotContain("deep.txt", listing);
            Assert.Contains("maximum depth of 1", listing);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingSummaryReportsCountsAndTotalFileBytes()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-summary-");
        try
        {
            Directory.CreateDirectory(Path.Combine(root.FullName, "folder"));
            File.WriteAllBytes(Path.Combine(root.FullName, "a.bin"), new byte[] {1, 2, 3});
            File.WriteAllBytes(Path.Combine(root.FullName, "b.bin"), new byte[] {4, 5});
            var listing = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(IncludeSummary: true));

            Assert.Contains("Files: 2", listing);
            Assert.Contains("Directories: 1", listing);
            Assert.Contains("File bytes: 5", listing);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingFiltersFilesByMinimumAndMaximumByteSize()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-size-filter-");
        try
        {
            File.WriteAllBytes(Path.Combine(root.FullName, "small.bin"), new byte[2]);
            File.WriteAllBytes(Path.Combine(root.FullName, "minimum.bin"), new byte[3]);
            File.WriteAllBytes(Path.Combine(root.FullName, "medium.bin"), new byte[4]);
            File.WriteAllBytes(Path.Combine(root.FullName, "maximum.bin"), new byte[5]);
            File.WriteAllBytes(Path.Combine(root.FullName, "large.bin"), new byte[6]);
            var listing = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(MinimumFileSize: 3, MaximumFileSize: 5, IncludeSummary: true));

            Assert.Contains("minimum.bin", listing);
            Assert.Contains("medium.bin", listing);
            Assert.Contains("maximum.bin", listing);
            Assert.DoesNotContain("small.bin", listing);
            Assert.DoesNotContain("large.bin", listing);
            Assert.Contains("Files: 3", listing);
            Assert.Contains("File bytes: 12", listing);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingCsvAndSemicolonFormatsEscapeDelimitedFields()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-csv-");
        try
        {
            File.WriteAllText(Path.Combine(root.FullName, "comma,name.txt"), "value");
            File.WriteAllText(Path.Combine(root.FullName, "semi;name.txt"), "value");

            var csv = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(IncludeModified: false, IncludeSize: false,
                    OutputFormat: DirectoryPrintOutputFormat.Csv));
            var semicolon = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(IncludeModified: false, IncludeSize: false,
                    OutputFormat: DirectoryPrintOutputFormat.SemicolonDelimited));

            Assert.Contains("\"comma,name.txt\"", csv);
            Assert.Contains("\"semi;name.txt\"", semicolon);
            Assert.Equal("\"a\"\"b,c\"", DirectoryPrintDocument.EscapeCsvField("a\"b,c"));
            Assert.Equal("\"line1\r\nline2\"", DirectoryPrintDocument.EscapeCsvField("line1\r\nline2"));
            Assert.Equal("\"column1\tcolumn2\"", DirectoryPrintDocument.EscapeCsvField("column1\tcolumn2", '\t'));
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingRejectsInvalidBoundsAndEnumValues()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-invalid-options-");
        try
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DirectoryPrintDocument.Build(root.FullName, false,
                options: new DirectoryPrintOptions(MinimumFileSize: 5, MaximumFileSize: 4)));
            Assert.Throws<ArgumentOutOfRangeException>(() => DirectoryPrintDocument.Build(root.FullName, false,
                options: new DirectoryPrintOptions(MaximumDepth: -1)));
            Assert.Throws<ArgumentOutOfRangeException>(() => DirectoryPrintDocument.Build(root.FullName, false,
                options: new DirectoryPrintOptions(OutputFormat: (DirectoryPrintOutputFormat) 999)));
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingCanFormatDatesAsUtcIso()
    {
        var root = Directory.CreateTempSubdirectory("riker-print-utc-date-");
        try
        {
            File.WriteAllText(Path.Combine(root.FullName, "dated.txt"), "content");
            var listing = DirectoryPrintDocument.Build(root.FullName, false, options:
                new DirectoryPrintOptions(DateFormat: DirectoryPrintDateFormat.UtcIso));
            var entry = listing.Split(Environment.NewLine).Single(line => line.Contains("dated.txt", StringComparison.Ordinal));

            Assert.Contains("Z", entry);
            Assert.Contains("dated.txt", entry);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void DirectoryListingStopsAtConfiguredSafetyLimit()
    {
        var root = Path.Combine(Path.GetTempPath(), $"rikercommander-print-limit-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "a.txt"), "a");
            File.WriteAllText(Path.Combine(root, "b.txt"), "b");

            var listing = DirectoryPrintDocument.Build(root, false, 1);

            Assert.Contains("safety limit of 1", listing);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
