using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.ViewModels.Factories.Implementations;
using RikerCommander.ViewModels.Implementations.MainWindow.FavouriteDirectories;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Factories;

public class FavouriteDirectoryViewModelFactoryTests
{
    private const string DirPath = "Dir";
    private const string DirName = "Name";

    private readonly AutoMocker _autoMocker;

    public FavouriteDirectoryViewModelFactoryTests()
    {
        _autoMocker = new AutoMocker();
    }

    [Fact]
    public void TestCreate()
    {
        _autoMocker
            .Setup<IPathService, string>(service => service.RightTrimPathSeparators(DirPath))
            .Returns(DirPath);
        _autoMocker
            .Setup<IPathService, string>(service => service.GetFileName(DirPath))
            .Returns(DirName);

        var factory = _autoMocker.CreateInstance<FavouriteDirectoryViewModelFactory>();

        var viewModel = factory.Create(DirPath);
        Assert.IsType<FavouriteDirectoryViewModel>(viewModel);

        var favDirViewModel = (FavouriteDirectoryViewModel) viewModel;

        Assert.Equal(DirName, favDirViewModel.DirectoryName);
        Assert.Equal(DirPath, favDirViewModel.FullPath);
        _autoMocker.GetMock<IDirectoryService>().VerifyNoOtherCalls();
    }
}