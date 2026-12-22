using RikerCommander.Avalonia.Interfaces;
using RikerCommander.DataAccess.UnitOfWork;
using RikerCommander.Services;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.AdvancedSearch;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Databases;
using RikerCommander.Services.Abstractions.Drives;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.Services.Abstractions.RecursiveSearch;
using RikerCommander.Services.Behaviors;
using RikerCommander.Services.Environment.Enums;
using RikerCommander.Services.Environment.Interfaces;
using RikerCommander.Services.Mac;
using RikerCommander.ViewModels.Configuration;
using RikerCommander.ViewModels.Factories.Implementations;
using RikerCommander.ViewModels.Factories.Interfaces;
using RikerCommander.ViewModels.Implementations;
using RikerCommander.ViewModels.Implementations.Behaviors;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.Properties;
using RikerCommander.ViewModels.Implementations.MainWindow.Drives;
using RikerCommander.ViewModels.Implementations.MainWindow.FavouriteDirectories;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Tabs;
using RikerCommander.ViewModels.Implementations.MainWindow.Operations;
using RikerCommander.ViewModels.Implementations.MainWindow.OperationsStates;
using RikerCommander.ViewModels.Implementations.Menu;
using RikerCommander.ViewModels.Implementations.Services;
using RikerCommander.ViewModels.Implementations.Settings;
using RikerCommander.ViewModels.Implementations.Settings.General;
using RikerCommander.ViewModels.Interfaces;
using RikerCommander.ViewModels.Interfaces.MainWindow.Directories;
using RikerCommander.ViewModels.Interfaces.MainWindow.Drives;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.Operations;
using RikerCommander.ViewModels.Interfaces.MainWindow.OperationsStates;
using RikerCommander.ViewModels.Interfaces.Menu;
using RikerCommander.ViewModels.Services.Implementations;
using RikerCommander.ViewModels.Services.Interfaces;
using RikerCommander.ViewModels.Windows.Interfaces;
using RikerCommander.ViewModels.Windows.ShellIcons;
using RikerCommander.ViewModels.Windows.WinApi;
using Splat;

namespace RikerCommander.DependencyInjection;

public static class ViewModelsBootstrapper
{
    public static void RegisterViewModels(IMutableDependencyResolver services, IReadonlyDependencyResolver resolver)
    {
        RegisterServices(services, resolver);
        RegisterPlatformSpecificServices(services, resolver);
        RegisterFactories(services, resolver);
        RegisterCommonViewModels(services, resolver);
        RegisterPlatformSpecificViewModels(services, resolver);
    }

    private static void RegisterServices(IMutableDependencyResolver services, IReadonlyDependencyResolver resolver)
    {
        services.RegisterLazySingleton<IFilesOperationsMediator>(() => new FilesOperationsMediator(
            resolver.GetRequiredService<IDirectoryService>()
        ));
        services.Register<IFilePanelDirectoryObserver>(() => new FilePanelDirectoryObserver(
            resolver.GetRequiredService<IPathService>()
        ));
        services.RegisterLazySingleton<IFileSystemNodeFacade>(() => new FileSystemNodeFacade(
            resolver.GetRequiredService<IOperationsService>(),
            resolver.GetRequiredService<IClipboardOperationsService>(),
            resolver.GetRequiredService<IFilesOperationsMediator>(),
            resolver.GetRequiredService<IDialogService>(),
            resolver.GetRequiredService<ITrashCanService>(),
            resolver.GetRequiredService<IArchiveService>(),
            resolver.GetRequiredService<ISystemDialogService>(),
            resolver.GetRequiredService<IOpenWithApplicationService>(),
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<Microsoft.Extensions.Logging.ILogger>(),
            resolver.GetServices<IVirtualPanelProvider>()
        ));
        services.RegisterLazySingleton<IVirtualPanelProvider>(() => new ArchiveVirtualPanelProvider(
            resolver.GetRequiredService<IArchiveService>(),
            resolver.GetRequiredService<Microsoft.Extensions.Logging.ILogger>()
        ));
        services.RegisterLazySingleton<IVirtualPanelProvider>(() => new SqliteVirtualPanelProvider(
            resolver.GetRequiredService<ISqliteDatabaseService>(),
            resolver.GetRequiredService<IDialogService>(),
            resolver.GetRequiredService<Microsoft.Extensions.Logging.ILogger>()
        ));
        services.RegisterLazySingleton<IDragAndDropOperationsMediator>(() => new DragAndDropOperationsMediator(
            resolver.GetRequiredService<IOperationsService>(),
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<IPathService>()
        ));
        services.RegisterLazySingleton<IClipboardOperationsViewModel>(() => new ClipboardOperationsViewModel(
            resolver.GetRequiredService<IClipboardOperationsService>(),
            resolver.GetRequiredService<INodesSelectionService>(),
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<IFilesOperationsMediator>()
        ));
    }

