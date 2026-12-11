using RikerCommander.Services.Windows.Builders;
using Xunit;

namespace RikerCommander.Services.Windows.Tests;

public class WindowsRemovedFileMetadataBuilderFactoryTests
{
    [Fact]
    public void TestCreation()
    {
        var factory = new WindowsRemovedFileMetadataBuilderFactory();
        var builder = factory.Create();

        Assert.NotNull(builder);
        Assert.IsType<WindowsRemovedFileMetadataBuilder>(builder);
    }
}