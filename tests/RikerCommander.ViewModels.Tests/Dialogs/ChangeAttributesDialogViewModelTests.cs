using System;
using System.IO;
using System.Reactive;
using System.Reactive.Threading.Tasks;
using System.Threading.Tasks;
using ReactiveUI.Reactive;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public sealed class ChangeAttributesDialogViewModelTests
{
    [Fact]
    public async Task ApplySetsAndClearsRequestedAttributes()
    {
        var directory = Directory.CreateTempSubdirectory("riker-attributes-");
        try
        {
            var path = Path.Combine(directory.FullName, "item.txt");
            await File.WriteAllTextAsync(path, "contents");
            File.SetAttributes(path, FileAttributes.Hidden);
            var viewModel = new ChangeAttributesDialogViewModel();
            ChangeAttributesDialogResult result = null;
            viewModel.CloseRequested += (_, args) => result = args.Result;
            viewModel.Activate(new ChangeAttributesNavigationParameter(new[] {path}));
            viewModel.ReadOnlyAction = "Set";
            viewModel.HiddenAction = "Clear";

            await ((ReactiveCommand<Unit, Unit>)viewModel.ApplyCommand).Execute().ToTask();

            var attributes = File.GetAttributes(path);
            Assert.True((attributes & FileAttributes.ReadOnly) != 0);
            Assert.False((attributes & FileAttributes.Hidden) != 0);
            Assert.Equal(1, result.ChangedCount);
            Assert.Contains($"OK\t{path}", result.Report);
        }
        finally
        {
            var path = Path.Combine(directory.FullName, "item.txt");
            if (File.Exists(path))
            {
                File.SetAttributes(path, FileAttributes.Normal);
            }
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task ApplyCanSetAndClearAdditionalWindowsFileAttributes()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var directory = Directory.CreateTempSubdirectory("riker-windows-attributes-");
        try
        {
            var path = Path.Combine(directory.FullName, "item.txt");
            await File.WriteAllTextAsync(path, "contents");
            var viewModel = new ChangeAttributesDialogViewModel();
            viewModel.Activate(new ChangeAttributesNavigationParameter(new[] {path}));
            viewModel.TemporaryAction = "Set";
            viewModel.NotContentIndexedAction = "Set";

            await ((ReactiveCommand<Unit, Unit>)viewModel.ApplyCommand).Execute().ToTask();

            var attributes = File.GetAttributes(path);
            Assert.True((attributes & FileAttributes.Temporary) != 0);
            Assert.True((attributes & FileAttributes.NotContentIndexed) != 0);
            viewModel.TemporaryAction = "Clear";
            viewModel.NotContentIndexedAction = "Clear";
            await ((ReactiveCommand<Unit, Unit>)viewModel.ApplyCommand).Execute().ToTask();
            attributes = File.GetAttributes(path);
            Assert.False((attributes & FileAttributes.Temporary) != 0);
            Assert.False((attributes & FileAttributes.NotContentIndexed) != 0);
        }
        finally
        {
            var path = Path.Combine(directory.FullName, "item.txt");
            if (File.Exists(path))
            {
                File.SetAttributes(path, FileAttributes.Normal);
            }
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task RecursiveApplyChangesDescendantsWithoutFollowingReparseDirectories()
    {
        var root = Directory.CreateTempSubdirectory("riker-attributes-recursive-");
        try
        {
            var nested = Directory.CreateDirectory(Path.Combine(root.FullName, "nested"));
            var filePath = Path.Combine(nested.FullName, "item.txt");
            await File.WriteAllTextAsync(filePath, "contents");
            var viewModel = new ChangeAttributesDialogViewModel();
            ChangeAttributesDialogResult result = null;
            viewModel.CloseRequested += (_, args) => result = args.Result;
            viewModel.Activate(new ChangeAttributesNavigationParameter(new[] {root.FullName}));
            viewModel.IncludeSubdirectories = true;
            viewModel.ArchiveAction = "Set";

            await ((ReactiveCommand<Unit, Unit>)viewModel.ApplyCommand).Execute().ToTask();

            Assert.True((File.GetAttributes(root.FullName) & FileAttributes.Archive) != 0);
            Assert.True((File.GetAttributes(nested.FullName) & FileAttributes.Archive) != 0);
            Assert.True((File.GetAttributes(filePath) & FileAttributes.Archive) != 0);
            Assert.InRange(result.ChangedCount, 1, 3);
            Assert.Equal(3, result.Report.Split(new[] {Environment.NewLine}, StringSplitOptions.RemoveEmptyEntries).Length);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task ApplyChangesCreationAccessAndModifiedTimes()
    {
        var root = Directory.CreateTempSubdirectory("riker-attributes-timestamps-");
        try
        {
            var path = Path.Combine(root.FullName, "item.txt");
            await File.WriteAllTextAsync(path, "contents");
            var expected = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Local);
            var viewModel = new ChangeAttributesDialogViewModel();
            ChangeAttributesDialogResult result = null;
            viewModel.CloseRequested += (_, args) => result = args.Result;
            viewModel.Activate(new ChangeAttributesNavigationParameter(new[] {path}));
            if (OperatingSystem.IsWindows())
            {
                viewModel.CreatedTime = expected.ToString("yyyy-MM-dd HH:mm:ss");
                viewModel.AccessedTime = expected.ToString("yyyy-MM-dd HH:mm:ss");
            }
            viewModel.ModifiedTime = expected.ToString("yyyy-MM-dd HH:mm:ss");

            await ((ReactiveCommand<Unit, Unit>)viewModel.ApplyCommand).Execute().ToTask();

            if (OperatingSystem.IsWindows())
            {
                Assert.Equal(expected, File.GetCreationTime(path));
                Assert.Equal(expected, File.GetLastAccessTime(path));
            }
            Assert.Equal(expected, File.GetLastWriteTime(path));
            Assert.Equal(1, result.ChangedCount);
            Assert.Contains($"OK\t{path}", result.Report);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public async Task InvalidModifiedTimeIsReportedWithoutApplyingChanges()
    {
        var root = Directory.CreateTempSubdirectory("riker-attributes-time-");
        try
        {
            var path = Path.Combine(root.FullName, "item.txt");
            await File.WriteAllTextAsync(path, "contents");
            var originalAttributes = File.GetAttributes(path);
            var originalModifiedTime = File.GetLastWriteTime(path);
            var viewModel = new ChangeAttributesDialogViewModel();
            var closed = false;
            viewModel.CloseRequested += (_, _) => closed = true;
            viewModel.Activate(new ChangeAttributesNavigationParameter(new[] {path}));
            viewModel.ReadOnlyAction = "Set";
            viewModel.CreatedTime = "not a date";
            viewModel.ModifiedTime = "2020-01-02 03:04:05";

            await ((ReactiveCommand<Unit, Unit>)viewModel.ApplyCommand).Execute().ToTask();

            Assert.False(closed);
            Assert.Contains("creation time", viewModel.ValidationMessage);
            Assert.Equal(originalAttributes, File.GetAttributes(path));
            Assert.Equal(originalModifiedTime, File.GetLastWriteTime(path));
        }
        finally
        {
            root.Delete(true);
        }
    }
}
