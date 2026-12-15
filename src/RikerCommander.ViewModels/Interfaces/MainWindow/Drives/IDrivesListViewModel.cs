using System.Collections.Generic;
using System.Threading.Tasks;

namespace RikerCommander.ViewModels.Interfaces.MainWindow.Drives;

public interface IDrivesListViewModel
{
    Task InitializeAsync(IReadOnlyCollection<string> directories);

    void SetDirectories(IReadOnlyCollection<string> directories);
}