using System.Linq;
using Avalonia.Controls;
using Avalonia.VisualTree;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.Ui.Tests.Extensions;
using RikerCommander.Views;
using RikerCommander.Views.Main.Controls;

namespace RikerCommander.Ui.Tests.Steps;

public static class SearchNodeStep
{
    public static void SearchNode(MainWindow window, string text)
    {
        var filesPanel = ActiveFilePanelProvider.GetActiveFilePanelView(window);
        var searchPanel = filesPanel
            .GetVisualDescendants()
            .OfType<SearchView>()
            .Single();
        var searchTextBox = searchPanel
            .GetVisualDescendants()
            .OfType<TextBox>()
            .Single();

        searchTextBox.SendText(text);
    }
}