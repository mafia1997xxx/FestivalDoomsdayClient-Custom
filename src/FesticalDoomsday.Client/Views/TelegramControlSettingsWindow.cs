using System.Net.Http.Json;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace FesticalDoomsday.Client.Views;

public sealed class TelegramControlSettingsWindow : Window
{
    private readonly TextBox _serverUrl = new() { Text = "http://127.0.0.1:5000", PlaceholderText = "http://127.0.0.1:5000" };
    private readonly TextBox _apiKey = new() { PlaceholderText = "API key (if configured)" };
    private readonly TextBox _botToken = new() { PlaceholderText = "Leave empty to keep the saved token" };
    private readonly TextBox _superAdmins = new() { PlaceholderText = "Telegram user IDs separated by commas" };
    private readonly TextBox _groups = new() { AcceptsReturn = true, MinHeight = 130, PlaceholderText = "One group per line: GroupName=123456,789012" };
    private readonly CheckBox _disableBot = new() { Content = "Disable the Telegram bot" };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap };

    public TelegramControlSettingsWindow()
    {
        Title = "Telegram bot settings";
        Width = 560;
        Height = 700;
        MinWidth = 460;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.Parse("#101A17"));
        Foreground = Brushes.White;

        var content = new StackPanel { Margin = new Thickness(20), Spacing = 10 };
        content.Children.Add(Heading("Telegram management bot"));
        content.Children.Add(Label("Server API URL"));
        content.Children.Add(_serverUrl);
        content.Children.Add(Label("Server API key"));
        content.Children.Add(_apiKey);
        content.Children.Add(Label("Bot token"));
        content.Children.Add(_botToken);
        content.Children.Add(_disableBot);
        content.Children.Add(Label("SuperAdmin Telegram user IDs (comma-separated)"));
        content.Children.Add(_superAdmins);
        content.Children.Add(Label("GroupName=ManagerTelegramUserIds (one group per line)"));
        content.Children.Add(_groups);
        content.Children.Add(_status);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        var load = new Button { Content = "Load from server", MinWidth = 130 };
        load.Click += async (_, _) => await LoadSettings();
        var save = new Button { Content = "Save settings", MinWidth = 120 };
        save.Click += async (_, _) => await SaveSettings();
        var close = new Button { Content = "Close", MinWidth = 80 };
        close.Click += (_, _) => Close();
        buttons.Children.Add(load);
        buttons.Children.Add(save);
        buttons.Children.Add(close);
        content.Children.Add(buttons);
        Content = new ScrollViewer { Content = content };
    }

    private static TextBlock Heading(string text) => new()
    {
        Text = text,
        FontSize = 20,
        FontWeight = FontWeight.Bold,
        Margin = new Thickness(0, 0, 0, 5)
    };

    private static TextBlock Label(string text) => new()
    {
        Text = text,
        FontWeight = FontWeight.SemiBold,
        Margin = new Thickness(0, 5, 0, -5)
    };

    private async Task LoadSettings()
    {
        try
        {
            using var client = CreateClient();
            using var response = await client.GetAsync(BuildUri("/api/v1/telegram/config"));
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
            var root = document.RootElement;
            _superAdmins.Text = root.TryGetProperty("superAdminIds", out var admins)
                ? string.Join(",", admins.EnumerateArray().Select(value => value.GetInt64())) : string.Empty;
            var lines = new List<string>();
            if (root.TryGetProperty("groupManagerIds", out var groups) && groups.ValueKind == JsonValueKind.Object)
            {
                foreach (var group in groups.EnumerateObject())
                    lines.Add(group.Name + "=" + string.Join(",", group.Value.EnumerateArray().Select(value => value.GetInt64())));
            }
            _groups.Text = string.Join(Environment.NewLine, lines);
            var tokenSet = root.TryGetProperty("botTokenSet", out var tokenState) && tokenState.GetBoolean();
            _status.Text = tokenSet ? "Settings loaded. A token is already saved; leave its field empty to keep it." : "Settings loaded. No bot token is saved.";
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException or UriFormatException)
        {
            _status.Text = "Could not load server settings: " + exception.Message;
        }
    }

    private async Task SaveSettings()
    {
        try
        {
            var superAdmins = ParseIds(_superAdmins.Text ?? string.Empty);
            var groupManagers = ParseGroups(_groups.Text ?? string.Empty);
            var body = new Dictionary<string, object?>
            {
                ["superAdminIds"] = superAdmins,
                ["groupManagerIds"] = groupManagers,
                ["disableBot"] = _disableBot.IsChecked == true
            };
            if (!string.IsNullOrWhiteSpace(_botToken.Text))
                body["botToken"] = _botToken.Text.Trim();
            using var client = CreateClient();
            using var response = await client.PostAsJsonAsync(BuildUri("/api/v1/telegram/config"), body);
            var result = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(ReadError(result));
            _botToken.Text = string.Empty;
            _disableBot.IsChecked = false;
            _status.Text = "Telegram settings saved. Bot polling will use the new access configuration.";
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException or UriFormatException or ArgumentException or InvalidOperationException)
        {
            _status.Text = "Could not save server settings: " + exception.Message;
        }
    }

    private HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        if (!string.IsNullOrWhiteSpace(_apiKey.Text))
            client.DefaultRequestHeaders.TryAddWithoutValidation("X-API-Key", _apiKey.Text.Trim());
        return client;
    }

    private Uri BuildUri(string path)
    {
        var baseUrl = (_serverUrl.Text ?? string.Empty).Trim().TrimEnd('/');
        if (!Uri.TryCreate(baseUrl + path, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new UriFormatException("Enter a valid HTTP or HTTPS server URL.");
        return uri;
    }

    private static List<long> ParseIds(string text)
    {
        var values = text.Split([',', ';', ' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries);
        var ids = new List<long>();
        foreach (var value in values)
        {
            if (!long.TryParse(value, out var id) || id <= 0)
                throw new ArgumentException($"'{value}' is not a positive Telegram user ID.");
            ids.Add(id);
        }
        return ids.Distinct().ToList();
    }

    private static Dictionary<string, List<long>> ParseGroups(string text)
    {
        var result = new Dictionary<string, List<long>>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = line.IndexOf('=');
            if (separator <= 0)
                throw new ArgumentException($"Invalid group assignment '{line}'. Use GroupName=123,456.");
            var name = line[..separator].Trim();
            if (name.Length > 100)
                throw new ArgumentException("Group names must be at most 100 characters.");
            if (!result.TryAdd(name, ParseIds(line[(separator + 1)..])))
                throw new ArgumentException($"Group '{name}' is listed more than once.");
        }
        return result;
    }

    private static string ReadError(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.GetProperty("error").GetProperty("message").GetString() ?? "The server rejected the request.";
        }
        catch (JsonException)
        {
            return "The server rejected the request.";
        }
    }
}
