using Microsoft.Extensions.Logging;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.ViewModels.Services.Implementations;

public sealed class ArchiveVirtualPanelProvider : IVirtualPanelProvider
{
    private readonly IArchiveService _archiveService;
    private readonly ILogger _logger;

    public ArchiveVirtualPanelProvider(IArchiveService archiveService, ILogger logger)
    {
        _archiveService = archiveService;
        _logger = logger;
    }

    public bool CanBrowse(string fullPath) => _archiveService.CheckIfNodeIsArchive(fullPath);

    public IVirtualPanelViewModel Create(string fullPath, VirtualPanelContext context) =>
        new ArchivePanelViewModel(fullPath, _archiveService, _logger, context.Close,
            context.GetOutputDirectory, context.PromptDestination, context.ShowViewer, context.PromptPassword);
}
