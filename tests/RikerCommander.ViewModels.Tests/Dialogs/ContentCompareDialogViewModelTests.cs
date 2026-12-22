using System.IO;
using System.Linq;
using System.Threading.Tasks;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public sealed class ContentCompareDialogViewModelTests
{
    [Fact]
    public async Task ValidUtf8ControlBytesAreComparedAsReadOnlyHex()
    {
        var directory = Directory.CreateTempSubdirectory("riker-content-compare-binary-");
        try
        {
            var leftPath = Path.Combine(directory.FullName, "left.bin");
            var rightPath = Path.Combine(directory.FullName, "right.bin");
            await File.WriteAllBytesAsync(leftPath, Enumerable.Repeat((byte) 1, 16).ToArray());
            await File.WriteAllBytesAsync(rightPath, Enumerable.Repeat((byte) 2, 16).ToArray());

            var viewModel = new ContentCompareDialogViewModel();
            await viewModel.ActivateAsync(new ContentCompareNavigationParameter(leftPath, rightPath));

            Assert.True(viewModel.IsReadOnly);
            Assert.Single(viewModel.Rows);
            Assert.Equal("00000000  01 01 01 01 01 01 01 01 01 01 01 01 01 01 01 01",
                viewModel.Rows[0].LeftText);
            Assert.Equal("00000000  02 02 02 02 02 02 02 02 02 02 02 02 02 02 02 02",
                viewModel.Rows[0].RightText);
            Assert.True(viewModel.Rows[0].IsDifferent);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task TextComparisonOptionsIgnoreCaseAndWhitespaceWithoutEditingContent()
    {
        var directory = Directory.CreateTempSubdirectory("riker-content-compare-options-");
        try
        {
            var leftPath = Path.Combine(directory.FullName, "left.txt");
            var rightPath = Path.Combine(directory.FullName, "right.txt");
            const string left = "Needle in a line";
            const string right = "needle  in\ta line";
            await File.WriteAllTextAsync(leftPath, left);
            await File.WriteAllTextAsync(rightPath, right);

            var viewModel = new ContentCompareDialogViewModel();
            await viewModel.ActivateAsync(new ContentCompareNavigationParameter(leftPath, rightPath));
            Assert.True(viewModel.Rows[0].IsDifferent);

            viewModel.IgnoreCase = true;
            Assert.True(viewModel.Rows[0].IsDifferent);
            viewModel.IgnoreWhitespace = true;

            Assert.False(viewModel.Rows[0].IsDifferent);
            Assert.Equal("Equal", viewModel.Rows[0].Status);
            Assert.Equal(left, await File.ReadAllTextAsync(leftPath));
            Assert.Equal(right, await File.ReadAllTextAsync(rightPath));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task TextWhitespaceControlsRemainEditableText()
    {
        var directory = Directory.CreateTempSubdirectory("riker-content-compare-text-");
        try
        {
            var leftPath = Path.Combine(directory.FullName, "left.txt");
            var rightPath = Path.Combine(directory.FullName, "right.txt");
            const string text = "first\tline\r\nsecond\fline";
            await File.WriteAllTextAsync(leftPath, text);
            await File.WriteAllTextAsync(rightPath, text);

            var viewModel = new ContentCompareDialogViewModel();
            await viewModel.ActivateAsync(new ContentCompareNavigationParameter(leftPath, rightPath));

            Assert.False(viewModel.IsReadOnly);
            Assert.Equal(2, viewModel.Rows.Count);
            Assert.All(viewModel.Rows, row => Assert.False(row.IsDifferent));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
