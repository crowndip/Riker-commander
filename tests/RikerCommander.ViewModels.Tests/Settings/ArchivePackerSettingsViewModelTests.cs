using System.Collections.Generic;
using Moq;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Models.State;
using RikerCommander.ViewModels.Factories.Interfaces;
using RikerCommander.ViewModels.Implementations.Dialogs.Archives;
using RikerCommander.ViewModels.Implementations.Settings;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Settings;

public class ArchivePackerSettingsViewModelTests
{
    [Fact]
    public void ActivateLoadsSavedPackFormatAndSavePersistsTheChangedDefault()
    {
        var stateService = new Mock<ICreateArchiveStateService>();
        stateService.Setup(service => service.GetState())
            .Returns(new CreateArchiveStateModel { ArchiveType = ArchiveType.Tar });
        var typeFactory = new Mock<IArchiveTypeViewModelFactory>();
        typeFactory.Setup(factory => factory.CreateForMultipleFiles())
            .Returns(new List<ArchiveTypeViewModel>
            {
                new(ArchiveType.Zip, "zip"),
                new(ArchiveType.Tar, "tar")
            });
        var viewModel = new ArchivePackerSettingsViewModel(stateService.Object, typeFactory.Object);

        viewModel.Activate();

        Assert.Equal(ArchiveType.Tar, viewModel.SelectedArchiveType.ArchiveType);
        Assert.False(viewModel.IsChanged);

        viewModel.SelectedArchiveType = viewModel.AvailableArchiveTypes[0];

        Assert.True(viewModel.IsChanged);
        viewModel.SaveChanges();

        stateService.Verify(service => service.SaveState(
            It.Is<CreateArchiveStateModel>(state => state.ArchiveType == ArchiveType.Zip)), Times.Once);
        Assert.False(viewModel.IsChanged);
    }
}
