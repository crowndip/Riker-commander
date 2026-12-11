using System.Threading.Tasks;

namespace RikerCommander.ViewModels.Services.Interfaces;

public interface ISystemDialogService
{
    Task<string> GetDirectoryAsync(string initialDirectory = null);

    Task<string> GetFileAsync(string initialFile = null);

    Task<string> OpenFileAsync(string initialFile = null);
}