using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Moq;
using RikerCommander.Ui.Tests.Common;
using RikerCommander.ViewModels.Interfaces.MainWindow.FilePanels;
using RikerCommander.Views.Main;
using Xunit;

namespace RikerCommander.Ui.Tests.Flows;

public class VirtualPanelActionsFlow
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ViewerDefinesButtonsAndShortcutsWithoutArchiveSpecificActions(bool supportsCopy)
    {
        var inspect = CreateCommand();
        var copy = CreateCommand();
        var details = CreateCommand();
        var actions = new List<VirtualPanelAction>
        {
            new("Inspect", inspect.Object, new KeyGesture(Key.F3)),
            new("Details", details.Object, new KeyGesture(Key.I, KeyModifiers.Control))
        };
        if (supportsCopy)
        {
            actions.Add(new VirtualPanelAction("Export", copy.Object, new KeyGesture(Key.F5)));
        }
        var panel = new Mock<IVirtualPanelViewModel>();
        panel.SetupGet(value => value.Actions).Returns(actions);
        var host = new VirtualPanelHost { DataContext = panel.Object };
        var window = new Window { Content = host, Width = 600, Height = 300 };
        try
        {
            window.Show();
            window.UpdateLayout();
            var buttons = host.FindControl<ItemsControl>("ActionButtons")
                .GetVisualDescendants().OfType<Button>().ToArray();
            Assert.Equal(supportsCopy ? new[] {"Inspect [F3]", "Details [Ctrl+I]", "Export [F5]"}
                : new[] {"Inspect [F3]", "Details [Ctrl+I]"}, buttons.Select(button => button.Content));
            Assert.DoesNotContain(buttons, button => button.Content.ToString().Contains("Extract"));

            Click(window, buttons[0]);
            Keyboard.PressKey(window, Key.F3);
            inspect.Verify(command => command.Execute(null), Times.Exactly(2));
            Keyboard.PressKey(window, Key.I, RawInputModifiers.Control);
            details.Verify(command => command.Execute(null), Times.Once);
            Keyboard.PressKey(window, Key.F5);
            copy.Verify(command => command.Execute(null), supportsCopy ? Times.Once() : Times.Never());
            panel.Verify(value => value.ExplainReadOnly(), supportsCopy ? Times.Never() : Times.Once());
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void ButtonsAndShortcutsRespectCommandAvailabilityAndLoading()
    {
        var enabled = true;
        var loading = false;
        var command = new Mock<ICommand>();
        command.Setup(value => value.CanExecute(null)).Returns(() => enabled);
        var close = CreateCommand();
        var panel = new Mock<IVirtualPanelViewModel>();
        panel.SetupGet(value => value.Actions).Returns(new[]
        {
            new VirtualPanelAction("Inspect", command.Object, new KeyGesture(Key.F3))
        });
        panel.SetupGet(value => value.IsLoading).Returns(() => loading);
        panel.SetupGet(value => value.CloseCommand).Returns(close.Object);
        var host = new VirtualPanelHost { DataContext = panel.Object };
        var window = new Window { Content = host, Width = 600, Height = 300 };
        try
        {
            window.Show();
            window.UpdateLayout();
            var button = host.FindControl<ItemsControl>("ActionButtons")
                .GetVisualDescendants().OfType<Button>().Single();
            Click(window, button);
            command.Verify(value => value.Execute(null), Times.Once);
            Assert.True(host.GetVisualDescendants().OfType<TextBox>().Single().Focus());

            enabled = false;
            command.Raise(value => value.CanExecuteChanged += null, EventArgs.Empty);
            Assert.False(button.IsEffectivelyEnabled);
            Keyboard.PressKey(window, Key.F3);
            command.Verify(value => value.Execute(null), Times.Once);

            enabled = true;
            command.Raise(value => value.CanExecuteChanged += null, EventArgs.Empty);
            loading = true;
            panel.Raise(value => value.PropertyChanged += null, new PropertyChangedEventArgs("IsLoading"));
            Assert.False(button.IsEffectivelyEnabled);
            Keyboard.PressKey(window, Key.F3);
            command.Verify(value => value.Execute(null), Times.Once);

            loading = false;
            panel.Raise(value => value.PropertyChanged += null, new PropertyChangedEventArgs("IsLoading"));
            Assert.True(button.IsEffectivelyEnabled);
            Keyboard.PressKey(window, Key.F3);
            command.Verify(value => value.Execute(null), Times.Exactly(2));
            Keyboard.PressKey(window, Key.Escape);
            close.Verify(value => value.Execute(null), Times.Once);
        }
        finally
        {
            window.Close();
        }
    }

    [Theory]
    [InlineData(RawInputModifiers.None)]
    [InlineData(RawInputModifiers.Shift)]
    public void VirtualPaneBlocksEditorAndDesktopAssociationShortcuts(RawInputModifiers modifiers)
    {
        var localCommand = CreateCommand();
        var panel = new Mock<IVirtualPanelViewModel>();
        panel.SetupGet(value => value.Actions).Returns(Array.Empty<VirtualPanelAction>());
        var host = new VirtualPanelHost { DataContext = panel.Object };
        var window = new Window { Content = host, Width = 600, Height = 300 };
        window.KeyDown += (_, _) => localCommand.Object.Execute(null);
        try
        {
            window.Show();
            window.UpdateLayout();
            Assert.True(host.GetVisualDescendants().OfType<TextBox>().Single().Focus());

            Keyboard.PressKey(window, Key.F4, modifiers);

            panel.Verify(value => value.ExplainReadOnly(), Times.Once);
            localCommand.Verify(value => value.Execute(null), Times.Never);
        }
        finally
        {
            window.Close();
        }
    }

    private static Mock<ICommand> CreateCommand()
    {
        var command = new Mock<ICommand>();
        command.Setup(value => value.CanExecute(null)).Returns(true);
        return command;
    }

    private static void Click(Window window, Button button)
    {
        var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window);
        Assert.True(point.HasValue);
        window.MouseDown(point.Value, MouseButton.Left);
        window.MouseUp(point.Value, MouseButton.Left);
    }
}
