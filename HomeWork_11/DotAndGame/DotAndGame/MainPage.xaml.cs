using System.Collections.ObjectModel;
using DotAndGame.Services;

namespace DotAndGame;

public partial class MainPage : ContentPage
{
    private readonly TcpChatClient _client = new();
    private string _userName = string.Empty;

    public ObservableCollection<string> Messages { get; } = new();

    public MainPage()
    {
        InitializeComponent();

        MessagesCollectionView.ItemsSource = Messages;

        _client.MessageReceived += OnMessageReceived;
        _client.Disconnected += OnDisconnected;

        MessageEntry.Completed += SendButton_Clicked;
        Unloaded += (_, _) => _client.Dispose();
    }

    private static string ServerHost =>
        DeviceInfo.Platform == DevicePlatform.Android ? "10.0.2.2" : "127.0.0.1";

    private async void ConnectButton_Clicked(object? sender, EventArgs e)
    {
        string userName = UserNameEntry.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(userName))
        {
            await DisplayAlertAsync("Ошибка", "Введите имя пользователя", "ОК");
            return;
        }

        var button = (Button)sender!;
        button.IsEnabled = false;

        try
        {
            await _client.ConnectAsync(ServerHost, 8888, userName);

            _userName = userName;
            UserNameLabel.Text = $"Пользователь: {userName}";
            Messages.Clear();

            LoginLayout.IsVisible = false;
            ChatLayout.IsVisible = true;
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Ошибка подключения", ex.Message, "ОК");
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    private async void SendButton_Clicked(object? sender, EventArgs e)
    {
        string message = MessageEntry.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(message)) return;

        try
        {
            await _client.SendMessageAsync(message);

            AddMessage($"{_userName}: {message}");
            MessageEntry.Text = string.Empty;
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Ошибка отправки", ex.Message, "ОК");
        }
    }

    private void OnMessageReceived(string message) => AddMessage(message);

    private void AddMessage(string message)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            Messages.Add(message);
            MessagesCollectionView.ScrollTo(
                Messages.Count - 1, position: ScrollToPosition.End, animate: false);
        });
    }

    private void OnDisconnected(string reason)
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            ChatLayout.IsVisible = false;
            LoginLayout.IsVisible = true;

            await DisplayAlertAsync("Соединение потеряно", reason, "ОК");
        });
    }
}