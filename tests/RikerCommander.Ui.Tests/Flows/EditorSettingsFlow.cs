using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using LiteDB;
using Moq;
using RikerCommander.DataAccess.Models;
using RikerCommander.Services.Abstractions;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.ViewModels.Implementations;
using RikerCommander.ViewModels.Implementations.Menu;
using RikerCommander.ViewModels.Implementations.Settings;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.Views.Dialogs.Settings;
using RikerCommander.Views.Main;
using Xunit;

namespace RikerCommander.Ui.Tests.Flows;

public class EditorSettingsFlow
{
    [Fact]
    public void ViewerEditorAndAssociationHaveDistinctBindingsInBothScopes()
    {
        var window = AvaloniaApp.GetMainWindow();
        var main = (MainWindowViewModel) window.DataContext;
        var view = Assert.Single(window.KeyBindings, binding => binding.Gesture.Equals(new KeyGesture(Key.F3)));
        Assert.Same(main.MenuViewModel.MenuCommand, view.Command);
        Assert.Equal(MenuCommandIds.View, view.CommandParameter);
        Assert.Same(main.OperationsViewModel.OpenInDefaultEditorCommand,
            Assert.Single(window.KeyBindings, binding => binding.Gesture.Equals(new KeyGesture(Key.F4))).Command);
        Assert.Same(main.OperationsViewModel.OpenInAssociatedApplicationCommand,
            Assert.Single(window.KeyBindings, binding => binding.Gesture.Equals(new KeyGesture(Key.F4, KeyModifiers.Shift))).Command);

        var panels = window.GetVisualDescendants().OfType<FilesPanelView>().ToArray();
        Assert.Equal(2, panels.Length);
        foreach (var panel in panels)
        {
            var model = (IFilesPanelViewModel) panel.DataContext;
            var grid = panel.FindControl<DataGrid>("FilesDataGrid");
            Assert.Same(model.ViewFileCommand,
                Assert.Single(grid.KeyBindings, binding => binding.Gesture.Equals(new KeyGesture(Key.F3))).Command);
            Assert.Same(model.OperationsViewModel.OpenInDefaultEditorCommand,
                Assert.Single(grid.KeyBindings, binding => binding.Gesture.Equals(new KeyGesture(Key.F4))).Command);
            Assert.Same(model.OperationsViewModel.OpenInAssociatedApplicationCommand,
                Assert.Single(grid.KeyBindings, binding => binding.Gesture.Equals(new KeyGesture(Key.F4, KeyModifiers.Shift))).Command);
        }
    }

    [Fact]
    public void EditorSettingsViewBindsDefaultAndExtensionRowsAndAddRemoveActions()
    {
        var service = new Mock<ITextEditorService>();
        service.Setup(editor => editor.GetExecutable()).Returns("default-editor");
        service.Setup(editor => editor.GetExtensionEditors()).Returns(new Dictionary<string, string>
        {
            [".xml"] = "xml-editor"
        });
        var model = new EditorSettingsViewModel(service.Object);
        model.Activate();
        var view = new EditorSettingsView { DataContext = model };
        var window = new Window { Content = view, Width = 700, Height = 500 };
        try
        {
            window.Show();
            window.UpdateLayout();
            var grid = view.GetVisualDescendants().OfType<DataGrid>().Single();
            Assert.Same(model.ExtensionEditors, grid.ItemsSource);
            Assert.Equal(2, grid.Columns.Count);
            var defaultEditor = view.GetVisualDescendants().OfType<TextBox>()
                .Single(box => box.Classes.Contains("settingsTextBox"));
            Assert.Equal("default-editor", defaultEditor.Text);
            defaultEditor.Text = "new-default";
            Assert.Equal("new-default", model.EditorExecutable);
            var buttons = view.GetVisualDescendants().OfType<Button>().ToArray();

            buttons.Single(button => Equals(button.Content, "Add")).Command.Execute(null);
            Assert.Equal(2, model.ExtensionEditors.Count);
            Assert.Same(model.SelectedEditor, grid.SelectedItem);
            model.SelectedEditor.Extension = ".txt";
            model.SelectedEditor.Executable = "text-editor";
            model.SaveChanges();
            service.Verify(editor => editor.SaveSettings("new-default",
                It.Is<IReadOnlyDictionary<string, string>>(editors =>
                    editors.Count == 2 && editors[".xml"] == "xml-editor" && editors[".txt"] == "text-editor")), Times.Once);
            buttons.Single(button => Equals(button.Content, "Remove")).Command.Execute(null);
            Assert.Equal(".xml", Assert.Single(model.ExtensionEditors).Extension);
            Assert.True(model.IsChanged);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void LiteDbRoundTripRetainsLegacyDefaultAndExtensionEditors()
    {
        var original = new TextEditorSettings
        {
            Executable = "default-editor",
            ExtensionEditors = new() { [".xml"] = "xml-editor", [".txt"] = "text-editor" }
        };
        var mapper = new BsonMapper();
        var document = mapper.ToDocument(original);

        var restored = mapper.ToObject<TextEditorSettings>(document);

        Assert.Equal("default-editor", restored.Executable);
        Assert.Equal("xml-editor", restored.ExtensionEditors[".xml"]);
        Assert.Equal("text-editor", restored.ExtensionEditors[".txt"]);
        Assert.Equal(2, restored.ExtensionEditors.Count);
        document.Remove(nameof(TextEditorSettings.ExtensionEditors));
        var legacy = mapper.ToObject<TextEditorSettings>(document);
        Assert.Equal("default-editor", legacy.Executable);
        Assert.Empty(legacy.ExtensionEditors);
    }
}
