using System;
using System.Windows.Input;

namespace RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;

public interface IFileSystemNodeViewModel
{
    string FullPath { get; }

    string FullName { get; }

    DateTime LastModifiedDateTime { get; }

    string Name { get; set; }

    string Comment { get; set; }

    string CustomColumn1 { get; }

    string CustomColumn2 { get; }

    string CustomColumn3 { get; }

    string CustomColumn4 { get; }

    bool IsEditing { get; set; }

    bool IsCursor { get; set; }

    bool IsMarked { get; set; }

    ICommand OpenCommand { get; }

    ICommand OpenWithCommand { get; }

    ICommand RenameCommand { get; }

    ICommand RenameInDialogCommand { get; }

    ICommand ShowPropertiesCommand { get; }
}