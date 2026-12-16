using System;
using System.Collections.Generic;
using Moq;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Settings;
using RikerCommander.ViewModels.Interfaces.Settings;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Settings;

public class EditorSettingsViewModelTests
{
    [Fact]
    public void ActivateLoadsOnceAndPreservesUnsavedEdits()
    {
        var service = CreateService();
        service.Setup(editor => editor.GetExecutable()).Returns("editor.exe");
        var viewModel = new EditorSettingsViewModel(service.Object);
        Assert.False(viewModel.IsChanged);

        viewModel.Activate();
        Assert.Equal("editor.exe", viewModel.EditorExecutable);
        Assert.False(viewModel.IsChanged);
        viewModel.EditorExecutable = "another editor.exe";
        viewModel.Activate();

        Assert.Equal("another editor.exe", viewModel.EditorExecutable);
        Assert.True(viewModel.IsChanged);
        service.Verify(editor => editor.GetExecutable(), Times.Once);
    }

    [Fact]
    public void EditorTabActivatesAndApplyPersistsChanges()
    {
        var service = CreateService();
        service.Setup(editor => editor.GetExecutable()).Returns("old-editor");
        var editor = new EditorSettingsViewModel(service.Object);
        var other = new Mock<ISettingsViewModel>().Object;
        var dialog = new SettingsDialogViewModel(other, other, other, other, editor);
        Assert.Same(editor, dialog.EditorSettingsViewModel);

        dialog.SelectedIndex = 4;
        Assert.Equal("old-editor", editor.EditorExecutable);
        editor.EditorExecutable = "new-editor";
        dialog.SaveCommand.Execute(null);
        dialog.SaveCommand.Execute(null);

        service.Verify(value => value.SaveSettings("new-editor",
            It.Is<IReadOnlyDictionary<string, string>>(editors => editors.Count == 0)), Times.Once);
        Assert.False(editor.IsChanged);
    }

    [Fact]
    public void UnvisitedEditorTabDoesNotOverwriteSavedEditorOnApply()
    {
        var service = new Mock<ITextEditorService>();
        var editor = new EditorSettingsViewModel(service.Object);
        var other = new Mock<ISettingsViewModel>().Object;
        var dialog = new SettingsDialogViewModel(other, other, other, other, editor);

        dialog.SaveCommand.Execute(null);

        service.VerifyNoOtherCalls();
    }

    [Fact]
    public void ExtensionRowsLoadOnceAndEditingAddingRemovingTracksChanges()
    {
        var service = CreateService();
        service.Setup(editor => editor.GetExtensionEditors()).Returns(new Dictionary<string, string>
        {
            [".txt"] = "text-editor", [".xml"] = "xml-editor"
        });
        var editor = new EditorSettingsViewModel(service.Object);
        editor.Activate();
        Assert.False(editor.IsChanged);
        Assert.Equal(2, editor.ExtensionEditors.Count);
        Assert.Equal(".txt", editor.ExtensionEditors[0].Extension);
        Assert.Equal("text-editor", editor.ExtensionEditors[0].Executable);

        editor.ExtensionEditors[0].Executable = "another-editor";
        editor.Activate();
        Assert.Equal("another-editor", editor.ExtensionEditors[0].Executable);
        Assert.True(editor.IsChanged);
        editor.ExtensionEditors[0].Executable = "text-editor";
        Assert.False(editor.IsChanged);
        editor.AddEditorCommand.Execute(null);
        Assert.Same(editor.ExtensionEditors[2], editor.SelectedEditor);
        Assert.True(editor.IsChanged);
        editor.RemoveEditorCommand.Execute(null);
        Assert.False(editor.IsChanged);
        editor.SelectedEditor = editor.ExtensionEditors[0];
        editor.RemoveEditorCommand.Execute(null);
        Assert.True(editor.IsChanged);
        Assert.Equal(".xml", Assert.Single(editor.ExtensionEditors).Extension);
        service.Verify(value => value.GetExtensionEditors(), Times.Once);
    }

    [Fact]
    public void SavingExtensionRowsPersistsTogetherWithDefaultAndResetsDirtyState()
    {
        var service = CreateService();
        var editor = new EditorSettingsViewModel(service.Object);
        editor.Activate();
        editor.EditorExecutable = "default-editor";
        editor.AddEditorCommand.Execute(null);
        editor.SelectedEditor.Extension = ".xml";
        editor.SelectedEditor.Executable = "xml-editor";

        editor.SaveChanges();

        service.Verify(value => value.SaveSettings("default-editor",
            It.Is<IReadOnlyDictionary<string, string>>(editors => editors.Count == 1 && editors[".xml"] == "xml-editor")), Times.Once);
        Assert.False(editor.IsChanged);
        editor.SelectedEditor.Extension = ".txt";
        Assert.True(editor.IsChanged);
    }

    [Fact]
    public void FailedSavePreservesUnsavedRowsAndDirtyState()
    {
        var service = CreateService();
        service.Setup(value => value.SaveSettings(It.IsAny<string>(), It.IsAny<IReadOnlyDictionary<string, string>>()))
            .Throws(new ArgumentException("Duplicate extension"));
        var editor = new EditorSettingsViewModel(service.Object);
        editor.Activate();
        editor.AddEditorCommand.Execute(null);
        editor.SelectedEditor.Extension = ".txt";
        editor.SelectedEditor.Executable = "text-editor";

        Assert.Throws<ArgumentException>(() => editor.SaveChanges());

        Assert.True(editor.IsChanged);
        Assert.Equal("text-editor", Assert.Single(editor.ExtensionEditors).Executable);
    }

    private static Mock<ITextEditorService> CreateService()
    {
        var service = new Mock<ITextEditorService>();
        service.Setup(value => value.GetExtensionEditors()).Returns(new Dictionary<string, string>());
        return service;
    }
}
