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
