using System.Threading.Tasks;

namespace RikerCommander.Services.Linux.Interfaces;

public interface IDriveNameService
{
    public Task<string> GetDriveNameAsync(string rootDirectory);
}