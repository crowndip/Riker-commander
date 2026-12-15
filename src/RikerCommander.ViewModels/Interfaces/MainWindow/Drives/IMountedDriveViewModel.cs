namespace RikerCommander.ViewModels.Interfaces.MainWindow.Drives;

public interface IMountedDriveViewModel
{
    string Name { get; set; }

    long FreeSpaceBytes { get; set; }

    long TotalSpaceBytes { get; set; }

    bool HasSpaceInformation { get; set; }
}