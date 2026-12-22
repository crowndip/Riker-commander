using System;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.Configuration;
using RikerCommander.DataAccess.UnitOfWork;
using RikerCommander.Services;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.AdvancedSearch;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Databases;
using RikerCommander.Services.Abstractions.Drives;
using RikerCommander.Services.Abstractions.Operations;
using RikerCommander.Services.Abstractions.RecursiveSearch;
using RikerCommander.Services.AllPlatforms;
using RikerCommander.Services.Archive;
using RikerCommander.Services.Archives;
using RikerCommander.Services.Behaviors;
using RikerCommander.Services.Configuration;
using RikerCommander.Services.Databases;
using RikerCommander.Services.Drives;
using RikerCommander.Services.Environment.Enums;
using RikerCommander.Services.Environment.Implementations;
using RikerCommander.Services.Environment.Interfaces;
using RikerCommander.Services.FileSystemWatcher.Interfaces;
using RikerCommander.Services.Implementations;
using RikerCommander.Services.Linux;
using RikerCommander.Services.Linux.Builders;
using RikerCommander.Services.Linux.Implementations;
using RikerCommander.Services.Linux.Interfaces;
using RikerCommander.Services.Linux.Interfaces.Builders;
using RikerCommander.Services.Mac;
using RikerCommander.Services.Mac.Configuration;
using RikerCommander.Services.Mac.Interfaces;
using RikerCommander.Services.Operations;
using RikerCommander.Services.RecursiveSearch;
using RikerCommander.Services.Windows;
using RikerCommander.Services.Windows.Builders;
using RikerCommander.Services.Windows.Interfaces;
using RikerCommander.Services.Windows.WinApi;
using RikerCommander.ViewModels.Services.Interfaces;
using Splat;
using ILogger = Microsoft.Extensions.Logging.ILogger;
using LinuxUnmountedDrivesConfiguration = RikerCommander.Services.Linux.Configuration.UnmountedDrivesConfiguration;
using MacUnmountedDrivesConfiguration = RikerCommander.Services.Mac.Configuration.UnmountedDrivesConfiguration;

namespace RikerCommander.DependencyInjection;

public static class ServicesBootstrapper
{
    public static void RegisterServices(IMutableDependencyResolver services, IReadonlyDependencyResolver resolver)
    {
        RegisterCommonServices(services, resolver);
        RegisterPlatformSpecificServices(services, resolver);
    }

