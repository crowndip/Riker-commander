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
        var service = new Mock<ITextEditorService>();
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
        var service = new Mock<ITextEditorService>();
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

        service.Verify(value => value.SetExecutable("new-editor"), Times.Once);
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
}
