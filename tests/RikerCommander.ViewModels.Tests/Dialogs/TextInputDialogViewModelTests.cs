using RikerCommander.ViewModels.Implementations.Dialogs;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using Xunit;

namespace RikerCommander.ViewModels.Tests.Dialogs;

public class TextInputDialogViewModelTests
{
    [Fact]
    public void ActivateLoadsPromptAndInitialValue()
    {
        var viewModel = new TextInputDialogViewModel();

        viewModel.Activate(new TextInputNavigationParameter("Title", "Prompt", "*.txt"));

        Assert.Equal("Title", viewModel.Title);
        Assert.Equal("Prompt", viewModel.Prompt);
        Assert.Equal("*.txt", viewModel.Text);
        Assert.True(viewModel.ConfirmCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ConfirmRejectsEmptyValues(string value)
    {
        var viewModel = new TextInputDialogViewModel();
        viewModel.Activate(new TextInputNavigationParameter("Title", "Prompt"));
        viewModel.Text = value;

        Assert.False(viewModel.ConfirmCommand.CanExecute(null));
    }

    [Fact]
    public void ConfirmReturnsTrimmedValue()
    {
        var viewModel = new TextInputDialogViewModel();
        viewModel.Activate(new TextInputNavigationParameter("Title", "Prompt", " value "));
        string result = null;
        viewModel.CloseRequested += (_, args) => result = args.Result.Text;

        viewModel.ConfirmCommand.Execute(null);

        Assert.Equal("value", result);
    }

    [Fact]
    public void ConfirmAllowsEmptyValueWhenRequested()
    {
        var viewModel = new TextInputDialogViewModel();
        viewModel.Activate(new TextInputNavigationParameter("Title", "Prompt", "label", allowEmpty: true));
        viewModel.Text = string.Empty;
        string result = null;
        viewModel.CloseRequested += (_, args) => result = args.Result.Text;

        Assert.True(viewModel.ConfirmCommand.CanExecute(null));
        viewModel.ConfirmCommand.Execute(null);

        Assert.Equal(string.Empty, result);
    }
}
