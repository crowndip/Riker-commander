using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.VisualTree;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.ViewModels.Implementations.Menu;
using Splat;
using Xunit;

namespace RikerCommander.Ui.Tests.Flows;

public class MenuImplementationFilterFlow
{
    [Fact]
    public async Task MenuShowsAndMarksItemsAccordingToImplementationFilter()
    {
        var window = AvaloniaApp.GetMainWindow();
        var service = Locator.Current.GetService<IAppearanceSettingsService>();
        var original = service.GetAppearanceSettings();
        var menu = window.GetVisualDescendants().OfType<Menu>().Single(m => m.Name == "MainMenu");

        try
        {
            await ApplyAsync(service, original.ShowKeyboardShortcuts, MenuImplementationFilter.FullyImplemented);
            var leaves = Leaves(menu).ToArray();
            Assert.Contains(leaves, item => item.IsVisible && Id(item) == MenuCommandIds.SelectAll);
            Assert.Contains(leaves, item => !item.IsVisible && Id(item) == MenuCommandIds.FindFiles);
            Assert.Contains(leaves, item => !item.IsVisible && Id(item) == MenuCommandIds.Pack);
            Assert.Contains(leaves, item => item.IsVisible && Id(item) == MenuCommandIds.SendEmail);
            Assert.DoesNotContain(leaves, item => item.IsVisible && Header(item).StartsWith("* ") &&
                                                Id(item) != MenuCommandIds.Settings);
            Assert.Contains(leaves, item => item.IsVisible && Id(item) == MenuCommandIds.Settings &&
                                          Header(item).StartsWith("* "));
            var topLevel = menu.Items.OfType<MenuItem>().ToDictionary(item => item.Header?.ToString());
            Assert.False(topLevel["Start"].IsVisible);

            await ApplyAsync(service, original.ShowKeyboardShortcuts, MenuImplementationFilter.IncludePartial);
            Assert.All(leaves, item => Assert.True(item.IsVisible));
            Assert.True(topLevel["Start"].IsVisible);
            Assert.Contains(leaves, item => Id(item) == MenuCommandIds.Pack && Header(item).StartsWith("* "));
            Assert.Contains(leaves, item => Id(item) == MenuCommandIds.FindFiles && Header(item).StartsWith("* "));
            var headers = leaves.Select(Header).ToArray();

            await ApplyAsync(service, original.ShowKeyboardShortcuts, MenuImplementationFilter.All);
            Assert.All(leaves, item => Assert.True(item.IsVisible));
            Assert.Equal(headers, leaves.Select(Header).ToArray());
            Assert.DoesNotContain(leaves, item => Header(item).StartsWith("* * "));
            Assert.Contains(leaves, item => Id(item) == MenuCommandIds.SelectAll && !Header(item).StartsWith("*"));
        }
        finally
        {
            await ApplyAsync(service, original.ShowKeyboardShortcuts, original.MenuImplementationFilter);
        }
    }

    private static async Task ApplyAsync(IAppearanceSettingsService service, bool showShortcuts,
        MenuImplementationFilter filter)
    {
        service.SaveAppearanceSettings(new AppearanceSettingsModel(showShortcuts, filter));
        // The menu refreshes through a dispatcher post after the settings event.
        await Task.Delay(300);
        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    private static string Id(MenuItem item) => item.CommandParameter as string ?? item.Tag as string;

    private static string Header(MenuItem item) => item.Header?.ToString() ?? string.Empty;

    private static IEnumerable<MenuItem> Leaves(ItemsControl parent)
    {
        foreach (var item in parent.Items.OfType<MenuItem>())
        {
            if (item.Items.Count == 0)
            {
                yield return item;
                continue;
            }

            foreach (var leaf in Leaves(item))
            {
                yield return leaf;
            }
        }
    }
}
