using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using RikerCommander.Services.Abstractions.Databases;
using RikerCommander.Services.Abstractions.Models.Databases;
using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.MainWindow;
using RikerCommander.ViewModels.Services.Implementations;
using RikerCommander.ViewModels.Services.Interfaces;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Services;

public class SqliteVirtualPanelProviderTests
{
    [Theory]
    [InlineData("a.db", true, true)]
    [InlineData("A.SQLITE", true, true)]
    [InlineData("a.sqlite3", true, true)]
    [InlineData("a.db3", true, true)]
    [InlineData("Thumbs.db", false, false)]
    [InlineData("a.txt", true, false)]
    [InlineData("a.zip", true, false)]
    public void CanBrowseRequiresKnownExtensionAndSqliteHeader(string path, bool isSqlite, bool expected)
    {
        var service = new Mock<ISqliteDatabaseService>();
        service.Setup(s => s.IsSqliteDatabase(path)).Returns(isSqlite);
        var provider = new SqliteVirtualPanelProvider(service.Object, new Mock<IDialogService>().Object,
            NullLogger.Instance);

        Assert.Equal(expected, provider.CanBrowse(path));
    }

    [Fact]
    public async Task CreatedPanelShowsObjectsInTableViewerDialog()
    {
        var service = new Mock<ISqliteDatabaseService>();
        var item = new DatabaseObjectInfo("people", DatabaseObjectKind.Table, "people", "CREATE TABLE people(id)");
        service.Setup(s => s.ListObjectsAsync("a.db", It.IsAny<System.Threading.CancellationToken>()))
            .ReturnsAsync(new[] {item});
        var dialogs = new Mock<IDialogService>();
        var provider = new SqliteVirtualPanelProvider(service.Object, dialogs.Object, NullLogger.Instance);

        var panel = Assert.IsType<SqlitePanelViewModel>(
            provider.Create("a.db", new VirtualPanelContext(() => { }, () => "out", null, null)));
        await panel.LoadAsync();
        panel.SelectedEntry = panel.Entries[1];
        panel.OpenCommand.Execute(null);
        panel.SelectedEntry = panel.Entries[1];
        await panel.ViewSelectedAsync();

        Assert.Equal("a.db", panel.DatabasePath);
        dialogs.Verify(d => d.ShowDialogAsync(nameof(TableViewerDialogViewModel),
            It.Is<TableViewerNavigationParameter>(p => p.DatabasePath == "a.db" && p.DatabaseObject == item)));
    }
}