    private static void RegisterCommonServices(IMutableDependencyResolver services, IReadonlyDependencyResolver resolver)
    {
        services.RegisterLazySingleton<IEmailComposerService>(() => new EmailComposerService());
        services.Register<IAdvancedSearchService>(() => new RikerCommander.Services.Archives.AdvancedSearch.AdvancedSearchService(
            resolver.GetRequiredService<ISqliteDatabaseService>(),
            resolver.GetRequiredService<IArchiveTypeMapper>()));
        services.RegisterLazySingleton<IArchiveProcessorFactory>(() => new ArchiveProcessorFactory(
            resolver.GetRequiredService<IFileService>(),
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<IFileNameGenerationService>(),
            resolver.GetRequiredService<IPathService>()
        ));
        services.Register<ICreateArchiveStateService>(() => new CreateArchiveStateService(
            resolver.GetRequiredService<IUnitOfWorkFactory>()
        ));
        services.RegisterLazySingleton<IArchiveTypeMapper>(() => new ArchiveTypeMapper(
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<ArchiveTypeMapperConfiguration>()
        ));
        services.RegisterLazySingleton<INodeService>(() => new NodeService(
            resolver.GetRequiredService<IFileService>(),
            resolver.GetRequiredService<IDirectoryService>()
        ));
        services.RegisterLazySingleton<IPermissionsService>(() => new PermissionsService(
            resolver.GetRequiredService<IEnvironmentDirectoryService>()
        ));
        services.RegisterLazySingleton<IArchiveService>(() => new ArchiveService(
            resolver.GetRequiredService<IArchiveTypeMapper>(),
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<IOperationsService>(),
            resolver.GetRequiredService<IFileNameGenerationService>(),
            resolver.GetRequiredService<IArchiveProcessorFactory>()
        ));
        services.RegisterLazySingleton<IFileService>(() => new FileService(
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<IEnvironmentFileService>(),
            resolver.GetRequiredService<ILogger>()
        ));
        services.RegisterLazySingleton<ISuggestionsService>(() => new SuggestionsService(
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<IFavouriteDirectoriesService>(),
            resolver.GetRequiredService<SuggestionsConfiguration>()
        ));
        services.RegisterLazySingleton<IDateTimeProvider>(() => new DateTimeProvider());
        services.RegisterLazySingleton<IFileTypeMapper>(() => new FileTypeMapper(
            resolver.GetRequiredService<FileTypeMapperConfiguration>()
        ));
        services.RegisterLazySingleton<IFavouriteDirectoriesService>(() => new FavouriteDirectoriesService(
            resolver.GetRequiredService<IUnitOfWorkFactory>(),
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<IHomeDirectoryProvider>()
        ));
        services.RegisterLazySingleton<IDrivesUpdateService>(() => new DrivesUpdateService(
            resolver.GetRequiredService<IMountedDriveService>(),
            resolver.GetRequiredService<IUnmountedDriveService>(),
            resolver.GetRequiredService<ILogger>(),
            resolver.GetRequiredService<DriveServiceConfiguration>()
        ));
        services.RegisterLazySingleton<IOperationsFactory>(() => new OperationsFactory(
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<IFileService>(),
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<IFileNameGenerationService>(),
            resolver.GetRequiredService<ILogger>(),
            resolver.GetRequiredService<IArchiveProcessorFactory>()
        ));
        services.RegisterLazySingleton<INodesSelectionService>(() => new NodesSelectionService());
        services.RegisterLazySingleton<IOperationsService>(() => new OperationsService(
            resolver.GetRequiredService<IOperationsFactory>(),
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<IResourceOpeningService>(),
            resolver.GetRequiredService<IFileService>(),
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<IOperationsStateService>(),
            resolver.GetRequiredService<ITransferQueueService>()
        ));
        services.RegisterLazySingleton<IDirectoryService>(() => new DirectoryService(
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<IEnvironmentDirectoryService>(),
            resolver.GetRequiredService<IEnvironmentFileService>(),
            resolver.GetRequiredService<ILogger>()
        ));
        services.Register<IFileSystemWatchingService>(() => new FileSystemWatchingService(
            resolver.GetRequiredService<IFileSystemWatcherFactory>()
        ));
        services.RegisterLazySingleton(() => new FileOpeningBehavior(
            resolver.GetRequiredService<IResourceOpeningService>()
        ));
        services.RegisterLazySingleton(() => new DirectoryOpeningBehavior(
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<IResourceOpeningService>()
        ));
        services.RegisterLazySingleton<ILocalizationService>(() => new LocalizationService(
            resolver.GetRequiredService<IUnitOfWorkFactory>()
        ));
        services.RegisterLazySingleton<IThemeService>(() => new ThemeService(
            resolver.GetRequiredService<IUnitOfWorkFactory>(),
            resolver.GetRequiredService<DefaultThemeConfiguration>()
        ));
        services.RegisterLazySingleton<IFileSizeFormatter>(() => new FileSizeFormatter());
        services.RegisterLazySingleton<IPathService>(() => new PathService(
            resolver.GetRequiredService<IEnvironmentPathService>()
        ));
        services.RegisterLazySingleton<IDialogService>(() => new DialogService(
            resolver.GetRequiredService<IMainWindowProvider>()
        ));
        services.RegisterLazySingleton<ISystemDialogService>(() => new SystemDialogService(
            resolver.GetRequiredService<IMainWindowProvider>()
        ));
        services.RegisterLazySingleton<IResourceProvider>(() => new ResourceProvider());
        services.RegisterLazySingleton<ILanguageManager>(() => new LanguageManager(
            resolver.GetRequiredService<LanguagesConfiguration>()
        ));
        services.RegisterLazySingleton<IOperationsStateService>(() => new OperationsStateService());
        services.RegisterLazySingleton<ITransferQueueService>(() => new PersistentTransferQueueService(
            resolver.GetRequiredService<IOperationsFactory>(),
            resolver.GetRequiredService<IOperationsStateService>(),
            resolver.GetRequiredService<ILogger>()
        ));
        services.RegisterLazySingleton<IFileNameGenerationService>(() => new FileNameGenerationService(
            resolver.GetRequiredService<INodeService>(),
            resolver.GetRequiredService<IPathService>()
        ));
        services.RegisterLazySingleton<IMultiRenameService>(() => new MultiRenameService(
            resolver.GetRequiredService<IFileService>(),
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<IPathService>()
        ));
        services.RegisterLazySingleton<IMultiRenamePresetService>(() => new MultiRenamePresetService());
        services.RegisterLazySingleton<IChecksumService>(() => new ChecksumService(
            resolver.GetRequiredService<IFileService>()
        ));
        services.RegisterLazySingleton<IFileViewerService>(() => new FileViewerService(
            resolver.GetRequiredService<IFileService>()
        ));
        services.RegisterLazySingleton<ISqliteDatabaseService>(() => new SqliteDatabaseService());
        services.RegisterLazySingleton<ITextEditorService>(() => new TextEditorService(
            resolver.GetRequiredService<IUnitOfWorkFactory>(),
            resolver.GetRequiredService<IPlatformService>(),
            resolver.GetRequiredService<IFileService>()
        ));
        services.RegisterLazySingleton<IOpenWithApplicationService>(() => new OpenWithApplicationService(
            resolver.GetRequiredService<IUnitOfWorkFactory>()
        ));
        services.RegisterLazySingleton<IRecursiveSearchResultFactory>(() => new RecursiveSearchResultFactory());
        services.RegisterLazySingleton<IRecursiveSearchService>(() => new RecursiveSearchService(
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<IFileService>(),
            resolver.GetRequiredService<IRecursiveSearchResultFactory>(),
            resolver.GetRequiredService<ILogger>()
        ));

        services.RegisterLazySingleton<IIconsSettingsService>(() => new IconsSettingsService(
            resolver.GetRequiredService<IUnitOfWorkFactory>(),
            resolver.GetRequiredService<IPlatformService>()
        ));

        services.RegisterLazySingleton<IAppearanceSettingsService>(() => new AppearanceSettingsService(
           resolver.GetRequiredService<IUnitOfWorkFactory>()
       ));
    }

