namespace Metro2033.Client.WinUI;

/// <summary>WinUI-хост MAUI-приложения.</summary>
public partial class App : MauiWinUIApplication
{
    public App()
    {
        InitializeComponent();
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}