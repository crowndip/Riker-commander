using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Linux.Specifications;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.Services.Linux.Tests;

public class DesktopFileSpecificationTests
{
    private readonly AutoMocker _autoMocker;

    public DesktopFileSpecificationTests()
    {
        _autoMocker = new AutoMocker();
    }

    [Theory]
    [InlineData("desktop", true)]
    [InlineData("desktop ", false)]
    [InlineData("Desktop", false)]
    [InlineData("DesKtop", false)]
    [InlineData("pdf", false)]
    public void Test(string extension, bool expected)
    {
        var fileModel = new FileModel
        {
            Extension = extension
        };
        var specification = _autoMocker.CreateInstance<DesktopFileSpecification>();
        var actual = specification.IsSatisfiedBy(fileModel);

        Assert.Equal(expected, actual);
    }
}