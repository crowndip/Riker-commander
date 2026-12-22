using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Abstractions.RecursiveSearch;
using RikerCommander.Services.Abstractions.Specifications;
using RikerCommander.ViewModels.Factories.Interfaces;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Nodes;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels.Tabs;
using RikerCommander.ViewModels.Interfaces.MainWindow.Operations;
using RikerCommander.ViewModels.Services.Interfaces;
using Moq;
using Moq.AutoMock;
using Microsoft.Extensions.Logging;
using Xunit;

namespace RikerCommander.ViewModels.Tests.FilePanels;

public class FilesPanelViewModelTests
{
    private const string AppRootDirectory = "Root";
    private const string ParentDirectory = "Parent";
    private const string NewDirectory = "New";
    private const string File = "File";

    private readonly AutoMocker _autoMocker;

    public FilesPanelViewModelTests()
    {
        _autoMocker = new AutoMocker();
        _autoMocker.Use(false);

        _autoMocker
            .Setup<ISearchViewModel, INodeSpecification>(m => m.GetSpecification())
            .Returns(new Mock<INodeSpecification>().Object);
        _autoMocker
            .Setup<IDirectorySelectorViewModel, string>(m => m.CurrentDirectory)
            .Returns(AppRootDirectory);
        _autoMocker
            .Setup<IDirectoryService, IReadOnlyList<DirectoryModel>>(m => m.GetChildDirectories(It.IsAny<string>(), It.IsAny<ISpecification<DirectoryModel>>()))
            .Returns(new DirectoryModel[] {});
        _autoMocker
            .Setup<IFileService, IReadOnlyList<FileModel>>(m =>
                m.GetFiles(It.IsAny<string>(), It.IsAny<ISpecification<NodeModelBase>>()))
            .Returns(new FileModel[] { });
        _autoMocker
            .Setup<IPermissionsService, bool>(m => m.CheckIfHasAccess(It.IsAny<string>()))
            .Returns(true);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Timed out waiting for condition.");
            await Task.Delay(10);
        }
    }

    private int CountCalls<TService>(string methodName) where TService : class =>
        _autoMocker.GetMock<TService>().Invocations.ToArray().Count(i => i.Method.Name == methodName);

    [Fact]
    public async Task DeferredInitializationLoadsOnlyTheFinalFolderOnce()
    {
        _autoMocker.Use(true);
        var observer = _autoMocker.GetMock<IFilePanelDirectoryObserver>();
        observer.SetupProperty(model => model.CurrentDirectory, AppRootDirectory);
        _autoMocker.GetMock<ITabsListViewModel>().SetupGet(model => model.SelectedTab)
            .Returns(Mock.Of<ITabViewModel>());
        var file = Mock.Of<IFileViewModel>(model => model.FullPath == "New\\item.txt");
        _autoMocker.GetMock<IFileService>()
            .Setup(service => service.GetFiles(NewDirectory, It.IsAny<ISpecification<NodeModelBase>>()))
            .Returns(new[] { new FileModel { FullPath = "New\\item.txt", Name = "item.txt" } });
        _autoMocker.GetMock<IFileSystemNodeViewModelFactory>()
            .Setup(factory => factory.Create(It.IsAny<FileModel>())).Returns(file);

        var viewModel = _autoMocker.CreateInstance<FilesPanelViewModel>();
        Assert.Equal(AppRootDirectory, viewModel.CurrentDirectory);
        viewModel.CurrentDirectory = NewDirectory;
        observer.Raise(model => model.CurrentDirectoryChanged += null, EventArgs.Empty);

        _autoMocker.GetMock<IPermissionsService>()
            .Verify(service => service.CheckIfHasAccess(It.IsAny<string>()), Times.Never);
        _autoMocker.GetMock<IDirectoryService>()
            .Verify(service => service.GetChildDirectories(It.IsAny<string>(), It.IsAny<ISpecification<DirectoryModel>>()), Times.Never);
        Assert.Empty(viewModel.FileSystemNodes);

        await viewModel.InitializeAsync();
        await viewModel.InitializeAsync();

        Assert.Equal(NewDirectory, viewModel.CurrentDirectory);
        Assert.Same(file, Assert.Single(viewModel.FileSystemNodes));
        Assert.Null(viewModel.NavigationError);
        _autoMocker.GetMock<IPermissionsService>()
            .Verify(service => service.CheckIfHasAccess(NewDirectory), Times.Once);
        _autoMocker.GetMock<IDirectoryService>()
            .Verify(service => service.GetChildDirectories(NewDirectory, It.IsAny<ISpecification<DirectoryModel>>()), Times.Once);
        _autoMocker.GetMock<IFileService>()
            .Verify(service => service.GetFiles(AppRootDirectory, It.IsAny<ISpecification<NodeModelBase>>()), Times.Never);
    }

    [Fact]
    public void TestProperties()
    {
        var searchViewModel = _autoMocker.GetMock<ISearchViewModel>().Object;
        var tabsListViewModel = _autoMocker.GetMock<ITabsListViewModel>().Object;
        var operationsViewModel = _autoMocker.GetMock<IOperationsViewModel>().Object;
        var directorySelectorViewModel = _autoMocker.GetMock<IDirectorySelectorViewModel>().Object;
        var dragAndDropOperationsMediator = _autoMocker.GetMock<IDragAndDropOperationsMediator>().Object;
        var clipboardOperationsViewModel = _autoMocker.GetMock<IClipboardOperationsViewModel>().Object;

        var viewModel = new FilesPanelViewModel(
            _autoMocker.GetMock<IFileService>().Object,
            _autoMocker.GetMock<IDirectoryService>().Object,
            _autoMocker.GetMock<INodesSelectionService>().Object,
            _autoMocker.GetMock<INodeService>().Object,
            _autoMocker.GetMock<IFileSystemNodeViewModelFactory>().Object,
            _autoMocker.GetMock<IFileSystemWatchingService>().Object,
            _autoMocker.GetMock<IApplicationDispatcher>().Object,
            _autoMocker.GetMock<IFileSizeFormatter>().Object,
            _autoMocker.GetMock<IFileSystemNodeViewModelComparerFactory>().Object,
            _autoMocker.GetMock<IRecursiveSearchService>().Object,
            _autoMocker.GetMock<IFilePanelDirectoryObserver>().Object,
            _autoMocker.GetMock<IPermissionsService>().Object,
            _autoMocker.GetMock<IDialogService>().Object,
            _autoMocker.GetMock<ILogger>().Object,
            searchViewModel,
            tabsListViewModel,
            operationsViewModel,
            directorySelectorViewModel,
            dragAndDropOperationsMediator,
            clipboardOperationsViewModel
        );

        Assert.Equal(searchViewModel, viewModel.SearchViewModel);
        Assert.Equal(tabsListViewModel, viewModel.TabsListViewModel);
        Assert.Equal(operationsViewModel, viewModel.OperationsViewModel);
        Assert.Equal(directorySelectorViewModel, viewModel.DirectorySelectorViewModel);
        Assert.Equal(dragAndDropOperationsMediator, viewModel.DragAndDropOperationsMediator);
        Assert.Equal(clipboardOperationsViewModel, viewModel.ClipboardOperationsViewModel);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TestIsActive(bool isTabActive)
    {
        var tabViewModelMock = new Mock<ITabViewModel>();
        tabViewModelMock
            .SetupGet(m => m.IsGloballyActive)
            .Returns(isTabActive);
        _autoMocker
            .Setup<ITabsListViewModel, ITabViewModel>(m => m.SelectedTab)
            .Returns(tabViewModelMock.Object);

        var filesPanelViewModel = _autoMocker.CreateInstance<FilesPanelViewModel>();

        Assert.Equal(isTabActive, filesPanelViewModel.IsActive);
    }

    [Fact]
    public void TestSetDirectory()
    {
        var tabViewModelMock = new Mock<ITabViewModel>();
        tabViewModelMock
            .SetupGet(m => m.CurrentDirectory)
            .Returns(AppRootDirectory);
        _autoMocker
            .Setup<ITabsListViewModel, ITabViewModel>(m => m.SelectedTab)
            .Returns(tabViewModelMock.Object);
        _autoMocker
            .GetMock<IFilePanelDirectoryObserver>()
            .SetupSet<string>(m => m.CurrentDirectory = AppRootDirectory)
            .Verifiable();
        _autoMocker
            .GetMock<IFilePanelDirectoryObserver>()
            .SetupSet<string>(m => m.CurrentDirectory = NewDirectory)
            .Verifiable();

        var filesPanelViewModel = _autoMocker.CreateInstance<FilesPanelViewModel>();

        filesPanelViewModel.CurrentDirectory = NewDirectory;

        _autoMocker
            .GetMock<IFilePanelDirectoryObserver>()
            .VerifySet(m => m.CurrentDirectory = NewDirectory,
                Times.Once);
    }

    [Fact]
    public void TestSelectedTabChanged()
    {
        var tabViewModelMock = new Mock<ITabViewModel>();
        _autoMocker
            .Setup<ITabsListViewModel, ITabViewModel>(m => m.SelectedTab)
            .Returns(tabViewModelMock.Object);

        var filesPanelViewModel = _autoMocker.CreateInstance<FilesPanelViewModel>();

        var isCallbackCalled = false;
        filesPanelViewModel.Activated += (sender, args) => isCallbackCalled = true;

        tabViewModelMock
            .VerifySet(m => m.IsGloballyActive = true,
                Times.Once);

        _autoMocker
            .GetMock<ITabsListViewModel>()
            .Raise(m => m.SelectedTabChanged += null, EventArgs.Empty);

        Assert.True(isCallbackCalled);

        tabViewModelMock
            .VerifySet(m => m.IsGloballyActive = true,
                Times.Exactly(2));
    }

    [Fact]
    public async Task TestDirectoryUpdated()
    {
        var currentDirectory = AppRootDirectory;
        var tabViewModelMock = new Mock<ITabViewModel>();
        tabViewModelMock
            .SetupGet(m => m.CurrentDirectory)
            .Returns(() => currentDirectory);
        tabViewModelMock
            .SetupSet(m => m.CurrentDirectory = NewDirectory)
            .Callback<string>(s => currentDirectory = s);
        _autoMocker
            .Setup<ITabsListViewModel, ITabViewModel>(m => m.SelectedTab)
            .Returns(tabViewModelMock.Object);
        _autoMocker
            .Setup<IDirectoryService, bool>(m => m.CheckIfExists(NewDirectory))
            .Returns(true);
        _autoMocker
            .Setup<IDirectoryService, IReadOnlyList<DirectoryModel>>(m => m.GetChildDirectories(It.IsAny<string>(), It.IsAny<ISpecification<DirectoryModel>>()))
            .Returns(new DirectoryModel[] {});
        _autoMocker
            .Setup<IFileService, IReadOnlyList<FileModel>>(m => m.GetFiles(NewDirectory, It.IsAny<ISpecification<NodeModelBase>>()))
            .Returns(new[] {new FileModel {Name = File}});
        _autoMocker
            .Setup<IFileSystemNodeViewModelFactory, IFileSystemNodeViewModel>(m => m.Create(It.IsAny<FileModel>()))
            .Returns(new Mock<IFileViewModel>().Object);
        _autoMocker
            .Setup<ISearchViewModel, INodeSpecification>(m => m.GetSpecification())
            .Returns(new Mock<INodeSpecification>().Object);
        _autoMocker
            .Setup<IFilePanelDirectoryObserver, string>(m => m.CurrentDirectory)
            .Returns(NewDirectory);

        var filesPanelViewModel = _autoMocker.CreateInstance<FilesPanelViewModel>();

        await WaitUntilAsync(() => !filesPanelViewModel.IsLoading && filesPanelViewModel.FileSystemNodes.Count() == 1);
        var callsBeforeUpdate = CountCalls<IDirectoryService>(nameof(IDirectoryService.GetChildDirectories));
        _autoMocker
            .GetMock<IFilePanelDirectoryObserver>()
            .Raise(m => m.CurrentDirectoryChanged += null, EventArgs.Empty);
        await WaitUntilAsync(() => CountCalls<IDirectoryService>(nameof(IDirectoryService.GetChildDirectories)) > callsBeforeUpdate);
        await WaitUntilAsync(() => !filesPanelViewModel.IsLoading);

        Assert.Single(filesPanelViewModel.FileSystemNodes);
        Assert.Equal(NewDirectory, filesPanelViewModel.CurrentDirectory);
    }

    [Fact]
    public async Task TestDirectoryUpdatedNoAccess()
    {
        var currentDirectory = AppRootDirectory;
        var tabViewModelMock = new Mock<ITabViewModel>();
        tabViewModelMock
            .SetupGet(m => m.CurrentDirectory)
            .Returns(() => currentDirectory);
        tabViewModelMock
            .SetupSet(m => m.CurrentDirectory = NewDirectory)
            .Callback<string>(s => currentDirectory = s);
        _autoMocker
            .Setup<ITabsListViewModel, ITabViewModel>(m => m.SelectedTab)
            .Returns(tabViewModelMock.Object);
        _autoMocker
            .Setup<IDirectoryService, bool>(m => m.CheckIfExists(NewDirectory))
            .Returns(true);
        _autoMocker
            .Setup<IDirectoryService, IReadOnlyList<DirectoryModel>>(m => m.GetChildDirectories(It.IsAny<string>(), It.IsAny<ISpecification<DirectoryModel>>()))
            .Returns(new DirectoryModel[] {});
        _autoMocker
            .Setup<ISearchViewModel, INodeSpecification>(m => m.GetSpecification())
            .Returns(new Mock<INodeSpecification>().Object);
        _autoMocker
            .Setup<IFilePanelDirectoryObserver, string>(m => m.CurrentDirectory)
            .Returns(AppRootDirectory);
        _autoMocker
            .Setup<IPermissionsService, bool>(m => m.CheckIfHasAccess(It.IsAny<string>()))
            .Returns<string>(s => s != NewDirectory);
        _autoMocker
            .Setup<IDialogService, Task>(m => m.ShowDialogAsync(nameof(AccessDeniedDialogViewModel),
                It.Is<AccessDeniedNavigationParameter>(p => p.Directory == NewDirectory)))
            .Verifiable();

        var filesPanelViewModel = _autoMocker.CreateInstance<FilesPanelViewModel>();
        await filesPanelViewModel.InitializeAsync();

        _autoMocker
            .Verify<IDirectoryService, DirectoryModel>(m => m.GetParentDirectory(NewDirectory),
                Times.Never);
        _autoMocker
            .Setup<IFilePanelDirectoryObserver, string>(m => m.CurrentDirectory)
            .Returns(NewDirectory);
        _autoMocker
            .GetMock<IFilePanelDirectoryObserver>()
            .Raise(m => m.CurrentDirectoryChanged += null, EventArgs.Empty);

        await WaitUntilAsync(() => _autoMocker.GetMock<IFilePanelDirectoryObserver>().Invocations
            .Any(invocation => invocation.Method.Name == "set_CurrentDirectory" &&
                               Equals(invocation.Arguments[0], AppRootDirectory)));
        Assert.Equal(AppRootDirectory, filesPanelViewModel.CurrentDirectory);

        _autoMocker
            .Verify<IDialogService, Task>(m => m.ShowDialogAsync(nameof(AccessDeniedDialogViewModel),
                    It.Is<AccessDeniedNavigationParameter>(p => p.Directory == NewDirectory)),
                Times.Once);
        _autoMocker
            .GetMock<IFilePanelDirectoryObserver>()
            .VerifySet(m => m.CurrentDirectory = AppRootDirectory,
                Times.Once);
    }

    [Fact]
    public async Task TestSelection()
    {
        const long size = 42;
        _autoMocker
            .Setup<ISearchViewModel, INodeSpecification>(m => m.GetSpecification())
            .Returns(new Mock<INodeSpecification>().Object);
        var fileViewModelMock = new Mock<IFileViewModel>();
        fileViewModelMock
            .SetupGet(m => m.Size)
            .Returns(size);
        fileViewModelMock.SetupGet(m => m.FullPath).Returns(File);
        var directoryViewModelMock = new Mock<IDirectoryViewModel>();
        directoryViewModelMock.SetupGet(m => m.FullPath).Returns(NewDirectory);
        _autoMocker
            .Setup<IFileSystemNodeViewModelFactory, IFileSystemNodeViewModel>(m => m.Create(It.IsAny<FileModel>()))
            .Returns(fileViewModelMock.Object);
        _autoMocker
            .Setup<IFileSystemNodeViewModelFactory, IFileSystemNodeViewModel>(m => m.Create(It.IsAny<DirectoryModel>(), It.IsAny<bool>()))
            .Returns(directoryViewModelMock.Object);
        var tabViewModelMock = new Mock<ITabViewModel>();
        tabViewModelMock
            .SetupGet(m => m.CurrentDirectory)
            .Returns(AppRootDirectory);
        _autoMocker
            .Setup<ITabsListViewModel, ITabViewModel>(m => m.SelectedTab)
            .Returns(tabViewModelMock.Object);
        _autoMocker
            .Setup<IFileSystemNodeViewModelComparerFactory, IComparer<IFileSystemNodeViewModel>>(m => m.Create(It.IsAny<IFileSystemNodesSortingViewModel>()))
            .Returns(new Mock<IComparer<IFileSystemNodeViewModel>>().Object);
        _autoMocker
            .Setup<IDirectoryService, bool>(m => m.CheckIfExists(AppRootDirectory))
            .Returns(true);
        _autoMocker
            .Setup<IDirectoryService, IReadOnlyList<DirectoryModel>>(m =>
                m.GetChildDirectories(It.IsAny<string>(), It.IsAny<ISpecification<DirectoryModel>>()))
            .Returns(new[] {new DirectoryModel {Name = NewDirectory}});
        _autoMocker
            .Setup<IFileService, IReadOnlyList<FileModel>>(m => m.GetFiles(AppRootDirectory, It.IsAny<ISpecification<NodeModelBase>>()))
            .Returns(new[] {new FileModel {Name = File}});
        const string formattedSize = "42";
        _autoMocker
            .Setup<IFileSizeFormatter, string>(m => m.GetFormattedSize(size))
            .Returns(formattedSize);

        _autoMocker
            .Setup<IFilePanelDirectoryObserver, string>(m => m.CurrentDirectory)
            .Returns(AppRootDirectory);

        var filesPanelViewModel = _autoMocker.CreateInstance<FilesPanelViewModel>();

        _autoMocker
            .GetMock<IFilePanelDirectoryObserver>()
            .Raise(m => m.CurrentDirectoryChanged += null, EventArgs.Empty);
        await WaitUntilAsync(() => !filesPanelViewModel.IsLoading && filesPanelViewModel.FileSystemNodes.Count() == 2);
        Assert.Equal(2, filesPanelViewModel.FileSystemNodes.Count());
        Assert.Equal(1, filesPanelViewModel.TotalFilesCount);
        Assert.Equal(1, filesPanelViewModel.TotalDirectoriesCount);
        Assert.Equal(formattedSize, filesPanelViewModel.TotalFilesSize);

        void CheckSelection(int selectedFilesCount, int selectedDirsCount)
        {
            var totalSelectedCount = selectedDirsCount + selectedFilesCount;
            Assert.Equal(totalSelectedCount, filesPanelViewModel.SelectedFileSystemNodes.Count);
            Assert.Equal(totalSelectedCount > 0, filesPanelViewModel.AreAnyFileSystemNodesSelected);
            Assert.Equal(selectedFilesCount, filesPanelViewModel.SelectedFilesCount);
            Assert.Equal(selectedDirsCount, filesPanelViewModel.SelectedDirectoriesCount);
        }

        CheckSelection(0, 0);

        filesPanelViewModel.SelectedFileSystemNodes.Add(filesPanelViewModel.FileSystemNodes.First());
        CheckSelection(0, 1);

        filesPanelViewModel.SelectedFileSystemNodes.Add(filesPanelViewModel.FileSystemNodes.Last());
        CheckSelection(1, 1);

        Assert.Equal(formattedSize, filesPanelViewModel.SelectedFilesSize);

        filesPanelViewModel.SelectedFileSystemNodes.RemoveAt(0);
        CheckSelection(1, 0);

        filesPanelViewModel.SelectedFileSystemNodes.RemoveAt(0);
        CheckSelection(0, 0);

        filesPanelViewModel.SelectionAdded += (_, args) => filesPanelViewModel.SelectedFileSystemNodes.Add(
            filesPanelViewModel.FileSystemNodes.Single(node => node.FullPath == args.NodePath));
        filesPanelViewModel.SelectionRemoved += (_, args) => filesPanelViewModel.SelectedFileSystemNodes.Remove(
            filesPanelViewModel.SelectedFileSystemNodes.Single(node => node.FullPath == args.NodePath));
        filesPanelViewModel.InvertSelectionCommand.Execute(null);
        CheckSelection(1, 0);
        filesPanelViewModel.InvertSelection(includeDirectories: true);
        CheckSelection(0, 1);
        filesPanelViewModel.InvertSelectionCommand.Execute(null);
        CheckSelection(1, 1);
    }

    [Fact]
    public async Task ShowingNestedPathsEnablesRecursiveSearch()
    {
        _autoMocker.Use(true);
        var search = _autoMocker.GetMock<ISearchViewModel>();
        search.SetupProperty(viewModel => viewModel.SearchText);
        search.SetupProperty(viewModel => viewModel.IsSearchEnabled);
        search.SetupProperty(viewModel => viewModel.IsRecursiveSearchEnabled);
        _autoMocker.GetMock<IFilePanelDirectoryObserver>()
            .SetupProperty(observer => observer.CurrentDirectory, AppRootDirectory);
        _autoMocker.GetMock<IDirectoryService>()
            .Setup(service => service.CheckIfExists(AppRootDirectory))
            .Returns(true);

        var viewModel = _autoMocker.CreateInstance<FilesPanelViewModel>();
        await viewModel.ShowOnlyPathsAndSelectAsync(
            new[] {System.IO.Path.Combine(AppRootDirectory, "Subfolder", File)},
            Array.Empty<string>());

        Assert.Equal(string.Empty, search.Object.SearchText);
        Assert.True(search.Object.IsSearchEnabled);
        Assert.True(search.Object.IsRecursiveSearchEnabled);
    }

    [Fact]
    public async Task ToggleBranchViewClearsOtherFiltersAndResetsSearchOptions()
    {
        _autoMocker.Use(true);
        var search = _autoMocker.GetMock<ISearchViewModel>();
        search.SetupProperty(viewModel => viewModel.IsSearchEnabled, true);
        search.SetupProperty(viewModel => viewModel.IsRegexSearchEnabled, true);
        search.SetupProperty(viewModel => viewModel.IsRecursiveSearchEnabled, true);
        search.SetupProperty(viewModel => viewModel.SearchText, "matching text");
        _autoMocker.GetMock<IFilePanelDirectoryObserver>()
            .SetupProperty(observer => observer.CurrentDirectory, AppRootDirectory);
        _autoMocker.GetMock<IDirectoryService>()
            .Setup(service => service.CheckIfExists(AppRootDirectory))
            .Returns(true);

        var viewModel = _autoMocker.CreateInstance<FilesPanelViewModel>();
        await viewModel.ShowOnlyPathsAsync(new[] { System.IO.Path.Combine(AppRootDirectory, File) });
        Assert.True(viewModel.IsSelectedFilesView);

        viewModel.ToggleBranchViewCommand.Execute(null);

        Assert.False(viewModel.IsSelectedFilesView);
        Assert.True(search.Object.IsSearchEnabled);
        Assert.True(search.Object.IsRecursiveSearchEnabled);
        Assert.False(search.Object.IsRegexSearchEnabled);
        Assert.Equal(string.Empty, search.Object.SearchText);

        viewModel.ToggleBranchViewCommand.Execute(null);

        Assert.False(search.Object.IsSearchEnabled);
        Assert.False(search.Object.IsRecursiveSearchEnabled);
    }

    [Fact]
    public void TestActivationAndDeactivation()
    {
        _autoMocker
            .Setup<IFileSystemNodeViewModelFactory, IFileSystemNodeViewModel>(m => m.Create(It.IsAny<DirectoryModel>(), It.IsAny<bool>()))
            .Returns(new Mock<IDirectoryViewModel>().Object);
        _autoMocker
            .Setup<ISearchViewModel, INodeSpecification>(m => m.GetSpecification())
            .Returns(new Mock<INodeSpecification>().Object);
        var tabViewModelMock = new Mock<ITabViewModel>();
        tabViewModelMock
            .SetupGet(m => m.CurrentDirectory)
            .Returns(AppRootDirectory);
        tabViewModelMock
            .SetupSet(m => m.IsGloballyActive = true)
            .Verifiable();
        tabViewModelMock
            .SetupSet(m => m.IsGloballyActive = false)
            .Verifiable();
        _autoMocker
            .Setup<ITabsListViewModel, ITabViewModel>(m => m.SelectedTab)
            .Returns(tabViewModelMock.Object);
        _autoMocker
            .Setup<IFileSystemNodeViewModelComparerFactory, IComparer<IFileSystemNodeViewModel>>(m => m.Create(It.IsAny<IFileSystemNodesSortingViewModel>()))
            .Returns(new Mock<IComparer<IFileSystemNodeViewModel>>().Object);
        _autoMocker
            .Setup<IDirectoryService, bool>(m => m.CheckIfExists(AppRootDirectory))
            .Returns(true);
        _autoMocker
            .Setup<IDirectoryService, IReadOnlyList<DirectoryModel>>(m =>
                m.GetChildDirectories(It.IsAny<string>(), It.IsAny<ISpecification<DirectoryModel>>()))
            .Returns(new[] {new DirectoryModel {Name = NewDirectory}});
        _autoMocker
            .Setup<IFileService, IReadOnlyList<FileModel>>(m => m.GetFiles(AppRootDirectory, It.IsAny<ISpecification<NodeModelBase>>()))
            .Returns(new[] {new FileModel {Name = File}});

        var filesPanelViewModel = _autoMocker.CreateInstance<FilesPanelViewModel>();
        var isActivationCallbackCalled = false;
        filesPanelViewModel.Activated += (sender, args) => isActivationCallbackCalled = true;

        Assert.True(filesPanelViewModel.ActivateCommand.CanExecute(null));
        filesPanelViewModel.ActivateCommand.Execute(null);
        Assert.True(isActivationCallbackCalled);
        tabViewModelMock.VerifySet(m => m.IsGloballyActive = true, Times.AtLeastOnce);

        var selectedNode = Mock.Of<IFileViewModel>(node => node.FullPath == "selected.txt");
        filesPanelViewModel.SelectedFileSystemNodes.Add(selectedNode);
        var isDeactivationCallbackCalled = false;
        filesPanelViewModel.Deactivated += (sender, args) => isDeactivationCallbackCalled = true;
        filesPanelViewModel.Deactivate();
        Assert.True(isDeactivationCallbackCalled);
        tabViewModelMock.VerifySet(m => m.IsGloballyActive = false, Times.Once);
        Assert.Same(selectedNode, Assert.Single(filesPanelViewModel.SelectedFileSystemNodes));
    }

    [Fact]
    public async Task TestRefreshCommand()
    {
        _autoMocker
            .Setup<ISearchViewModel, INodeSpecification>(m => m.GetSpecification())
            .Returns(new Mock<INodeSpecification>().Object);
        _autoMocker
            .Setup<IDirectoryService, bool>(m => m.CheckIfExists(AppRootDirectory))
            .Returns(true);
        _autoMocker
            .Setup<IDirectoryService, IReadOnlyList<DirectoryModel>>(m => m.GetChildDirectories(AppRootDirectory, It.IsAny<ISpecification<DirectoryModel>>()))
            .Returns(new DirectoryModel[] {})
            .Verifiable();
        _autoMocker
            .Setup<IFileService, IReadOnlyList<FileModel>>(m => m.GetFiles(AppRootDirectory, It.IsAny<ISpecification<NodeModelBase>>()))
            .Returns(new FileModel[] {})
            .Verifiable();
        var tabViewModelMock = new Mock<ITabViewModel>();
        tabViewModelMock
            .SetupGet(m => m.CurrentDirectory)
            .Returns(AppRootDirectory);
        _autoMocker
            .Setup<ITabsListViewModel, ITabViewModel>(m => m.SelectedTab)
            .Returns(tabViewModelMock.Object);
        _autoMocker
            .Setup<IFilePanelDirectoryObserver, string>(m => m.CurrentDirectory)
            .Returns(AppRootDirectory);

        var filesPanelViewModel = _autoMocker.CreateInstance<FilesPanelViewModel>();

        await WaitUntilAsync(() => CountCalls<IDirectoryService>(nameof(IDirectoryService.GetChildDirectories)) >= 1);
        await WaitUntilAsync(() => !filesPanelViewModel.IsLoading);
        _autoMocker
            .Verify<IDirectoryService, IReadOnlyList<DirectoryModel>>(
                m => m.GetChildDirectories(AppRootDirectory, It.IsAny<ISpecification<DirectoryModel>>()),
                Times.Once);
        _autoMocker
            .Verify<IFileService, IReadOnlyList<FileModel>>(
                m => m.GetFiles(AppRootDirectory, It.IsAny<ISpecification<NodeModelBase>>()),
                Times.Once);
        _autoMocker
            .GetMock<IFilePanelDirectoryObserver>()
            .Raise(m => m.CurrentDirectoryChanged += null, EventArgs.Empty);
        await WaitUntilAsync(() => CountCalls<IDirectoryService>(nameof(IDirectoryService.GetChildDirectories)) >= 2);
        await WaitUntilAsync(() => !filesPanelViewModel.IsLoading);
        _autoMocker
            .Verify<IDirectoryService, IReadOnlyList<DirectoryModel>>(
                m => m.GetChildDirectories(AppRootDirectory, It.IsAny<ISpecification<DirectoryModel>>()),
                Times.Exactly(2));
        _autoMocker
            .Verify<IFileService, IReadOnlyList<FileModel>>(
                m => m.GetFiles(AppRootDirectory, It.IsAny<ISpecification<NodeModelBase>>()),
                Times.Exactly(2));

        var random = new Random();
        var refreshCount = random.Next(5, 15);
        for (var i = 0; i < refreshCount; i++)
        {
            filesPanelViewModel.RefreshCommand.Execute(null);
            var expectedCalls = i + 3;
            await WaitUntilAsync(() => CountCalls<IDirectoryService>(nameof(IDirectoryService.GetChildDirectories)) >= expectedCalls);
            await WaitUntilAsync(() => !filesPanelViewModel.IsLoading);
        }

        _autoMocker
            .Verify<IDirectoryService, IReadOnlyList<DirectoryModel>>(
                m => m.GetChildDirectories(AppRootDirectory, It.IsAny<ISpecification<DirectoryModel>>()),
                Times.Exactly(refreshCount + 2));
        _autoMocker
            .Verify<IFileService, IReadOnlyList<FileModel>>(
                m => m.GetFiles(AppRootDirectory, It.IsAny<ISpecification<NodeModelBase>>()),
                Times.Exactly(refreshCount + 2));
    }

    [Fact]
    public void TestGoToParentDirectoryCommandNoDirectory()
    {
        _autoMocker
            .Setup<IFilePanelDirectoryObserver, string>(m => m.CurrentDirectory)
            .Returns(AppRootDirectory);
        _autoMocker
            .Setup<IDirectoryService, bool>(m => m.CheckIfExists(AppRootDirectory))
            .Returns(true);
        _autoMocker
            .Setup<ITabsListViewModel, ITabViewModel>(m => m.SelectedTab)
            .Returns(new Mock<ITabViewModel>().Object);

        var filesPanelViewModel = _autoMocker.CreateInstance<FilesPanelViewModel>();

        Assert.False(filesPanelViewModel.GoToParentDirectoryCommand.CanExecute(null));
    }

    [Fact]
    public async Task TestGoToParentDirectoryCommand()
    {
        _autoMocker
            .Setup<IFilePanelDirectoryObserver, string>(m => m.CurrentDirectory)
            .Returns(AppRootDirectory);
        _autoMocker
            .Setup<IDirectoryService, bool>(m => m.CheckIfExists(AppRootDirectory))
            .Returns(true);
        _autoMocker
            .Setup<ITabsListViewModel, ITabViewModel>(m => m.SelectedTab)
            .Returns(new Mock<ITabViewModel>().Object);

        var model = new DirectoryModel
        {
            FullPath = ParentDirectory
        };
        _autoMocker
            .Setup<IDirectoryService, DirectoryModel>(m => m.GetParentDirectory(AppRootDirectory))
            .Returns(model);

        var filesPanelViewModel = _autoMocker.CreateInstance<FilesPanelViewModel>();

        await WaitUntilAsync(() => filesPanelViewModel.GoToParentDirectoryCommand.CanExecute(null));
        filesPanelViewModel.GoToParentDirectoryCommand.Execute(null);

        _autoMocker
            .GetMock<IFilePanelDirectoryObserver>()
            .VerifySet(m => m.CurrentDirectory = ParentDirectory);
    }
}