using System;
using System.IO;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using RikerCommander.DependencyInjection;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Styles.Themes;
using RikerCommander.ViewModels.Implementations.Menu;
using RikerCommander.ViewModels.Interfaces;
using RikerCommander.Views;
using Splat;
using Application = Avalonia.Application;

namespace RikerCommander;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);

        LoadSettings();
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            DataContext = GetRequiredService<IMainWindowViewModel>();
            if (DataContext is RikerCommander.ViewModels.Implementations.MainWindowViewModel mainWindowViewModel)
            {
                var startup = Program.StartupOptions;
                if (!string.IsNullOrWhiteSpace(startup.InitialDirectory) && Directory.Exists(startup.InitialDirectory))
                {
                    mainWindowViewModel.ActiveFilesPanelViewModel.CurrentDirectory = Path.GetFullPath(startup.InitialDirectory);
                }
                    }
                    desktop.MainWindow = new MainWindow(DataContext);
                    if (Program.StartupOptions.OpenSearchOnStartup &&
                        DataContext is RikerCommander.ViewModels.Implementations.MainWindowViewModel searchWindowViewModel)
                    {
                        desktop.MainWindow.Opened += (_, _) =>
                            searchWindowViewModel.MenuViewModel.MenuCommand.Execute(MenuCommandIds.FindFiles);
                    }
                }

                base.OnFrameworkInitializationCompleted();
    }

    private void LoadSettings()
    {
        LoadTheme();
        LoadLanguage();
    }

    private void LoadTheme()
    {
        var themeService = GetRequiredService<IThemeService>();
        var selectedTheme = themeService.GetCurrentTheme();

        switch (selectedTheme)
        {
            case Theme.Dark:
                RequestedThemeVariant = ThemeVariant.Dark;
                Styles.Add(new DarkTheme());
                break;
            case Theme.Light:
                RequestedThemeVariant = ThemeVariant.Light;
                Styles.Add(new LightTheme());
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(selectedTheme), selectedTheme, null);
        }
    }

    private static void LoadLanguage()
    {
        var localizationService = GetRequiredService<ILocalizationService>();
        if (localizationService.GetSavedLanguage() is { } savedLanguage)
        {
            var languageManager = GetRequiredService<ILanguageManager>();

            languageManager.SetLanguage(savedLanguage.Code);
        }
    }

    private static T GetRequiredService<T>() => Locator.Current.GetRequiredService<T>();
}