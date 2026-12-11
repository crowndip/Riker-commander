using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.ViewModels.Configuration;
using RikerCommander.ViewModels.Implementations.Dialogs.Comparers;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using DynamicData;
using ReactiveUI.Binding.Reactive;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public partial class OpenWithDialogViewModel : ParameterizedDialogViewModelBaseAsync<OpenWithDialogResult, OpenWithNavigationParameter>
{
    private readonly IApplicationService _applicationService;

    private readonly ObservableCollection<ApplicationModel> _recommendedApplications;
    private readonly ObservableCollection<ApplicationModel> _otherApplications;

    private ApplicationModel SelectedApplication => SelectedDefaultApplication ?? SelectedOtherApplication;

    public IEnumerable<ApplicationModel> RecommendedApplications => _recommendedApplications;

    public IEnumerable<ApplicationModel> OtherApplications => _otherApplications.Where(Filter);

    [Reactive] private ApplicationModel _selectedDefaultApplication;

    [Reactive] private ApplicationModel _selectedOtherApplication;

    [Reactive(SetModifier = AccessModifier.Private)] private string _openFileExtension;

    [Reactive] private string _applicationName;

    [Reactive] private bool _isDefaultApplication;

    public ICommand SelectCommand { get; }

    public OpenWithDialogViewModel(
        IApplicationService applicationService,
        OpenWithDialogConfiguration configuration)
    {
        _applicationService = applicationService;

        _recommendedApplications = new ObservableCollection<ApplicationModel>();
        _otherApplications = new ObservableCollection<ApplicationModel>();

        var canSelect = this.WhenAnyValue(x => x.SelectedDefaultApplication,
            x => x.SelectedOtherApplication,
            CheckIfSelectedApplicationIsValid);

        SelectCommand = ReactiveCommand.Create(SelectApplication, canSelect);

        this
            .WhenAnyValue(vm => vm.ApplicationName)
            .Throttle(TimeSpan.FromMilliseconds(configuration.SearchTimeoutMs))
            .Subscribe(_ => this.RaisePropertyChanged(nameof(OtherApplications)));
    }

    public override async Task ActivateAsync(OpenWithNavigationParameter parameter,
        CancellationToken cancellationToken = default)
    {
        OpenFileExtension = parameter.FileExtension;

        var associatedApps = await _applicationService.GetAssociatedApplicationsAsync(OpenFileExtension);
        _recommendedApplications.AddRange(associatedApps);

        var installedApps = await _applicationService.GetInstalledApplicationsAsync();
        var comparer = GetAppsComparer();
        var otherApps = installedApps
            .Except(_recommendedApplications, comparer)
            .OrderBy(a => a.DisplayName);
        _otherApplications.AddRange(otherApps);

        ApplicationModel selectedApplication;

        if (parameter.Application is null)
        {
            selectedApplication = _recommendedApplications.FirstOrDefault();
        }
        else
        {
            selectedApplication = FindApplication(_recommendedApplications, parameter.Application);
            if (selectedApplication is null)
            {
                selectedApplication = FindApplication(_otherApplications, parameter.Application);
                if (selectedApplication is not null)
                {
                    _otherApplications.Remove(selectedApplication);
                }
            }
            else
            {
                _recommendedApplications.Remove(selectedApplication);
            }

            _recommendedApplications.Insert(0, selectedApplication);
        }

        SelectedDefaultApplication = selectedApplication;

        this.RaisePropertyChanged(nameof(OtherApplications));

        static ApplicationModel FindApplication(IEnumerable<ApplicationModel> applications, ApplicationModel application) =>
            applications.FirstOrDefault(m => m.DisplayName == application.DisplayName);
    }

    private bool Filter(ApplicationModel model) =>
        string.IsNullOrEmpty(ApplicationName)
        || model.DisplayName.Contains(ApplicationName, StringComparison.InvariantCultureIgnoreCase);

    private static IEqualityComparer<ApplicationModel> GetAppsComparer() =>
        new ApplicationModelComparer();

    private void SelectApplication() =>
        Close(new OpenWithDialogResult(OpenFileExtension, SelectedApplication, IsDefaultApplication));

    private static bool CheckIfSelectedApplicationIsValid(ApplicationModel defaultApp, ApplicationModel otherApp) =>
        (defaultApp ?? otherApp) is not null;
}