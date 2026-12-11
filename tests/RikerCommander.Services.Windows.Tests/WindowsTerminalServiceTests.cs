using RikerCommander.DataAccess.Models;
using RikerCommander.DataAccess.Repositories;
using RikerCommander.DataAccess.UnitOfWork;
using RikerCommander.Services.Environment.Interfaces;
using Moq;
using Moq.AutoMock;
using Xunit;

namespace RikerCommander.Services.Windows.Tests;

public class WindowsTerminalServiceTests
{
    private const string Directory = "Dir";

    private readonly AutoMocker _autoMocker;

    public WindowsTerminalServiceTests()
    {
        _autoMocker = new AutoMocker();
    }

    [Fact]
    public void TestOpening()
    {
        const string command = "cmd";
        var args = $"/K \"cd /d {Directory}\"";

        var uowMock = new Mock<IUnitOfWork>();
        uowMock
            .Setup(m => m.GetRepository<TerminalSettings>())
            .Returns(new Mock<IRepository<TerminalSettings>>().Object);
        _autoMocker
            .Setup<IUnitOfWorkFactory, IUnitOfWork>(m => m.Create())
            .Returns(uowMock.Object);
        _autoMocker
            .Setup<IProcessService>(m => m.Run(command, args))
            .Verifiable();

        var terminalService = _autoMocker.CreateInstance<WindowsTerminalService>();

        terminalService.Open(Directory);

        _autoMocker.Verify<IProcessService>(m => m.Run(command, args), Times.Once);
    }
}