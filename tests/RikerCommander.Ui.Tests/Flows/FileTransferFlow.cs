using System;
using System.IO;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using ReactiveUI.Reactive;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.ViewModels.Implementations;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Implementations.Menu;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.Views;
using RikerCommander.Views.Dialogs;
using Xunit;

namespace RikerCommander.Ui.Tests.Flows;

public class FileTransferFlow
{
    [Theory]
    [InlineData("key", false, false, false, false)]
    [InlineData("key", true, false, false, false)]
    [InlineData("key", true, false, true, false)]
    [InlineData("key", false, true, false, false)]
    [InlineData("key", true, true, false, false)]
    [InlineData("menu", false, false, false, false)]
    [InlineData("button", true, false, false, false)]
    [InlineData("context", false, false, false, false)]
    [InlineData("context", true, false, false, false)]
    [InlineData("key", false, false, false, true)]
    [InlineData("key", true, false, false, true)]
    public Task LocalTransferRoutesShowDialogAndRespectChosenName(string route, bool move, bool cancel,
        bool inPlace, bool directory) => WithPanesAsync(async (window, panes, directories) =>
    {
        var original = Path.Combine(directories[0].FullName, directory ? "folder" : "original.txt");
        if (directory)
        {
            Directory.CreateDirectory(Path.Combine(original, "empty"));
            Directory.CreateDirectory(Path.Combine(original, "nested"));
            await File.WriteAllTextAsync(Path.Combine(original, "nested", "child.txt"), "recursive contents");
        }
        else
        {
            await File.WriteAllTextAsync(original, "original contents");
        }
        await RefreshAsync(panes[0], original);
        panes[0].Activate();
        panes[0].SetSelectedPaths(new[] {original});
        var main = (MainWindowViewModel) window.DataContext;
        var operation = move ? main.OperationsViewModel.MoveCommand : main.OperationsViewModel.CopyCommand;
        if (route == "key")
        {
            var key = window.KeyBindings.Single(binding => binding.Gesture.Key == (move ? Key.F6 : Key.F5)
                && binding.Gesture.KeyModifiers == KeyModifiers.None);
            Assert.Same(operation, key.Command);
            operation = key.Command;
        }
        else if (route == "button")
        {
            operation = window.GetVisualDescendants().OfType<Button>().First(button => ReferenceEquals(button.Command, operation)).Command;
        }
        else if (route == "context")
        {
            var node = Assert.IsAssignableFrom<FileSystemNodeViewModelBase>(panes[0].FileSystemNodes.Single(item => item.FullPath == original));
            operation = move ? node.MoveCommand : node.CopyCommand;
        }
        else
        {
            operation = move ? panes[0].OperationsViewModel.MoveCommand : panes[0].OperationsViewModel.CopyCommand;
        }
        var command = (ReactiveCommand<Unit, Unit>) operation;
        var completion = new TaskCompletionSource<Unit>();
        using var success = command.Subscribe(result => completion.TrySetResult(result));
        using var errors = command.ThrownExceptions.Subscribe(error => completion.TrySetException(error));
        if (route == "menu")
        {
            main.MenuViewModel.MenuCommand.Execute(move ? MenuCommandIds.Move : MenuCommandIds.Copy);
        }
        else
        {
            operation.Execute(null);
        }
        Assert.True(await WaitService.WaitForConditionAsync(() => window.OwnedWindows.OfType<FileTransferDialog>().Any()));
        var dialog = window.OwnedWindows.OfType<FileTransferDialog>().Single();
        var model = Assert.IsType<FileTransferDialogViewModel>(dialog.DataContext);
        Assert.Equal(directories[1].FullName, model.DestinationDirectory);
        Assert.All(dialog.GetVisualDescendants().OfType<Button>().Where(button => button.IsVisible), button =>
        {
            var position = button.TranslatePoint(default, dialog);
            Assert.NotNull(position);
            Assert.InRange(position.Value.Y + button.Bounds.Height, 0, dialog.ClientSize.Height);
        });
        Assert.True(File.Exists(original) || Directory.Exists(original));
        Assert.Empty(Directory.GetFileSystemEntries(directories[1].FullName));
        var chosenDirectory = inPlace ? directories[0].FullName : directories[1].FullName;
        var chosenName = directory ? "renamed-folder" : "renamed.txt";
        // Edit the actual controls to verify the two-way XAML bindings, not just the model.
        dialog.FindControl<TextBox>("DestinationDirectoryTextBox").Text = chosenDirectory;
        dialog.FindControl<TextBox>("DestinationNameTextBox").Text = chosenName;
        Assert.Equal(chosenDirectory, model.DestinationDirectory);
        Assert.Equal(chosenName, model.DestinationName);
        (cancel ? model.CloseCommand : model.ConfirmCommand).Execute(null);
        await completion.Task.WaitAsync(TimeSpan.FromSeconds(15));
        var destination = Path.Combine(chosenDirectory, chosenName);
        if (cancel)
        {
            Assert.True(File.Exists(original));
            Assert.False(File.Exists(destination));
            Assert.Empty(Directory.GetFileSystemEntries(directories[1].FullName));
        }
        else if (directory)
        {
            Assert.Equal("recursive contents", await File.ReadAllTextAsync(Path.Combine(destination, "nested", "child.txt")));
            Assert.True(Directory.Exists(Path.Combine(destination, "empty")));
            Assert.Equal(!move, Directory.Exists(original));
        }
        else
        {
            Assert.Equal("original contents", await File.ReadAllTextAsync(destination));
            Assert.Equal(!move, File.Exists(original));
        }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ExistingFilesRequireConflictDecisionAndSkippedMovePreservesSources(bool skipMove) =>
        WithPanesAsync(async (window, panes, directories) =>
        {
            var source = Path.Combine(directories[0].FullName, "same.txt");
            var destination = Path.Combine(directories[1].FullName, "same.txt");
            await File.WriteAllTextAsync(source, "source contents");
            await File.WriteAllTextAsync(destination, "do not overwrite silently");
            await RefreshAsync(panes[0], source);
            panes[0].Activate();
            panes[0].SetSelectedPaths(new[] {source});
            var main = (MainWindowViewModel) window.DataContext;
            var command = (ReactiveCommand<Unit, Unit>) (skipMove ? main.OperationsViewModel.MoveCommand : main.OperationsViewModel.CopyCommand);
            var reported = new TaskCompletionSource<Exception>();
            using var errors = command.ThrownExceptions.Subscribe(error => reported.TrySetResult(error));
            var pending = command.Execute().ToTask();
            Assert.True(await WaitService.WaitForConditionAsync(() => window.OwnedWindows.OfType<FileTransferDialog>().Any()));
            var dialog = window.OwnedWindows.OfType<FileTransferDialog>().Single();
            ((FileTransferDialogViewModel) dialog.DataContext).ConfirmCommand.Execute(null);
            Assert.True(await WaitService.WaitForConditionAsync(() => window.OwnedWindows.OfType<OverwriteOptionsDialog>().Any(), maxAttempts: 100));
            Assert.Equal("do not overwrite silently", await File.ReadAllTextAsync(destination));
            Assert.Equal("source contents", await File.ReadAllTextAsync(source));
            var conflict = (OverwriteOptionsDialogViewModel) window.OwnedWindows.OfType<OverwriteOptionsDialog>().Single().DataContext;
            (skipMove ? conflict.SkipCommand : conflict.ReplaceCommand).Execute(null);
            if (skipMove)
            {
                var exception = await Assert.ThrowsAsync<IOException>(() => pending);
                Assert.Same(exception, await reported.Task.WaitAsync(TimeSpan.FromSeconds(5)));
                Assert.Equal("do not overwrite silently", await File.ReadAllTextAsync(destination));
            }
            else
            {
                await pending.WaitAsync(TimeSpan.FromSeconds(15));
                Assert.Equal("source contents", await File.ReadAllTextAsync(destination));
            }
            Assert.Equal("source contents", await File.ReadAllTextAsync(source));
        });

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task MissingDestinationFolderIsCreatedOnlyAfterSecondConfirmation(bool cancel) =>
		WithPanesAsync(async (window, panes, directories) =>
		{
			var source = await PrepareFileAsync(panes[0], directories[0], "doc.txt", "doc");
			var missing = Path.Combine(directories[1].FullName, "new", "deep");
			var (pending, dialog, model) = await OpenCopyAsync(window);
			dialog.FindControl<TextBox>("DestinationDirectoryTextBox").Text = missing;
			model.ConfirmCommand.Execute(null);
			Assert.True(window.OwnedWindows.OfType<FileTransferDialog>().Any());
			Assert.False(Directory.Exists(missing));
			Assert.False(string.IsNullOrEmpty(model.ValidationError));
			if (cancel)
			{
				model.CloseCommand.Execute(null);
				await pending.WaitAsync(TimeSpan.FromSeconds(15));
				Assert.Empty(Directory.GetFileSystemEntries(directories[1].FullName));
				return;
			}
			model.ConfirmCommand.Execute(null);
			await pending.WaitAsync(TimeSpan.FromSeconds(15));
			Assert.Equal("doc", await File.ReadAllTextAsync(Path.Combine(missing, "doc.txt")));
			Assert.True(File.Exists(source));
		});

	[Theory]
	[InlineData("new_*.bak", "new_a.bak", "new_b.bak")]
	[InlineData("x*.dat", "xa.dat", "xb.dat")]
	[InlineData("*", "a.txt", "b.log")]
	public Task MultiItemMaskRenamesNamesAndExtensions(string mask, string first, string second) =>
		WithPanesAsync(async (window, panes, directories) =>
		{
			var a = await PrepareFileAsync(panes[0], directories[0], "a.txt", "A");
			var b = await PrepareFileAsync(panes[0], directories[0], "b.log", "B");
			panes[0].SetSelectedPaths(new[] {a, b});
			var (pending, dialog, model) = await OpenCopyAsync(window);
			Assert.Equal("*.*", model.DestinationName);
			dialog.FindControl<TextBox>("DestinationNameTextBox").Text = mask;
			model.ConfirmCommand.Execute(null);
			await pending.WaitAsync(TimeSpan.FromSeconds(15));
			Assert.Equal("A", await File.ReadAllTextAsync(Path.Combine(directories[1].FullName, first)));
			Assert.Equal("B", await File.ReadAllTextAsync(Path.Combine(directories[1].FullName, second)));
			Assert.True(File.Exists(a) && File.Exists(b));
		});

	[Fact]
	public Task ShiftF5UsesSharedDialogAndQueueInActivePane() =>
		WithPanesAsync(async (window, panes, directories) =>
		{
			Assert.Contains(window.KeyBindings, binding => binding.Gesture.Key == Key.F5
				&& binding.Gesture.KeyModifiers == KeyModifiers.Shift);
			var source = await PrepareFileAsync(panes[0], directories[0], "same.txt", "same");
			var main = (MainWindowViewModel) window.DataContext;
			main.MenuViewModel.MenuCommand.Execute(MenuCommandIds.CopySamePanel);
			Assert.True(await WaitService.WaitForConditionAsync(() => window.OwnedWindows.OfType<FileTransferDialog>().Any()));
			var dialog = window.OwnedWindows.OfType<FileTransferDialog>().Single();
			var model = Assert.IsType<FileTransferDialogViewModel>(dialog.DataContext);
			Assert.Equal(directories[0].FullName, model.DestinationDirectory);
			model.DestinationName = "same-copy.txt";
			model.ConfirmCommand.Execute(null);
			var copy = Path.Combine(directories[0].FullName, "same-copy.txt");
			Assert.True(await WaitService.WaitForConditionAsync(() => File.Exists(copy), maxAttempts: 200));
			Assert.Equal("same", await File.ReadAllTextAsync(copy));
			Assert.Equal("same", await File.ReadAllTextAsync(source));
			Assert.Empty(Directory.GetFileSystemEntries(directories[1].FullName));
		});

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public Task CaseOnlyMoveRenamesInPlaceWithoutLosingContent(bool directory) =>
		WithPanesAsync(async (window, panes, directories) =>
		{
			if (directory)
			{
				var source = Path.Combine(directories[0].FullName, "folder");
				Directory.CreateDirectory(source);
				await File.WriteAllTextAsync(Path.Combine(source, "child.txt"), "child");
				await RefreshAsync(panes[0], source);
				panes[0].Activate();
				panes[0].SetSelectedPaths(new[] {source});
			}
			else
			{
				await PrepareFileAsync(panes[0], directories[0], "original.txt", "content");
			}
			var main = (MainWindowViewModel) window.DataContext;
			var command = (ReactiveCommand<Unit, Unit>) main.OperationsViewModel.MoveCommand;
			var pending = command.Execute().ToTask();
			Assert.True(await WaitService.WaitForConditionAsync(() => window.OwnedWindows.OfType<FileTransferDialog>().Any()));
			var dialog = window.OwnedWindows.OfType<FileTransferDialog>().Single();
			var model = Assert.IsType<FileTransferDialogViewModel>(dialog.DataContext);
			var target = directory ? "FOLDER" : "Original.TXT";
			dialog.FindControl<TextBox>("DestinationDirectoryTextBox").Text = directories[0].FullName;
			dialog.FindControl<TextBox>("DestinationNameTextBox").Text = target;
			model.ConfirmCommand.Execute(null);
			await pending.WaitAsync(TimeSpan.FromSeconds(15));
			var names = Directory.GetFileSystemEntries(directories[0].FullName).Select(Path.GetFileName).ToArray();
			Assert.Equal(new[] {target}, names);
			Assert.Equal(directory ? "child" : "content", await File.ReadAllTextAsync(
				directory ? Path.Combine(directories[0].FullName, target, "child.txt") : Path.Combine(directories[0].FullName, target)));
		});

	[Fact]
	public Task ChosenOverwritePolicyReplacesWithoutConflictPrompt() =>
		WithPanesAsync(async (window, panes, directories) =>
		{
			await PrepareFileAsync(panes[0], directories[0], "same.txt", "new contents");
			var destination = Path.Combine(directories[1].FullName, "same.txt");
			await File.WriteAllTextAsync(destination, "old contents");
			var (pending, _, model) = await OpenCopyAsync(window);
			model.SelectedConflictPolicy = model.ConflictPolicies.Single(option => option.Policy == TransferConflictPolicy.Overwrite);
			model.ConfirmCommand.Execute(null);
			await pending.WaitAsync(TimeSpan.FromSeconds(15));
			Assert.Empty(window.OwnedWindows.OfType<OverwriteOptionsDialog>());
			Assert.Equal("new contents", await File.ReadAllTextAsync(destination));
		});

	[Fact]
	public Task ChosenSkipPolicyKeepsExistingDestinationWithoutConflictPrompt() =>
		WithPanesAsync(async (window, panes, directories) =>
		{
			var source = await PrepareFileAsync(panes[0], directories[0], "same.txt", "new contents");
			var destination = Path.Combine(directories[1].FullName, "same.txt");
			await File.WriteAllTextAsync(destination, "old contents");
			var (pending, _, model) = await OpenCopyAsync(window);
			model.SelectedConflictPolicy = model.ConflictPolicies.Single(option => option.Policy == TransferConflictPolicy.Skip);
			model.ConfirmCommand.Execute(null);
			try
			{
				await pending.WaitAsync(TimeSpan.FromSeconds(15));
			}
			catch (IOException)
			{
				// A skipped file may be reported as an incomplete transfer; the data must stay untouched either way.
			}
			Assert.Empty(window.OwnedWindows.OfType<OverwriteOptionsDialog>());
			Assert.Equal("old contents", await File.ReadAllTextAsync(destination));
			Assert.Equal("new contents", await File.ReadAllTextAsync(source));
		});

    [Fact]
    public Task AskPolicyPromptsForSameSizeSameTimestampDifferentContent() =>
        WithPanesAsync(async (window, panes, directories) =>
        {
            var source = await PrepareFileAsync(panes[0], directories[0], "same.txt", "AAAA");
            var destination = Path.Combine(directories[1].FullName, "same.txt");
            await File.WriteAllTextAsync(destination, "BBBB");
            var stamp = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(source, stamp);
            File.SetLastWriteTimeUtc(destination, stamp);
            var (pending, _, model) = await OpenCopyAsync(window);
            model.ConfirmCommand.Execute(null);
            Assert.True(await WaitService.WaitForConditionAsync(
                () => window.OwnedWindows.OfType<OverwriteOptionsDialog>().Any(), maxAttempts: 100));
            Assert.Equal("BBBB", await File.ReadAllTextAsync(destination));
            var conflict = (OverwriteOptionsDialogViewModel) window.OwnedWindows.OfType<OverwriteOptionsDialog>().Single().DataContext;
            conflict.ReplaceCommand.Execute(null);
            await pending.WaitAsync(TimeSpan.FromSeconds(15));
            Assert.Equal("AAAA", await File.ReadAllTextAsync(destination));
        });

    private static async Task<string> PrepareFileAsync(IFilesPanelViewModel pane, DirectoryInfo directory, string name, string content)
	{
		var path = Path.Combine(directory.FullName, name);
		await File.WriteAllTextAsync(path, content);
		await RefreshAsync(pane, path);
		pane.Activate();
		pane.SetSelectedPaths(new[] {path});
		return path;
	}

	private static async Task<(Task Pending, FileTransferDialog Dialog, FileTransferDialogViewModel Model)> OpenCopyAsync(
		MainWindow window)
	{
		var main = (MainWindowViewModel) window.DataContext;
		var command = (ReactiveCommand<Unit, Unit>) main.OperationsViewModel.CopyCommand;
		var pending = command.Execute().ToTask();
		Assert.True(await WaitService.WaitForConditionAsync(() => window.OwnedWindows.OfType<FileTransferDialog>().Any()));
		var dialog = window.OwnedWindows.OfType<FileTransferDialog>().Single();
		return (pending, dialog, Assert.IsType<FileTransferDialogViewModel>(dialog.DataContext));
	}

    private static async Task RefreshAsync(IFilesPanelViewModel pane, string path)
    {
        pane.RefreshCommand.Execute(null);
        Assert.True(await WaitService.WaitForConditionAsync(() => !pane.IsLoading && pane.FileSystemNodes.Any(node => node.FullPath == path)));
    }

    private static async Task WithPanesAsync(Func<MainWindow, IFilesPanelViewModel[], DirectoryInfo[], Task> action)
    {
        var window = AvaloniaApp.GetMainWindow();
        var main = (MainWindowViewModel) window.DataContext;
        var panes = new[] {main.LeftFilesPanelViewModel, main.RightFilesPanelViewModel};
        var previous = panes.Select(pane => pane.CurrentDirectory).ToArray();
        var root = Directory.CreateTempSubdirectory("riker-transfer-ui-");
        var directories = new[] {root.CreateSubdirectory("left"), root.CreateSubdirectory("right")};
        try
        {
            for (var index = 0; index < panes.Length; index++)
            {
                var pane = panes[index];
                pane.CurrentDirectory = directories[index].FullName;
                Assert.True(await WaitService.WaitForConditionAsync(() => !pane.IsLoading &&
                    pane.CurrentDirectory == directories[index].FullName));
            }
            Assert.Equal(directories[0].FullName, panes[0].CurrentDirectory);
            Assert.Equal(directories[1].FullName, panes[1].CurrentDirectory);
            await action(window, panes, directories);
        }
        finally
        {
            foreach (var dialog in window.OwnedWindows.ToArray())
            {
                if (dialog.DataContext is FileTransferDialogViewModel transfer) transfer.CloseCommand.Execute(null);
                if (dialog.DataContext is OverwriteOptionsDialogViewModel overwrite) overwrite.CloseCommand.Execute(null);
            }
            for (var index = 0; index < panes.Length; index++)
            {
                panes[index].SetSelectedPaths(Array.Empty<string>());
                panes[index].CurrentDirectory = previous[index];
            }
            await WaitService.WaitForConditionAsync(() => panes.All(pane => !pane.IsLoading));
            root.Delete(true);
        }
    }
}
