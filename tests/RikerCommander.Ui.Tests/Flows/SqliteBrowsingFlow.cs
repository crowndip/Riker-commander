using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Microsoft.Data.Sqlite;
using RikerCommander.Services.Abstractions.Models.Databases;
using RikerCommander.Services.Databases;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.Views.Dialogs;
using RikerCommander.Views.Main;
using Xunit;

namespace RikerCommander.Ui.Tests.Flows;

public class SqliteBrowsingFlow
{
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task SqliteDatabaseOpensReadOnlyInPaneAndF3ShowsTableContents(bool doubleClick, int panelIndex)
    {
        var window = AvaloniaApp.GetMainWindow();
        // Earlier flows share this window; start without leftover dialogs or overlays.
        foreach (var owned in window.OwnedWindows.ToArray())
        {
            owned.Close();
        }
        window.Activate();
        Assert.True(await WaitService.WaitForConditionAsync(() => window.IsEnabled && !window.OwnedWindows.Any()));
        var panel = window.GetVisualDescendants().OfType<FilesPanelView>().ElementAt(panelIndex);
        var owner = (IFilesPanelViewModel) panel.DataContext;
        var previousDirectory = owner.CurrentDirectory;
        var directory = Directory.CreateTempSubdirectory("riker-sqlite-browse-");
        var databasePath = Path.Combine(directory.FullName, "sample.db");
        CreateDatabase(databasePath);
        var hash = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(databasePath)));

        try
        {
            owner.CurrentDirectory = directory.FullName;
            owner.Activate();
            Assert.True(await WaitService.WaitForConditionAsync(() => !owner.IsLoading &&
                FindName(panel, databasePath) is not null));
            if (doubleClick)
            {
                Click(window, FindName(panel, databasePath), 2);
            }
            else
            {
                Click(window, FindName(panel, databasePath), 1);
                Assert.Equal(databasePath, owner.FocusedNode.FullPath);
                Keyboard.PressKey(window, Key.Enter);
            }

            Assert.True(await WaitService.WaitForConditionAsync(() => owner.VirtualPanel is {IsLoading: false}),
                $"SQLite panel: {owner.VirtualPanel?.StatusMessage ?? "closed"}; error: {owner.NavigationError}");
            var browser = Assert.IsType<SqlitePanelViewModel>(owner.VirtualPanel);
            Assert.Equal(new[] {"[..]", "Tables", "Views", "Indexes", "Triggers"},
                browser.Entries.Select(entry => entry.Name));
            Assert.Equal(directory.FullName, owner.CurrentDirectory);
            Assert.True(await WaitService.WaitForConditionAsync(() =>
                panel.GetVisualDescendants().OfType<SqlitePanelView>().Any()));
            window.UpdateLayout();
            var buttons = panel.GetVisualDescendants().OfType<VirtualPanelHost>().Single()
                .FindControl<ItemsControl>("ActionButtons").GetVisualDescendants().OfType<Button>()
                .Select(button => button.Content).ToArray();
            Assert.Equal(new object[] {"View [F3]", "Refresh [Ctrl+R]"}, buttons);

            var sqliteView = panel.GetVisualDescendants().OfType<SqlitePanelView>().Single();
            var grid = sqliteView.FindControl<DataGrid>("SqliteDataGrid");
            grid.SelectedItem = browser.Entries.Single(entry => entry.Name == "Tables");
            grid.Focus();
            Keyboard.PressKey(window, Key.Delete);
            Assert.Contains("read-only", browser.StatusMessage);
            if (doubleClick)
            {
                window.UpdateLayout();
                Click(window, sqliteView.GetVisualDescendants().OfType<TextBlock>()
                    .First(text => text.Text == "Tables" && text.DataContext is SqlitePanelEntry), 2);
            }
            else
            {
                Keyboard.PressKey(window, Key.Enter);
            }
            Assert.Equal(new[] {"[..]", "people"}, browser.Entries.Select(entry => entry.Name));
            Assert.Equal(databasePath + Path.DirectorySeparatorChar + "Tables", browser.DisplayPath);

            grid.SelectedItem = browser.Entries[1];
            Keyboard.PressKey(window, Key.Enter);
            Assert.Equal(new[] {"[..]", "people"}, browser.Entries.Select(entry => entry.Name));
            Assert.Contains("F3", browser.StatusMessage);

            Keyboard.PressKey(window, Key.F3);
            Assert.True(await WaitService.WaitForConditionAsync(() =>
                window.OwnedWindows.OfType<TableViewerDialog>().Any()));
            var dialog = window.OwnedWindows.OfType<TableViewerDialog>().Single();
            var viewer = (TableViewerDialogViewModel) dialog.DataContext;
            Assert.True(await WaitService.WaitForConditionAsync(() => !viewer.IsBusy && viewer.Rows.Count == 2),
                viewer.StatusMessage);
            dialog.UpdateLayout();
            var rowsGrid = dialog.FindControl<DataGrid>("RowsDataGrid");
            Assert.Equal(new object[] {"id", "name"}, rowsGrid.Columns.Select(column => column.Header));
            Assert.True(await WaitService.WaitForConditionAsync(() =>
            {
                dialog.UpdateLayout();
                var texts = rowsGrid.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text).ToArray();
                return texts.Contains("Ann") && texts.Contains("NULL");
            }));
            Assert.Contains("read-only", viewer.StatusMessage);
            viewer.CloseCommand.Execute(null);
            Assert.True(await WaitService.WaitForConditionAsync(() =>
                !window.OwnedWindows.OfType<TableViewerDialog>().Any()));

            Assert.Same(browser, owner.VirtualPanel);
            grid.Focus();
            Keyboard.PressKey(window, Key.Back);
            Assert.Equal("Tables", browser.SelectedEntry?.Name);
            Keyboard.PressKey(window, Key.Escape);
            Assert.Null(owner.VirtualPanel);
            Assert.Equal(directory.FullName, owner.CurrentDirectory);
            Assert.Equal(new[] {databasePath}, Directory.GetFiles(directory.FullName));
            Assert.Equal(hash, Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(databasePath))));
        }
        finally
        {
            foreach (var owned in window.OwnedWindows.OfType<TableViewerDialog>().ToArray())
            {
                owned.Close();
            }
            owner.VirtualPanel = null;
            owner.CurrentDirectory = previousDirectory;
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task SqliteViewerCanResizeMaximizeAndRestoreWithoutChangingOtherDialogs()
    {
        AvaloniaApp.GetApp();
        var owner = new Window {Width = 1400, Height = 1000};
        using var dialog = new TableViewerDialog
        {
            DataContext = new TableViewerDialogViewModel(new SqliteDatabaseService())
        };
        var fixedDialog = new TextInputDialog {DataContext = new TextInputDialogViewModel()};
        try
        {
            owner.Show();
            dialog.Show(owner);
            Assert.True(dialog.CanResize);
            Assert.True(dialog.CanMaximize);
            Assert.Equal(700, dialog.MinWidth);
            Assert.Equal(420, dialog.MinHeight);
            Assert.True(double.IsPositiveInfinity(dialog.MaxWidth));
            Assert.True(double.IsPositiveInfinity(dialog.MaxHeight));
            var tabs = dialog.FindControl<TabControl>("ViewerTabs");
            dialog.UpdateLayout();
            var initialContentSize = tabs.Bounds.Size;

            dialog.Width = 1250;
            dialog.Height = 900;
            Assert.True(await WaitService.WaitForConditionAsync(() =>
                dialog.ClientSize.Width == 1250 && dialog.ClientSize.Height == 900));
            dialog.UpdateLayout();
            Assert.True(tabs.Bounds.Width > initialContentSize.Width);
            Assert.True(tabs.Bounds.Height > initialContentSize.Height);

            dialog.WindowState = WindowState.Maximized;
            Assert.True(await WaitService.WaitForConditionAsync(() => dialog.WindowState == WindowState.Maximized));
            dialog.WindowState = WindowState.Normal;
            Assert.True(await WaitService.WaitForConditionAsync(() => dialog.WindowState == WindowState.Normal));
            dialog.Width = 800;
            dialog.Height = 500;
            Assert.True(await WaitService.WaitForConditionAsync(() =>
                dialog.ClientSize.Width == 800 && dialog.ClientSize.Height == 500));

            fixedDialog.Show(owner);
            Assert.Equal(fixedDialog.Width, fixedDialog.MinWidth);
            Assert.Equal(fixedDialog.Width, fixedDialog.MaxWidth);
            Assert.Equal(fixedDialog.Height, fixedDialog.MinHeight);
            Assert.Equal(fixedDialog.Height, fixedDialog.MaxHeight);
        }
        finally
        {
            fixedDialog.Close();
            dialog.Close();
            owner.Close();
        }
    }

    [Fact]
    public async Task ClickingColumnHeadersSortsWholeTableBeforePagingAndPreservesColumnLayout()
    {
        AvaloniaApp.GetApp();
        var directory = Directory.CreateTempSubdirectory("riker-sqlite-sort-");
        var path = Path.Combine(directory.FullName, "numbers.db");
        using (var connection = new SqliteConnection($"Data Source={path};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE numbers(id INTEGER PRIMARY KEY, value INTEGER);
                WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i+1 FROM n WHERE i < 451)
                INSERT INTO numbers(id, value) SELECT i, 452-i FROM n;
                """;
            command.ExecuteNonQuery();
        }
        var before = File.ReadAllBytes(path);
        using var viewer = new TableViewerDialogViewModel(new SqliteDatabaseService());
        var owner = new Window {Width = 1100, Height = 800};
        using var dialog = new TableViewerDialog {DataContext = viewer};
        try
        {
            owner.Show();
            dialog.Show(owner);
            await viewer.ActivateAsync(new TableViewerNavigationParameter(path,
                new DatabaseObjectInfo("numbers", DatabaseObjectKind.Table, "numbers", "CREATE TABLE numbers(id, value)")));
            Assert.Equal("451", viewer.Rows[0][1]);
            var grid = dialog.FindControl<DataGrid>("RowsDataGrid");
            var valueColumn = grid.Columns[1];
            valueColumn.Width = new DataGridLength(180);
            valueColumn.DisplayIndex = 0;
            dialog.UpdateLayout();
            ClickHeader("value");
            Assert.True(await WaitService.WaitForConditionAsync(() => !viewer.IsBusy && viewer.SortColumnIndex == 1));
            Assert.Equal(Enumerable.Range(1, 200).Select(i => i.ToString()), viewer.Rows.Select(row => row[1]));
            Assert.Equal("value [ASC]", valueColumn.Header);

            viewer.NextPageCommand.Execute(null);
            Assert.True(await WaitService.WaitForConditionAsync(() => !viewer.IsBusy && viewer.HasPreviousPage));
            Assert.Equal(Enumerable.Range(201, 200).Select(i => i.ToString()), viewer.Rows.Select(row => row[1]));
            Assert.Same(valueColumn, grid.Columns[1]);
            Assert.Equal(0, valueColumn.DisplayIndex);
            Assert.Equal(180, valueColumn.Width.Value);
            ClickHeader("value [ASC]");
            Assert.True(await WaitService.WaitForConditionAsync(() => !viewer.IsBusy && viewer.IsSortDescending));
            Assert.False(viewer.HasPreviousPage);
            Assert.Equal(Enumerable.Range(252, 200).Reverse().Select(i => i.ToString()), viewer.Rows.Select(row => row[1]));
            Assert.Equal("value [DESC]", valueColumn.Header);
            viewer.NextPageCommand.Execute(null);
            Assert.True(await WaitService.WaitForConditionAsync(() => !viewer.IsBusy && viewer.HasPreviousPage));
            Assert.Equal(Enumerable.Range(52, 200).Reverse().Select(i => i.ToString()), viewer.Rows.Select(row => row[1]));

            ClickHeader("id");
            Assert.True(await WaitService.WaitForConditionAsync(() => !viewer.IsBusy && viewer.SortColumnIndex == 0));
            Assert.False(viewer.IsSortDescending);
            Assert.Equal(Enumerable.Range(1, 200).Select(i => i.ToString()), viewer.Rows.Select(row => row[0]));
            Assert.Equal("value", valueColumn.Header);
            Assert.Equal("id [ASC]", grid.Columns[0].Header);
            Assert.Equal(before, File.ReadAllBytes(path));

            void ClickHeader(string name)
            {
                dialog.UpdateLayout();
                var header = grid.GetVisualDescendants().OfType<DataGridColumnHeader>()
                    .Single(item => Equals(item.Content, name));
                var point = header.TranslatePoint(new Point(header.Bounds.Width / 2, header.Bounds.Height / 2), dialog);
                Assert.True(point.HasValue);
                dialog.MouseDown(point.Value, MouseButton.Left);
                dialog.MouseUp(point.Value, MouseButton.Left);
            }
        }
        finally
        {
            dialog.Close();
            owner.Close();
            directory.Delete(true);
        }
    }

    private static void CreateDatabase(string path)
    {
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE people (id INTEGER PRIMARY KEY, name TEXT);" +
                              "INSERT INTO people (name) VALUES ('Ann'), (NULL);";
        command.ExecuteNonQuery();
    }

    private static TextBlock FindName(FilesPanelView panel, string path) => panel.GetVisualDescendants()
        .OfType<TextBlock>().FirstOrDefault(text => text.Name == "NameTextBlock" &&
            text.DataContext is IFileSystemNodeViewModel node && node.FullPath == path);

    private static void Click(TopLevel window, Control target, int count)
    {
        window.UpdateLayout();
        var point = target.TranslatePoint(new Point(4, target.Bounds.Height / 2), window);
        Assert.True(point.HasValue);
        for (var index = 0; index < count; index++)
        {
            window.MouseDown(point.Value, MouseButton.Left);
            window.MouseUp(point.Value, MouseButton.Left);
        }
    }
}
