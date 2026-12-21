using Moq;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Interfaces.Settings;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public class SettingsDialogNavigationTests
{
    [Fact]
    public void ArchivePackerNavigationSelectsAndActivatesArchiveSettingsTab()
    {
        var general = new Mock<ISettingsViewModel>();
        var appearance = new Mock<ISettingsViewModel>();
        var terminal = new Mock<ISettingsViewModel>();
        var icons = new Mock<ISettingsViewModel>();
        var editor = new Mock<ISettingsViewModel>();
        var archive = new Mock<ISettingsViewModel>();
        var viewModel = new SettingsDialogViewModel(
            general.Object,
            appearance.Object,
            terminal.Object,
            icons.Object,
            editor.Object,
            archive.Object);

        viewModel.Activate(new SettingsDialogNavigationParameter(
            SettingsDialogNavigationParameter.ArchivePackerTabIndex));

        Assert.Equal(SettingsDialogNavigationParameter.ArchivePackerTabIndex, viewModel.SelectedIndex);
        archive.Verify(settings => settings.Activate(), Times.Once);
    }
}
