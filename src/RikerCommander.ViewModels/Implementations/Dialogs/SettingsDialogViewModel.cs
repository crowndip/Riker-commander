using System.Linq;
using System.Windows.Input;
using RikerCommander.Extensions;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Interfaces.Settings;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public class SettingsDialogViewModel : ParameterizedDialogViewModelBase<SettingsDialogNavigationParameter>
{
    private readonly ISettingsViewModel[] _settingsViewModels;

    private int _selectedIndex;

    public ISettingsViewModel TerminalSettingsViewModel { get; set; }

    public ISettingsViewModel GeneralSettingsViewModel { get; set; }
    public ISettingsViewModel IconsSettingsViewModel { get; set; }

    public ISettingsViewModel AppearanceSettingsViewModel { get; set; }
    public ISettingsViewModel EditorSettingsViewModel { get; set; }
    public ISettingsViewModel ArchivePackerSettingsViewModel { get; set; }
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedIndex, value);
            Activate(_settingsViewModels[_selectedIndex]);
        }
    }

    public ICommand SaveCommand { get; }

    public SettingsDialogViewModel(
        ISettingsViewModel generalSettingsViewModel,
        ISettingsViewModel appearanceSettingsViewModel,
        ISettingsViewModel terminalSettingsViewModel,
        ISettingsViewModel iconsSettingsViewModel,
        ISettingsViewModel editorSettingsViewModel,
        ISettingsViewModel archivePackerSettingsViewModel = null)
    {
        EditorSettingsViewModel = editorSettingsViewModel;
        TerminalSettingsViewModel = terminalSettingsViewModel;
        GeneralSettingsViewModel = generalSettingsViewModel;
        IconsSettingsViewModel = iconsSettingsViewModel;
        AppearanceSettingsViewModel = appearanceSettingsViewModel;
        ArchivePackerSettingsViewModel = archivePackerSettingsViewModel;
        // Items in next array should be in same order as 'tabs' in xaml,
        // Otherwise, Activate will called for wrong model.
        // TODO: need to make it more dynamic, and not rely on order in view.
        _settingsViewModels = new[]
        {
            generalSettingsViewModel,
            appearanceSettingsViewModel,
            terminalSettingsViewModel,
            iconsSettingsViewModel,
            editorSettingsViewModel,
            archivePackerSettingsViewModel
        }.Where(viewModel => viewModel is not null).ToArray();

        Activate(_settingsViewModels.First());

        SaveCommand = ReactiveCommand.Create(Save);
    }

    public override void Activate(SettingsDialogNavigationParameter parameter)
    {
        if (parameter.SelectedIndex < 0 || parameter.SelectedIndex >= _settingsViewModels.Length)
        {
            throw new System.ArgumentOutOfRangeException(nameof(parameter), parameter.SelectedIndex,
                "The requested settings tab is not available.");
        }

        SelectedIndex = parameter.SelectedIndex;
    }

    private void Save() =>
        _settingsViewModels
            .Where(vm => vm.IsChanged)
            .ForEach(vm => vm.SaveChanges());

    private static void Activate(ISettingsViewModel settingsViewModel) =>
        settingsViewModel.Activate();
}