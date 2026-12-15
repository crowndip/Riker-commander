using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using Moq;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.AdvancedSearch;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.ViewModels.Implementations;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Services.Interfaces;
using RikerCommander.Views.Dialogs;
using Xunit;

namespace RikerCommander.Ui.Tests.Flows.Dialogs;

public class FindFilesDialogViewFlow
{
    [Fact(DisplayName = "Find files dialog view is discoverable by the dialog service convention")]
    public void ViewAndViewModelAreDiscoverableByName()
    {
        var viewModelName = nameof(FindFilesDialogViewModel);
        var viewName = viewModelName.Replace("ViewModel", string.Empty);

        Assert.Single(typeof(ViewModelBase).Assembly.GetTypes(), t => t.Name == viewModelName);
        Assert.Single(typeof(FindFilesDialog).Assembly.GetTypes(), t => t.Name == viewName);
        Assert.True(typeof(DialogWindowBase<RikerCommander.ViewModels.Implementations.Dialogs.Results.FindFilesDialogResult>).IsAssignableFrom(typeof(FindFilesDialog)));
    }

    [Fact(DisplayName = "Find files dialog binds criteria, results and commands")]
    public async Task DialogBindsToViewModel()
    {
        AvaloniaApp.GetApp();
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            var viewModel = new FindFilesDialogViewModel(
                Mock.Of<IAdvancedSearchService>(), Mock.Of<IResourceOpeningService>(),
                Mock.Of<ISystemDialogService>())
            {
                RootDirectory = @"C:\data",
                NameMasks = "*.cs",
                ContentText = "needle"
            };
            var dialog = new FindFilesDialog {DataContext = viewModel};

            Assert.Equal(@"C:\data", dialog.FindControl<TextBox>("RootDirectoryTextBox")!.Text);
            Assert.Equal("*.cs", dialog.FindControl<TextBox>("NameMasksTextBox")!.Text);
            Assert.Equal("needle", dialog.FindControl<TextBox>("ContentTextBox")!.Text);
            var sqliteCheckBox = dialog.FindControl<CheckBox>("SearchSqliteDatabasesCheckBox")!;
            Assert.False(sqliteCheckBox.IsChecked);
            sqliteCheckBox.IsChecked = true;
            Assert.True(viewModel.SearchSqliteDatabases);
            viewModel.SearchSqliteDatabases = false;
            Assert.False(sqliteCheckBox.IsChecked);
            Assert.Contains(dialog.FindControl<DataGrid>("ResultsGrid")!.Columns, column => Equals(column.Header, "Table"));
            Assert.Same(viewModel.SearchCommand, dialog.FindControl<Button>("SearchButton")!.Command);
            Assert.Same(viewModel.ViewCommand, dialog.FindControl<Button>("ViewButton")!.Command);
            Assert.Same(viewModel.GoToCommand, dialog.FindControl<Button>("GoToButton")!.Command);
            Assert.Same(viewModel.ShowInPaneCommand, dialog.FindControl<Button>("ShowInPaneButton")!.Command);
            Assert.Same(viewModel.Results, dialog.FindControl<DataGrid>("ResultsGrid")!.ItemsSource);
            Assert.Same(viewModel.Issues, dialog.FindControl<ListBox>("IssuesList")!.ItemsSource);

            dialog.FindControl<TextBox>("MinSizeTextBox")!.Text = "42";
            Assert.Equal("42", viewModel.MinSize);
        });
    }
}