    private static void RegisterPlatformSpecificServices(IMutableDependencyResolver services, IReadonlyDependencyResolver resolver)
    {
        var platformService = resolver.GetRequiredService<IPlatformService>();
        var platform = platformService.GetPlatform();
        if (platform is Platform.Windows)
        {
            RegisterWindowsServices(services, resolver);
        }
        else
        {
            RegisterNonWindowsServices(services, resolver);
        }
    }

    private static void RegisterWindowsServices(IMutableDependencyResolver services, IReadonlyDependencyResolver resolver)
    {
        services.RegisterLazySingleton<IShellLinkResolver>(() => new ShellLinkResolver(
            resolver.GetRequiredService<IPathService>()
        ));
        services.RegisterLazySingleton<IShellIconsService>(() => new WindowsShellIconsService(
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<IFileService>()
        ));
        services.RegisterLazySingleton<IShellLinksService>(() => new WindowsShellLinksService(
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<IShellLinkResolver>()
        ));
        services.RegisterLazySingleton<IShellPropertiesService>(() => new WindowsShellPropertiesService());
        services.RegisterLazySingleton<IShellOpenWithService>(() => new WindowsShellOpenWithService());
        services.RegisterLazySingleton<IShellIconsCacheService>(() => new ShellIconsCacheService(
            resolver.GetRequiredService<IPlatformService>(),
            resolver.GetRequiredService<IShellLinksService>(),
            resolver.GetRequiredService<IShellIconsService>(),
            resolver.GetRequiredService<IFileService>(),
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<IPathService>()
        ));
    }

    private static void RegisterNonWindowsServices(IMutableDependencyResolver services, IReadonlyDependencyResolver resolver)
    {
        services.RegisterLazySingleton<IShellPropertiesService>(() => new UnsupportedShellPropertiesService());
        services.RegisterLazySingleton<IShellOpenWithService>(() => new UnsupportedShellOpenWithService());
        services.RegisterLazySingleton<IShellIconsCacheService>(() => new ShellIconsCacheService(
            resolver.GetRequiredService<IPlatformService>()
        ));
    }

    private static void RegisterFactories(IMutableDependencyResolver services, IReadonlyDependencyResolver resolver)
    {
        services.RegisterLazySingleton<IFileSystemNodeViewModelComparerFactory>(() => new FileSystemNodeViewModelComparerFactory());
        services.RegisterLazySingleton<ITabViewModelFactory>(() => new TabViewModelFactory(
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<TabConfiguration>()
        ));
        services.RegisterLazySingleton<ISuggestedPathViewModelFactory>(() => new SuggestedPathViewModelFactory(
            resolver.GetRequiredService<IPathService>()
        ));
        services.RegisterLazySingleton<IThemeViewModelFactory>(() => new ThemeViewModelFactory(
            resolver.GetRequiredService<IResourceProvider>(),
            resolver.GetRequiredService<ThemesNamesConfiguration>()
        ));
        services.Register<IArchiveTypeViewModelFactory>(() => new ArchiveTypeViewModelFactory(
            resolver.GetRequiredService<ArchiveTypeViewModelFactoryConfiguration>()
        ));
        services.RegisterLazySingleton<IFileSystemNodeViewModelFactory>(() => new FileSystemNodeViewModelFactory(
            resolver.GetRequiredService<FileOpeningBehavior>(),
            resolver.GetRequiredService<DirectoryOpeningBehavior>(),
            resolver.GetRequiredService<IFileSizeFormatter>(),
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<IFilesOperationsMediator>(),
            resolver.GetRequiredService<FilePropertiesBehavior>(),
            resolver.GetRequiredService<DirectoryPropertiesBehavior>(),
            resolver.GetRequiredService<IFileService>(),
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<IFileSystemNodeFacade>(),
            resolver.GetRequiredService<IFileTypeMapper>(),
            resolver.GetRequiredService<IShellIconsCacheService>(),
            resolver.GetRequiredService<IIconsSettingsService>()
        ));
        services.RegisterLazySingleton<IBitmapFactory>(() => new BitmapFactory());
        services.Register(() => new MainNodeInfoTabViewModel(
            resolver.GetRequiredService<IFileSizeFormatter>(),
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<IBitmapFactory>(),
            resolver.GetRequiredService<IFileTypeMapper>(),
            resolver.GetRequiredService<ImagePreviewConfiguration>()
        ));
        services.RegisterLazySingleton<IDriveViewModelFactory>(() => new DriveViewModelFactory(
            resolver.GetRequiredService<IFileSizeFormatter>(),
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<IFilesOperationsMediator>(),
            resolver.GetRequiredService<IUnmountedDriveService>(),
            resolver.GetRequiredService<IMountedDriveService>(),
            resolver.GetRequiredService<IPlatformService>()
        ));
        services.RegisterLazySingleton<IFavouriteDirectoryViewModelFactory>(() => new FavouriteDirectoryViewModelFactory(
            resolver.GetRequiredService<IFilesOperationsMediator>(),
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<IFavouriteDirectoriesService>()
        ));
        services.RegisterLazySingleton<IFavouriteDirectoriesListViewModel>(() => new FavouriteDirectoriesListViewModel(
            resolver.GetRequiredService<IFavouriteDirectoryViewModelFactory>(),
            resolver.GetRequiredService<IFavouriteDirectoriesService>()
        ));
    }

