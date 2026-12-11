using System;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;

namespace RikerCommander.Views.Main.Controls;

public partial class SearchView : UserControl
{
    private ISearchViewModel ViewModel => (ISearchViewModel) DataContext;

    public SearchView()
    {
        global::Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(this);
    }

    protected override void OnInitialized()
    {
        base.OnInitialized();

        ViewModel.SearchSettingsChanged += ViewModelOnSearchSettingsChanged;
    }
    private void ViewModelOnSearchSettingsChanged(object sender, EventArgs e)
    {
        if (ViewModel.IsSearchEnabled)
        {
            var textBox = this.FindControl<TextBox>("SearchTextBox");

            textBox.Focus();
        }
    }
}