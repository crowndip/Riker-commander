using System;
using System.IO;
using System.Linq;
using Microsoft.Extensions.Logging;
using RikerCommander.Services.Abstractions.Databases;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Services.Interfaces;

namespace RikerCommander.ViewModels.Services.Implementations;

public sealed class SqliteVirtualPanelProvider : IVirtualPanelProvider
{
    private static readonly string[] Extensions = {".db", ".sqlite", ".sqlite3", ".db3", ".s3db", ".sl3"};

    private readonly ISqliteDatabaseService _databaseService;
    private readonly IDialogService _dialogService;
    private readonly ILogger _logger;

    public SqliteVirtualPanelProvider(ISqliteDatabaseService databaseService, IDialogService dialogService,
        ILogger logger)
    {
        _databaseService = databaseService;
        _dialogService = dialogService;
        _logger = logger;
    }

    public bool CanBrowse(string fullPath)
    {
        var extension = Path.GetExtension(fullPath);
        // Extensions such as .db are shared with non-SQLite formats, so the header decides.
        return Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase) &&
               _databaseService.IsSqliteDatabase(fullPath);
    }

    public IVirtualPanelViewModel Create(string fullPath, VirtualPanelContext context) =>
        new SqlitePanelViewModel(fullPath, _databaseService, _logger, context.Close,
            (databasePath, databaseObject) => _dialogService.ShowDialogAsync(nameof(TableViewerDialogViewModel),
                new TableViewerNavigationParameter(databasePath, databaseObject)));
}