    private static void RegisterCommonViewModels(IMutableDependencyResolver services, IReadonlyDependencyResolver resolver)
    {
        services.Register(() => new TerminalSettingsViewModel(
            resolver.GetRequiredService<ITerminalService>()
        ));
        services.Register(() => new EditorSettingsViewModel(
            resolver.GetRequiredService<ITextEditorService>()
        ));
        services.Register(() => new GeneralSettingsViewModel(
            resolver.GetRequiredService<LanguageSettingsViewModel>(),
            resolver.GetRequiredService<ThemeSettingsViewModel>()
        ));
        services.Register(() => new ArchivePackerSettingsViewModel(
            resolver.GetRequiredService<ICreateArchiveStateService>(),
            resolver.GetRequiredService<IArchiveTypeViewModelFactory>()
        ));
        services.Register(() => new LanguageSettingsViewModel(
            resolver.GetRequiredService<ILocalizationService>(),
            resolver.GetRequiredService<ILanguageManager>()
        ));
        services.Register(() => new ThemeSettingsViewModel(
            resolver.GetRequiredService<IThemeService>(),
            resolver.GetRequiredService<IThemeViewModelFactory>()
        ));
        services.Register(() => new SettingsDialogViewModel(
            resolver.GetRequiredService<GeneralSettingsViewModel>(),
            resolver.GetRequiredService<AppearanceSettingsViewModel>(),
            resolver.GetRequiredService<TerminalSettingsViewModel>(),
            resolver.GetRequiredService<IconsSettingsViewModel>(),
            resolver.GetRequiredService<EditorSettingsViewModel>(),
            resolver.GetRequiredService<ArchivePackerSettingsViewModel>()
        ));
        services.Register(() => new IconsSettingsViewModel(
            resolver.GetRequiredService<IIconsSettingsService>()
        ));
        services.Register(() => new AppearanceSettingsViewModel(
            resolver.GetRequiredService<IAppearanceSettingsService>()
        ));

        services.RegisterLazySingleton(() => new FilePropertiesBehavior(
            resolver.GetRequiredService<IDialogService>(),
            resolver.GetRequiredService<IShellPropertiesService>()
        ));
        services.RegisterLazySingleton(() => new DirectoryPropertiesBehavior(
            resolver.GetRequiredService<IDialogService>(),
            resolver.GetRequiredService<IShellPropertiesService>()
        ));
        services.Register(() => new AboutDialogViewModel(
            resolver.GetRequiredService<IApplicationVersionProvider>(),
            resolver.GetRequiredService<IResourceOpeningService>(),
            resolver.GetRequiredService<AboutDialogConfiguration>()
        ));
        services.Register(() => new KeyboardShortcutsDialogViewModel());
        services.Register(() => new CreateArchiveDialogViewModel(
            resolver.GetRequiredService<INodeService>(),
            resolver.GetRequiredService<IArchiveTypeViewModelFactory>(),
            resolver.GetRequiredService<ISystemDialogService>(),
            resolver.GetRequiredService<ICreateArchiveStateService>()
        ));
        services.Register(() => new DirectoryInformationDialogViewModel(
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<IFileService>(),
            resolver.GetRequiredService<IApplicationDispatcher>(),
            resolver.GetRequiredService<MainNodeInfoTabViewModel>()
        ));
        services.Register(() => new FileInformationDialogViewModel(
            resolver.GetRequiredService<IFileService>(),
            resolver.GetRequiredService<MainNodeInfoTabViewModel>()
        ));
        services.Register(() => new AccessDeniedDialogViewModel());
        services.Register(() => new OverwriteOptionsDialogViewModel(
            resolver.GetRequiredService<IFileService>(),
            resolver.GetRequiredService<IFileSystemNodeViewModelFactory>(),
            resolver.GetRequiredService<IFileNameGenerationService>(),
            resolver.GetRequiredService<IPathService>()
        ));
        services.Register(() => new CreateDirectoryDialogViewModel(
            resolver.GetRequiredService<INodeService>(),
            resolver.GetRequiredService<IPathService>()
        ));
        services.Register(() => new CreateFileDialogViewModel(
            resolver.GetRequiredService<INodeService>(),
            resolver.GetRequiredService<IPathService>()
        ));
        services.Register(() => new RenameNodeDialogViewModel(
            resolver.GetRequiredService<INodeService>(),
            resolver.GetRequiredService<IPathService>()
        ));
        services.Register(() => new TextInputDialogViewModel());
        services.Register(() => new ChangeAttributesDialogViewModel());
        services.Register(() => new FtpCredentialsDialogViewModel());
        services.Register(() => new FtpConnectionsDialogViewModel());
        services.Register(() => new DirectoryHotlistDialogViewModel(
            resolver.GetRequiredService<IFavouriteDirectoriesService>(),
            resolver.GetRequiredService<IFilesOperationsMediator>()
        ));
        services.Register(() => new DirectoryCommentsDialogViewModel());
        services.Register(() => new FtpRemoteBrowserDialogViewModel());
        services.Register(() => new InternalAssociationsDialogViewModel(
            resolver.GetRequiredService<ISystemDialogService>()
        ));
        services.Register(() => new CustomViewModesDialogViewModel(
            resolver.GetRequiredService<ISystemDialogService>()
        ));
        services.Register(() => new PrintDialogViewModel());
        services.Register(() => new NetworkConnectionsDialogViewModel(
            resolver.GetRequiredService<IResourceOpeningService>(),
            resolver.GetRequiredService<IDialogService>()
        ));
        services.Register(() => new NetworkNeighborhoodDialogViewModel(
            resolver.GetRequiredService<IResourceOpeningService>(),
            resolver.GetRequiredService<IFilesOperationsMediator>()
        ));
        services.Register(() => new AdministrativeSharesDialogViewModel(
            resolver.GetRequiredService<IResourceOpeningService>(),
            resolver.GetRequiredService<IFilesOperationsMediator>()
        ));
        services.Register(() => new LocalSharesDialogViewModel(
            resolver.GetRequiredService<ISystemDialogService>()
        ));
        services.Register(() => new PortConnectionDialogViewModel());
        services.Register(() => new ContentCompareDialogViewModel());
        services.Register(() => new CompareDirectoriesDialogViewModel());
        services.Register(() => new MissingFeaturesDialogViewModel());
        services.Register(() => new FindFilesDialogViewModel(
            resolver.GetRequiredService<IAdvancedSearchService>(),
            resolver.GetRequiredService<IResourceOpeningService>(),
            resolver.GetRequiredService<ISystemDialogService>()
        ));
        services.Register(() => new FileTransferDialogViewModel(
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<INodeService>(),
            resolver.GetRequiredService<ISystemDialogService>()
        ));
        services.Register(() => new DirectorySynchronizationDialogViewModel());
        services.Register(() => new DuplicateFinderDialogViewModel(
            resolver.GetRequiredService<ITrashCanService>(),
            resolver.GetRequiredService<ISystemDialogService>()
        ));
        services.Register(() => new MultiRenameDialogViewModel(
            resolver.GetRequiredService<IMultiRenameService>(),
            resolver.GetRequiredService<IMultiRenamePresetService>()
        ));
        services.Register(() => new ChecksumDialogViewModel(
            resolver.GetRequiredService<IChecksumService>(),
            resolver.GetRequiredService<ISystemDialogService>()
        ));
        services.Register(() => new FileViewerDialogViewModel(
            resolver.GetRequiredService<IFileViewerService>()
        ));
        services.Register(() => new TableViewerDialogViewModel(
            resolver.GetRequiredService<ISqliteDatabaseService>()
        ));
        services.Register(() => new ExtractArchiveDialogViewModel());
        services.RegisterLazySingleton<IOperationsStateViewModel>(() => new OperationsStatesListViewModel(
            resolver.GetRequiredService<IOperationsStateService>(),
            resolver.GetRequiredService<IOperationStateViewModelFactory>(),
            resolver.GetRequiredService<IApplicationDispatcher>(),
            resolver.GetRequiredService<IDialogService>(),
            resolver.GetRequiredService<OperationsStatesConfiguration>()
        ));
        services.Register(() => new RemoveNodesConfirmationDialogViewModel(
            resolver.GetRequiredService<IPathService>()
        ));
        services.Register<IOperationsViewModel>(() => new OperationsViewModel(
            resolver.GetRequiredService<IFilesOperationsMediator>(),
            resolver.GetRequiredService<IOperationsService>(),
            resolver.GetRequiredService<INodesSelectionService>(),
            resolver.GetRequiredService<IDialogService>(),
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<ITrashCanService>(),
            resolver.GetRequiredService<ITextEditorService>()
        ));
        services.RegisterLazySingleton<IMenuViewModel>(() => new MenuViewModel(
            resolver.GetRequiredService<IApplicationCloser>(),
            resolver.GetRequiredService<IDialogService>(),
            resolver.GetRequiredService<IFilesOperationsMediator>(),
            resolver.GetRequiredService<ITopOperationsViewModel>(),
            resolver.GetRequiredService<IClipboardService>(),
            resolver.GetRequiredService<ISystemDialogService>(),
            resolver.GetRequiredService<IResourceOpeningService>(),
            resolver.GetRequiredService<AboutDialogConfiguration>(),
            resolver.GetRequiredService<IFavouriteDirectoriesService>(),
            resolver.GetRequiredService<IArchiveService>(),
            resolver.GetRequiredService<IWindowPositionService>(),
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<Microsoft.Extensions.Logging.ILogger>(),
            resolver.GetRequiredService<IOperationsService>(),
            resolver.GetRequiredService<IShellOpenWithService>(),
            resolver.GetRequiredService<IEmailComposerService>()
        ));
        services.Register(() => new OpenWithDialogViewModel(
            resolver.GetRequiredService<IApplicationService>(),
            resolver.GetRequiredService<OpenWithDialogConfiguration>()
        ));
        services.Register<ISearchViewModel>(() => new SearchViewModel(
            resolver.GetRequiredService<IRegexService>(),
            resolver.GetRequiredService<IResourceProvider>(),
            resolver.GetRequiredService<IApplicationDispatcher>(),
            resolver.GetRequiredService<SearchViewModelConfiguration>()
        ));
        services.RegisterLazySingleton<IDrivesListViewModel>(() => new DrivesListViewModel(
            resolver.GetRequiredService<IMountedDriveService>(),
            resolver.GetRequiredService<IUnmountedDriveService>(),
            resolver.GetRequiredService<IDrivesUpdateService>(),
            resolver.GetRequiredService<IDriveViewModelFactory>(),
            resolver.GetRequiredService<IApplicationDispatcher>()
        ));
        services.RegisterLazySingleton<ITopOperationsViewModel>(() => new TopOperationsViewModel(
            resolver.GetRequiredService<ITerminalService>(),
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<IFilesOperationsMediator>(),
            resolver.GetRequiredService<IDialogService>(),
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<IArchiveService>(),
            resolver.GetRequiredService<INodesSelectionService>(),
            resolver.GetRequiredService<ISystemDialogService>(),
            resolver.GetRequiredService<IAppearanceSettingsService>()
        ));
        services.RegisterLazySingleton<IOperationStateViewModelFactory>(() => new OperationStateViewModelFactory(
            resolver.GetRequiredService<IPathService>()
        ));
        services.RegisterLazySingleton<IMainWindowViewModel>(() => new MainWindowViewModel(
            resolver.GetRequiredService<IFilesOperationsMediator>(),
            resolver.GetRequiredService<IOperationsViewModel>(),
            CreateFilesPanelViewModel(resolver, "Left"),
            CreateFilesPanelViewModel(resolver, "Right"),
            resolver.GetRequiredService<IMenuViewModel>(),
            resolver.GetRequiredService<IOperationsStateViewModel>(),
            resolver.GetRequiredService<ITopOperationsViewModel>(),
            resolver.GetRequiredService<IDrivesListViewModel>(),
            resolver.GetRequiredService<IFavouriteDirectoriesListViewModel>(),
            resolver.GetRequiredService<IFileViewerService>(),
            resolver.GetRequiredService<ISystemDialogService>()
        ));
    }

