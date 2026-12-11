using System.Threading.Tasks;

namespace RikerCommander.ViewModels.Interfaces.Behaviors;

public interface IFileSystemNodePropertiesBehavior
{
    Task ShowPropertiesAsync(string directoryPath);
}