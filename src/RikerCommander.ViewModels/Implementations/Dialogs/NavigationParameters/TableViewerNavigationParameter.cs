using RikerCommander.Services.Abstractions.Models.Databases;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class TableViewerNavigationParameter : NavigationParameterBase
{
    public TableViewerNavigationParameter(string databasePath, DatabaseObjectInfo databaseObject)
    {
        DatabasePath = databasePath;
        DatabaseObject = databaseObject;
    }

    public string DatabasePath { get; }

    public DatabaseObjectInfo DatabaseObject { get; }
}