    private static IFilesPanelViewModel CreateFilesPanelViewModel(
        IReadonlyDependencyResolver resolver,
        string panelKey)
    {
        var observer = resolver.GetRequiredService<IFilePanelDirectoryObserver>();
        var directorySelectorViewModel = new DirectorySelectorViewModel(
            resolver.GetRequiredService<IFavouriteDirectoriesService>(),
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<ISuggestionsService>(),
            observer,
            resolver.GetRequiredService<ISuggestedPathViewModelFactory>()
        );
        var filesPanelStateService = new FilesPanelStateService(
            resolver.GetRequiredService<IUnitOfWorkFactory>(),
            panelKey
        );
        var tabsListViewModel = new TabsListViewModel(
            filesPanelStateService,
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<ITabViewModelFactory>(),
            resolver.GetRequiredService<IFilesOperationsMediator>(),
            resolver.GetRequiredService<IHomeDirectoryProvider>(),
            observer,
            resolver.GetRequiredService<TabsListConfiguration>(),
            deferDirectoryValidation: true
        );
        var filesPanelViewModel = new FilesPanelViewModel(
            resolver.GetRequiredService<IFileService>(),
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<INodesSelectionService>(),
            resolver.GetRequiredService<INodeService>(),
            resolver.GetRequiredService<IFileSystemNodeViewModelFactory>(),
            resolver.GetRequiredService<IFileSystemWatchingService>(),
            resolver.GetRequiredService<IApplicationDispatcher>(),
            resolver.GetRequiredService<IFileSizeFormatter>(),
            resolver.GetRequiredService<IFileSystemNodeViewModelComparerFactory>(),
            resolver.GetRequiredService<IRecursiveSearchService>(),
            observer,
            resolver.GetRequiredService<IPermissionsService>(),
            resolver.GetRequiredService<IDialogService>(),
            resolver.GetRequiredService<Microsoft.Extensions.Logging.ILogger>(),
            resolver.GetRequiredService<ISearchViewModel>(),
            tabsListViewModel,
            resolver.GetRequiredService<IOperationsViewModel>(),
            directorySelectorViewModel,
            resolver.GetRequiredService<IDragAndDropOperationsMediator>(),
            resolver.GetRequiredService<IClipboardOperationsViewModel>(),
            deferInitialization: true
        );

        return filesPanelViewModel;
    }

