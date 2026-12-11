using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.ViewModels.Services.Implementations;

public static class FileTransferWorkflow
{
	/// <summary>
	/// Shows the transfer dialog and queues the confirmed transfer in the durable queue.
	/// With <paramref name="samePanel"/> the destination defaults to the active pane's own directory
	/// (Shift+F5 style copy with a new name or mask) and the inactive pane is not involved.
	/// </summary>
	public static async Task RunAsync(IReadOnlyList<string> sources, bool isMove,
		IFilesOperationsMediator mediator, IDialogService dialogs, IOperationsService operations,
		bool samePanel = false)
	{
		var sourcePanel = mediator.ActiveFilesPanelViewModel;
		var targetPanel = samePanel ? null : mediator.InactiveFilesPanelViewModel;
		EnsureLocal(sourcePanel, mediator);
		EnsureLocal(targetPanel, mediator);
		if (sources.Count == 0)
		{
			return;
		}

		var sourceDirectory = sourcePanel?.CurrentDirectory ?? Path.GetDirectoryName(Path.GetFullPath(sources[0]));
		var destinationDirectory = samePanel ? sourceDirectory : mediator.OutputDirectory;
		var parameter = new FileTransferNavigationParameter(sources, sourceDirectory, destinationDirectory, isMove, samePanel);
		var result = await dialogs.ShowDialogAsync<FileTransferDialogResult, FileTransferNavigationParameter>(
			nameof(FileTransferDialogViewModel), parameter);
		if (result is null)
		{
			return;
		}

		// The modal dialog can outlive pane switches; retain its captured sources and destinations.
		EnsureLocal(sourcePanel, mediator);
		EnsureLocal(targetPanel, mediator);
		if (!string.IsNullOrEmpty(result.DirectoryToCreate))
		{
			operations.EnsureDirectory(result.DirectoryToCreate);
		}
		var succeeded = isMove
			? await operations.MoveAsync(result.Destinations, result.ConflictPolicy)
			: await operations.CopyAsync(result.Destinations, result.ConflictPolicy);
		if (!succeeded)
		{
			throw new IOException($"The {(isMove ? "move" : "copy")} did not complete. Check the transfer manager for errors, skipped files or cancellation; some items may already have transferred.");
		}
	}

	private static void EnsureLocal(IFilesPanelViewModel panel, IFilesOperationsMediator mediator)
	{
		if (panel?.HasArchivePanel == true || panel is not null && ReferenceEquals(mediator.RemotePanelOwner, panel))
		{
			throw new InvalidOperationException("Copy/move requires local panes. Return from the archive or use the remote transfer controls.");
		}
	}
}
