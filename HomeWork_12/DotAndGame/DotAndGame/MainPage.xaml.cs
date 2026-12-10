using System.Collections.ObjectModel;
using DotAndGame.Graphics;
using DotAndGame.Services;
using DotAndGame.Shared;

namespace DotAndGame;

public partial class MainPage : ContentPage
{
    private readonly ObservableCollection<Player> _players = new();
    private readonly List<GamePoint> _points = new();

    private readonly GamePointDrawable _drawable = new();

    private TcpGameClient? _client;

    public MainPage()
    {
        InitializeComponent();

        GameCanvas.Drawable = _drawable;
        PlayersCollectionView.ItemsSource = _players;
    }

    private async void ConnectButton_Clicked(
        object sender,
        EventArgs e)
    {
        string name = UserNameEntry.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(name))
        {
            await DisplayAlertAsync(
                "Ошибка",
                "Введите имя игрока.",
                "OK");

            return;
        }

        try
        {
            _client = new TcpGameClient();

            _client.MessageReceived += OnMessageReceived;
            _client.Disconnected += OnDisconnected;

            await _client.ConnectAsync(name);

            LoginLayout.IsVisible = false;
            GameLayout.IsVisible = true;

            GameTitleLabel.Text = $"Игрок: {name}";
        }
        catch (Exception exception)
        {
            if (_client is not null)
            {
                _client.MessageReceived -= OnMessageReceived;
                _client.Disconnected -= OnDisconnected;

                await _client.DisposeAsync();
                _client = null;
            }

            await DisplayAlertAsync(
                "Ошибка подключения",
                exception.Message,
                "OK");
        }
    }

    private void OnMessageReceived(GameMessage message)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            switch (message.Type)
            {
                case "GameState":
                    UpdateGameState(message);
                    break;

                case "Players":
                    UpdatePlayers(message.Players);
                    break;

                case "PointAdded":
                    AddPoint(message);
                    break;
                case "Error":
                    _ = DisplayAlertAsync(
                        "Подключение отклонено",
                        message.Error ?? "Не удалось подключиться к игре.",
                        "OK");
                    break;
            }
        });
    }

    private void UpdateGameState(GameMessage message)
    {
        _players.Clear();

        if (message.Players is not null)
        {
            foreach (Player player in message.Players)
                _players.Add(player);
        }

        _points.Clear();

        if (message.Points is not null)
            _points.AddRange(message.Points);

        RefreshCanvas();
    }

    private void UpdatePlayers(List<Player>? players)
    {
        _players.Clear();

        if (players is null)
            return;

        foreach (Player player in players)
            _players.Add(player);
    }

    private void AddPoint(GameMessage message)
    {
        if (!message.X.HasValue ||
            !message.Y.HasValue ||
            string.IsNullOrWhiteSpace(message.PlayerId) ||
            string.IsNullOrWhiteSpace(message.Color))
        {
            return;
        }

        _points.Add(new GamePoint
        {
            X = message.X.Value,
            Y = message.Y.Value,
            PlayerId = message.PlayerId,
            Color = message.Color
        });

        RefreshCanvas();
    }

    private void RefreshCanvas()
    {
        _drawable.Points = _points.ToList();
        GameCanvas.Invalidate();
    }

    private async void GameCanvas_StartInteraction(
        object sender,
        TouchEventArgs e)
    {
        if (_client is null || e.Touches.Length == 0)
            return;

        PointF touch = e.Touches[0];

        double width = GameCanvas.Width;
        double height = GameCanvas.Height;

        if (width <= 0 || height <= 0)
            return;

        float x = Math.Clamp((float)(touch.X / width), 0f, 1f);
        float y = Math.Clamp((float)(touch.Y / height), 0f, 1f);

        try
        {
            await _client.PlacePointAsync(x, y);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync(
                "Ошибка отправки",
                exception.Message,
                "OK");
        }
    }

    private void OnDisconnected()
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            GameTitleLabel.Text = "Соединение с сервером потеряно";
        });
    }
}
