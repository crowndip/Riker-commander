namespace RikerCommander.Services.Abstractions.Models.EventArgs;

public class FileCreatedEventArgs : FileEventArgsBase
{
    public FileCreatedEventArgs(string node)
        : base(node)
    {
    }
}