    private static void RegisterPlatformSpecificServices(IMutableDependencyResolver services, IReadonlyDependencyResolver resolver)
    {
        var platformService = resolver.GetRequiredService<IPlatformService>();
        var platform = platformService.GetPlatform();

        switch (platform)
        {
            case Platform.Linux:
                RegisterLinuxServices(services, resolver);
                break;
            case Platform.MacOs:
                RegisterMacServices(services, resolver);
                break;
            case Platform.Windows:
                RegisterWindowsServices(services, resolver);
                break;
            case Platform.Unknown:
                throw new InvalidOperationException("Unsupported platform");
            default:
                throw new ArgumentOutOfRangeException(nameof(platform));
        }
    }

    private static void RegisterLinuxServices(IMutableDependencyResolver services, IReadonlyDependencyResolver resolver)
    {
        services.RegisterLazySingleton<ILinuxRemovedFileMetadataBuilderFactory>(() => new LinuxRemovedFileMetadataBuilderFactory());
        services.RegisterLazySingleton<IUnmountedDriveService>(() => new LinuxUnmountedDriveService(
            resolver.GetRequiredService<IProcessService>(),
            resolver.GetRequiredService<IEnvironmentService>(),
            resolver.GetRequiredService<LinuxUnmountedDrivesConfiguration>()
        ));
        services.RegisterLazySingleton<IClipboardOperationsService>(() => new UnixClipboardOperationsService(
            resolver.GetRequiredService<IClipboardService>(),
            resolver.GetRequiredService<IOperationsService>(),
            resolver.GetRequiredService<IEnvironmentService>()
        ));
        services.RegisterLazySingleton<ITrashCanService>(() => new LinuxTrashCanService(
            resolver.GetRequiredService<IMountedDriveService>(),
            resolver.GetRequiredService<IOperationsService>(),
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<IFileService>(),
            resolver.GetRequiredService<IEnvironmentService>(),
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<INodeService>(),
            resolver.GetRequiredService<IDateTimeProvider>(),
            resolver.GetRequiredService<ILinuxRemovedFileMetadataBuilderFactory>(),
            resolver.GetRequiredService<IHomeDirectoryProvider>()
        ));
        services.RegisterLazySingleton<IHomeDirectoryProvider>(() => new UnixHomeDirectoryProvider(
            resolver.GetRequiredService<IEnvironmentService>()
        ));
        services.RegisterLazySingleton<IDriveNameService>(() => new DriveNameService(
            resolver.GetRequiredService<IProcessService>(),
            resolver.GetRequiredService<IEnvironmentService>()
        ));
        services.RegisterLazySingleton<IDesktopEnvironmentService>(() => new DesktopEnvironmentService(
            resolver.GetRequiredService<IEnvironmentService>()
        ));
        services.RegisterLazySingleton<IShellCommandWrappingService>(() => new ShellCommandWrappingService());
        services.RegisterLazySingleton<IResourceOpeningService>(() => new ResourceOpeningServiceOpenWith(
            new LinuxResourceOpeningService(
                resolver.GetRequiredService<IProcessService>(),
                resolver.GetRequiredService<IShellCommandWrappingService>(),
                resolver.GetRequiredService<IDesktopEnvironmentService>()),
            resolver.GetRequiredService<IOpenWithApplicationService>(),
            resolver.GetRequiredService<IPathService>()
        ));
        services.RegisterLazySingleton<ITerminalService>(() => new LinuxTerminalService(
            resolver.GetRequiredService<IProcessService>(),
            resolver.GetRequiredService<IUnitOfWorkFactory>(),
            resolver.GetRequiredService<IDesktopEnvironmentService>(),
            resolver.GetRequiredService<IShellCommandWrappingService>()
        ));
        services.RegisterLazySingleton<IMimeTypesReader>(() => new MimeTypesReader());
        services.RegisterLazySingleton<IIniReader>(() => new IniReader());
        services.RegisterLazySingleton<IApplicationService>(() => new LinuxApplicationService(
            resolver.GetRequiredService<IFileService>(),
            resolver.GetRequiredService<IDirectoryService>(),
            resolver.GetRequiredService<IHomeDirectoryProvider>(),
            resolver.GetRequiredService<IIniReader>(),
            resolver.GetRequiredService<IRegexService>(),
            resolver.GetRequiredService<IMimeTypesReader>(),
            resolver.GetRequiredService<IPathService>()
        ));
        services.RegisterLazySingleton<IMountedDriveService>(() => new LinuxMountedDriveService(
            resolver.GetRequiredService<IEnvironmentDriveService>(),
            resolver.GetRequiredService<IProcessService>(),
            resolver.GetRequiredService<IDriveNameService>(),
            resolver.GetRequiredService<ILogger>()
        ));
    }

