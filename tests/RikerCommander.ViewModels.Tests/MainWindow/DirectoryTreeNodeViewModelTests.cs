using System;
using System.IO;
using System.Linq;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.ViewModels.Services.Interfaces;
using Moq;
using Xunit;

namespace RikerCommander.ViewModels.Tests.MainWindow;

public sealed class DirectoryTreeNodeViewModelTests : IDisposable
{
    private readonly string _root;

    public DirectoryTreeNodeViewModelTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"rikercommander-tree-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(_root, "Alpha", "Nested"));
        Directory.CreateDirectory(Path.Combine(_root, "Beta"));
    }

    [Fact]
    public void ExpandingNodeLoadsImmediateDirectoriesLazily()
    {
        var mediator = new Mock<IFilesOperationsMediator>();
        var node = new DirectoryTreeNodeViewModel(_root, mediator.Object);

        Assert.Single(node.Children);
        Assert.Equal("Loading…", node.Children[0].Name);

        node.IsExpanded = true;

        Assert.Equal(new[] {"Alpha", "Beta"}, node.Children.Select(child => child.Name).ToArray());
        Assert.Contains(node.Children.Single(child => child.Name == "Alpha").Children,
            child => child.Name == "Loading…");
    }

    [Fact]
    public void OpenCommandNavigatesTheActivePanel()
    {
        var panel = new Mock<IFilesPanelViewModel>();
        panel.SetupSet(viewModel => viewModel.CurrentDirectory = Path.GetFullPath(_root)).Verifiable();
        var mediator = new Mock<IFilesOperationsMediator>();
        mediator.SetupGet(value => value.ActiveFilesPanelViewModel).Returns(panel.Object);
        var node = new DirectoryTreeNodeViewModel(_root, mediator.Object);

        node.OpenCommand.Execute(null);

        panel.VerifySet(viewModel => viewModel.CurrentDirectory = Path.GetFullPath(_root), Times.Once);
    }

    [Fact]
    public void ExpandToLoadsOnlyTheCurrentBranch()
    {
        var mediator = new Mock<IFilesOperationsMediator>();
        var node = new DirectoryTreeNodeViewModel(_root, mediator.Object);

        node.ExpandTo(Path.Combine(_root, "Alpha", "Nested"));

        Assert.True(node.IsExpanded);
        var alpha = node.Children.Single(child => child.Name == "Alpha");
        Assert.True(alpha.IsExpanded);
        Assert.Contains(alpha.Children, child => child.Name == "Nested");
        Assert.False(node.Children.Single(child => child.Name == "Beta").IsExpanded);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }
}