    private static void RegisterPlatformSpecificViewModels(IMutableDependencyResolver services, IReadonlyDependencyResolver resolver)
    {
        var platformService = resolver.GetRequiredService<IPlatformService>();
        var platform = platformService.GetPlatform();
        if (platform is Platform.MacOs)
        {
            RegisterMacViewModels(services, resolver);
        }
    }

    private static void RegisterMacViewModels(IMutableDependencyResolver services, IReadonlyDependencyResolver resolver)
    {
        services.RegisterLazySingleton(() => new MacDirectoryOpeningBehavior(
            resolver.GetRequiredService<FileOpeningBehavior>(),
            resolver.GetRequiredService<DirectoryOpeningBehavior>()
        ));
        services.RegisterLazySingleton<IFileSystemNodeViewModelFactory>(() => new FileSystemNodeViewModelFactory(
            resolver.GetRequiredService<FileOpeningBehavior>(),
            resolver.GetRequiredService<MacDirectoryOpeningBehavior>(),
            resolver.GetRequiredService<IFileSizeFormatter>(),
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<IFilesOperationsMediator>(),
            resolver.GetRequiredService<FilePropertiesBehavior>(),
            resolver.GetRequiredService<DirectoryPropertiesBehavior>(),
            resolver.GetRequiredService<IFileService>(),
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<IFileSystemNodeFacade>(),
            resolver.GetRequiredService<IFileTypeMapper>(),
            resolver.GetRequiredService<IShellIconsCacheService>(),
            resolver.GetRequiredService<IIconsSettingsService>()
        ));
    }
}