    private static void RegisterMacServices(IMutableDependencyResolver services, IReadonlyDependencyResolver resolver)
    {
        services.RegisterLazySingleton<IUnmountedDriveService>(() => new MacUnmountedDriveService(
            resolver.GetRequiredService<IProcessService>(),
            resolver.GetRequiredService<IEnvironmentService>(),
            resolver.GetRequiredService<MacUnmountedDrivesConfiguration>()
        ));
        services.RegisterLazySingleton<IClipboardOperationsService>(() => new UnixClipboardOperationsService(
            resolver.GetRequiredService<IClipboardService>(),
            resolver.GetRequiredService<IOperationsService>(),
            resolver.GetRequiredService<IEnvironmentService>()
        ));
        services.RegisterLazySingleton<ITrashCanService>(() => new MacTrashCanService(
            resolver.GetRequiredService<IMountedDriveService>(),
            resolver.GetRequiredService<IOperationsService>(),
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<INodeService>(),
            resolver.GetRequiredService<IHomeDirectoryProvider>()
        ));
        services.RegisterLazySingleton<IResourceOpeningService>(() => new ResourceOpeningServiceOpenWith(
            new MacResourceOpeningService(resolver.GetRequiredService<IProcessService>()),
            resolver.GetRequiredService<IOpenWithApplicationService>(),
            resolver.GetRequiredService<IPathService>()
        ));
        services.RegisterLazySingleton<IHomeDirectoryProvider>(() => new UnixHomeDirectoryProvider(
            resolver.GetRequiredService<IEnvironmentService>()
        ));
        services.RegisterLazySingleton<ITerminalService>(() => new MacTerminalService(
            resolver.GetRequiredService<IProcessService>(),
            resolver.GetRequiredService<IUnitOfWorkFactory>()
        ));
        services.Register<IApplicationsListLoader>(() => new MacApplicationsListLoader(
            resolver.GetRequiredService<IDirectoryService>()
        ));
        services.Register<IApplicationsAssociationsLoader>(() => new MacApplicationsAssociationsLoader(
            resolver.GetRequiredService<IProcessService>(),
            resolver.GetRequiredService<UtiToExtensionsMappingConfiguration>()
        ));
        services.RegisterLazySingleton<IApplicationService>(() => new MacApplicationService(
            resolver.GetRequiredService<IApplicationsListLoader>(),
            resolver.GetRequiredService<IApplicationsAssociationsLoader>()
        ));
        services.RegisterLazySingleton<IMountedDriveService>(() => new MacMountedDriveService(
            resolver.GetRequiredService<IEnvironmentDriveService>(),
            resolver.GetRequiredService<IProcessService>()
        ));
    }

