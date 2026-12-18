using System;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels;
using RikerCommander.ViewModels.Implementations.MainWindow.FilePanels.Specifications;
using RikerCommander.ViewModels.Services.Interfaces;
using Moq;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.ViewModels.Tests;

public class FileNameFilterTests
{
    [Theory]
    [InlineData("*.txt;*.log|temp*;secret*", "readme.txt", true)]
    [InlineData("*.txt;*.log|temp*;secret*", "events.log", true)]
    [InlineData("*.txt;*.log|temp*;secret*", "temp.txt", false)]
    [InlineData("*.txt;*.log|temp*;secret*", "secret.log", false)]
    [InlineData("*.txt;*.log|temp*;secret*", "photo.png", false)]
    [InlineData("*.txt *.log|temp* *.old", "events.log", true)]
    [InlineData("*.txt *.log|temp* *.old", "temp.log", false)]
    [InlineData("*.txt *.log|temp* *.old", "archive.old", false)]
    [InlineData("*.*", "README", true)]
    [InlineData("*.TXT", "readme.txt", true)]
    [InlineData("file?.txt", "file1.txt", true)]
    [InlineData("file?.txt", "file10.txt", false)]
    [InlineData("|*.tmp", "readme", true)]
    [InlineData("|*.tmp", "file.tmp", false)]
    [InlineData("", "anything", true)]
    [InlineData(" *.txt ; *.log | *.bak ", "readme.txt", true)]
    [InlineData("[1].txt", "[1].txt", true)]
    [InlineData("[1].txt", "1.txt", false)]
    public void IncludeExcludeMasksHaveDeterministicSemantics(string masks, string name, bool expected) =>
        Assert.Equal(expected, new FileNameFilter(masks).IsMatch(name));

    [Fact]
    public void CaseSensitiveAndMalformedMasks()
    {
        Assert.False(new FileNameFilter("*.TXT", true).IsMatch("file.txt"));
        Assert.True(new FileNameFilter("*.TXT", true).IsMatch("file.TXT"));
        Assert.Throws<ArgumentException>(() => new FileNameFilter("*.txt|a*|b*"));
    }

    [Fact]
    public void CompactFilterUsesMasksWhilePlainTextRetainsSubstringSearch()
    {
        var mocks = new AutoMocker();
        mocks.Setup<IResourceProvider, string>(provider => provider.GetResourceByName(It.IsAny<string>()))
            .Returns("Invalid regular expression.");
        var vm = mocks.CreateInstance<SearchViewModel>();
        vm.IsSearchEnabled = true;
        vm.SearchText = "*.txt;*.log|temp*";
        var specification = Assert.IsType<NodeNameMaskSpecification>(vm.GetSpecification());
        Assert.True(specification.IsSatisfiedBy(new FileModel {Name = "readme.txt"}));
        Assert.False(specification.IsSatisfiedBy(new FileModel {Name = "temp.log"}));
        Assert.False(specification.IsSatisfiedBy(new FileModel {Name = "photo.png"}));
        vm.SearchText = "read";
        Assert.IsType<NodeNameTextSpecification>(vm.GetSpecification());
        vm.IsSearchEnabled = false;
        Assert.IsType<EmptySpecification>(vm.GetSpecification());
    }
}
