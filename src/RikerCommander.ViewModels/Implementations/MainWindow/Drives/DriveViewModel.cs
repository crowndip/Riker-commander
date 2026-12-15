using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Drives;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Environment.Enums;
using RikerCommander.Services.Environment.Interfaces;
using RikerCommander.ViewModels.Interfaces.MainWindow.Drives;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.MainWindow.Drives;

public class DriveViewModel : ViewModelBase, IDriveViewModel, IMountedDriveViewModel
{
    private readonly IFileSizeFormatter _fileSizeFormatter;
    private readonly IPathService _pathService;
    private readonly IFilesOperationsMediator _filesOperationsMediator;
    private readonly IMountedDriveService _mountedDriveService;

    private string _name;
    private long _freeSpaceBytes;
    private long _totalSpaceBytes;
    private bool _hasSpaceInformation;

    public bool HasSpaceInformation
    {
        get => _hasSpaceInformation;
        set => this.RaiseAndSetIfChanged(ref _hasSpaceInformation, value);
    }

    public string RootDirectory { get; }

    public string Name
    {
        get => _name;
        set
        {
            _name = value;
            this.RaisePropertyChanged(nameof(DriveName));
        }
    }

    public long FreeSpaceBytes
    {
        get => _freeSpaceBytes;
        set
        {
            _freeSpaceBytes = value;
            this.RaisePropertyChanged(nameof(AvailableSizeAsNumber));
            this.RaisePropertyChanged(nameof(AvailableFormattedSize));
        }
    }

    public long TotalSpaceBytes
    {
        get => _totalSpaceBytes;
        set
        {
            _totalSpaceBytes = value;
            this.RaisePropertyChanged(nameof(TotalSizeAsNumber));
            this.RaisePropertyChanged(nameof(TotalFormattedSize));
        }
    }

    public string DriveName => _pathService.GetFileName(Name);

    public string AvailableSizeAsNumber => _fileSizeFormatter.GetSizeAsNumber(FreeSpaceBytes);

    public string AvailableFormattedSize => _fileSizeFormatter.GetFormattedSize(FreeSpaceBytes);

    public string TotalSizeAsNumber => _fileSizeFormatter.GetSizeAsNumber(TotalSpaceBytes);

    public string TotalFormattedSize => _fileSizeFormatter.GetFormattedSize(TotalSpaceBytes);

    public bool IsEjectAvailable { get; }

    public ICommand OpenCommand { get; }

    public ICommand UnmountCommand { get; }

    public ICommand EjectCommand { get; }

    public DriveViewModel(
        IFileSizeFormatter fileSizeFormatter,
        IPathService pathService,
        IFilesOperationsMediator filesOperationsMediator,
        IMountedDriveService mountedDriveService,
        IPlatformService platformService,
        DriveModel driveModel)
    {
        _fileSizeFormatter = fileSizeFormatter;
        _pathService = pathService;
        _filesOperationsMediator = filesOperationsMediator;
        _mountedDriveService = mountedDriveService;

        RootDirectory = driveModel.RootDirectory;
        Name = driveModel.Name;
        FreeSpaceBytes = driveModel.FreeSpaceBytes;
        TotalSpaceBytes = driveModel.TotalSpaceBytes;
        HasSpaceInformation = driveModel.HasSpaceInformation;
        IsEjectAvailable = CheckIfEjectAvailable(platformService);

        OpenCommand = ReactiveCommand.Create(Open);
        UnmountCommand = ReactiveCommand.Create(Unmount);
        EjectCommand = ReactiveCommand.CreateFromTask(EjectAsync);
    }

    private static bool CheckIfEjectAvailable(IPlatformService platformService) =>
        platformService.GetPlatform() switch
        {
            Platform.Linux => true,
            Platform.MacOs => true,
            _ => false
        };

    private void Open() =>
        _filesOperationsMediator.ActiveFilesPanelViewModel.CurrentDirectory = RootDirectory;

    private void Unmount() => _mountedDriveService.Unmount(RootDirectory);

    private Task EjectAsync() => _mountedDriveService.EjectAsync(RootDirectory);
}