    private static void RegisterWindowsServices(IMutableDependencyResolver services, IReadonlyDependencyResolver resolver)
    {
#pragma warning disable CA1416
        services.RegisterLazySingleton<IWindowsRemovedFileMetadataBuilderFactory>(() => new WindowsRemovedFileMetadataBuilderFactory());
        services.RegisterLazySingleton<IWindowsTrashCanNodeNameGenerator>(() => new WindowsTrashCanNodeNameGenerator());
        services.RegisterLazySingleton<IHomeDirectoryProvider>(() => new WindowsHomeDirectoryProvider(
            resolver.GetRequiredService<IEnvironmentService>()
        ));
        services.RegisterLazySingleton<IClipboardOperationsService>(() => new WindowsClipboardOperationsService(
            resolver.GetRequiredService<IClipboardService>(),
            resolver.GetRequiredService<IOperationsService>()
        ));
        services.RegisterLazySingleton<IUnmountedDriveService>(() => new WindowsUnmountedDriveService());
        services.RegisterLazySingleton<ITrashCanService>(() => new WindowsTrashCanService(
            resolver.GetRequiredService<IMountedDriveService>(),
            resolver.GetRequiredService<IOperationsService>(),
            resolver.GetRequiredService<IPathService>(),
            resolver.GetRequiredService<IFileService>(),
            resolver.GetRequiredService<IDateTimeProvider>(),
            resolver.GetRequiredService<IProcessService>(),
            resolver.GetRequiredService<IWindowsRemovedFileMetadataBuilderFactory>(),
            resolver.GetRequiredService<IWindowsTrashCanNodeNameGenerator>()
        ));
        services.RegisterLazySingleton<IResourceOpeningService>(() => new ResourceOpeningServiceOpenWith(
            new WindowsResourceOpeningService(
                resolver.GetRequiredService<IProcessService>()
            ),
            resolver.GetRequiredService<IOpenWithApplicationService>(),
            resolver.GetRequiredService<IPathService>()
        ));
        services.RegisterLazySingleton<ITerminalService>(() => new WindowsTerminalService(
            resolver.GetRequiredService<IProcessService>(),
            resolver.GetRequiredService<IUnitOfWorkFactory>()
        ));
        services.RegisterLazySingleton<IApplicationService>(() => new WindowsApplicationService(
            resolver.GetRequiredService<IEnvironmentService>(),
            resolver.GetRequiredService<IRegexService>(),
            resolver.GetRequiredService<IApplicationInfoProvider>(),
            resolver.GetRequiredService<IRegistryService>()
        ));
        services.RegisterLazySingleton<IApplicationInfoProvider>(() => new WindowsApplicationInfoProvider());
        services.RegisterLazySingleton<IRegistryService>(() => new WindowsRegistryService());
        services.RegisterLazySingleton<IMountedDriveService>(() => new WindowsMountedDriveService(
            resolver.GetRequiredService<IEnvironmentDriveService>(),
            resolver.GetRequiredService<IProcessService>()
        ));
#pragma warning restore CA1416
    }
}