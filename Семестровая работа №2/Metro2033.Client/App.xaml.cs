namespace Metro2033.Client;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new MainPage())
        {
            Title = "Метро 2033 — сетевая партия",
            Width = 1480,
            Height = 940,
            MinimumWidth = 980,
            MinimumHeight = 680
        };
    }
}