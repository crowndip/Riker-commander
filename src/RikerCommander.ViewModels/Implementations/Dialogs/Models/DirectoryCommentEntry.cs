namespace RikerCommander.ViewModels.Implementations.Dialogs.Models;

public sealed class DirectoryCommentEntry
{
    public string FullPath { get; }
    public string FullName { get; }
    public string Comment { get; set; }

    public DirectoryCommentEntry(string fullPath, string fullName, string comment)
    {
        FullPath = fullPath;
        FullName = fullName;
        Comment = comment;
    }
}
