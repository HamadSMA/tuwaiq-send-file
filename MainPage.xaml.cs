using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Storage;
using Microsoft.Maui.Graphics;
using localDrop.Services;
using QRCoder;
#if MACCATALYST
using Foundation;
using UIKit;
#endif

namespace localDrop;

public partial class MainPage : ContentPage
{
    readonly FileServer _server = new();
    string? _selectedFilePath;
    bool _isDarkTheme = false;
    const int HistoryLimit = 5;
    public ObservableCollection<SharedFile> History { get; } = new();
    readonly Dictionary<string, string> _darkPalette = new()
    {
        ["PageBackgroundColor"] = "#0E1117",
        ["TitleTextColor"] = "#FFFFFF",
        ["SubtitleTextColor"] = "#A0AEC0",
        ["PrimaryButtonBackgroundColor"] = "#2563EB",
        ["PrimaryButtonTextColor"] = "#FFFFFF",
        ["SecondaryTextColor"] = "#E5E7EB",
        ["CardBackgroundColor"] = "#1F2937",
        ["CardBorderColor"] = "#374151",
        ["UrlTextColor"] = "#93C5FD",
        ["CopyButtonBackgroundColor"] = "#1D4ED8",
        ["CopyButtonTextColor"] = "#FFFFFF",
        ["ProgressTextColor"] = "#A5B4FC",
        ["HistoryBackgroundColor"] = "#111827",
        ["HistoryBorderColor"] = "#1F2937",
        ["EmptyStateTextColor"] = "#6B7280",
        ["ThemeButtonBackgroundColor"] = "#374151",
        ["ThemeButtonTextColor"] = "#F9FAFB"
    };
    readonly Dictionary<string, string> _lightPalette = new()
    {
        ["PageBackgroundColor"] = "#F4F5F7",
        ["TitleTextColor"] = "#111827",
        ["SubtitleTextColor"] = "#4B5563",
        ["PrimaryButtonBackgroundColor"] = "#2563EB",
        ["PrimaryButtonTextColor"] = "#FFFFFF",
        ["SecondaryTextColor"] = "#1F2937",
        ["CardBackgroundColor"] = "#FFFFFF",
        ["CardBorderColor"] = "#E5E7EB",
        ["UrlTextColor"] = "#1D4ED8",
        ["CopyButtonBackgroundColor"] = "#1D4ED8",
        ["CopyButtonTextColor"] = "#FFFFFF",
        ["ProgressTextColor"] = "#1E3A8A",
        ["HistoryBackgroundColor"] = "#FFFFFF",
        ["HistoryBorderColor"] = "#E5E7EB",
        ["EmptyStateTextColor"] = "#94A3B8",
        ["ThemeButtonBackgroundColor"] = "#E5E7EB",
        ["ThemeButtonTextColor"] = "#111827"
    };

    public MainPage()
    {
        InitializeComponent();
        BindingContext = this;
        ApplyTheme(_isDarkTheme);
        _server.Start();
        _server.ProgressChanged += OnServerProgress;
        if (_server.Url != null)
        {
            var url = $"{_server.Url}/download";
            UrlLabel.Text = url;
            UpdateQr(url);
        }
    }

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        SetupPlatformDrop(Handler);
    }

    async void OnSelectFile(object sender, EventArgs e)
    {
        var result = await FilePicker.Default.PickAsync();
        if (result == null)
            return;

        ApplyFileSelection(result.FullPath, result.FileName);
    }

    void OnHistoryShare(object sender, EventArgs e)
    {
        var file = (sender as Button)?.CommandParameter as SharedFile;
        if (file == null)
            return;

        ApplyFileSelection(file.Path, file.Name);
    }

    async void OnCopyLink(object sender, EventArgs e)
    {
        if (_server.Url == null)
            return;

        await Clipboard.SetTextAsync($"{_server.Url}/download");
    }

    async void OnDrop(object sender, DropEventArgs e)
    {
        var text = await e.Data.GetTextAsync();
        if (string.IsNullOrWhiteSpace(text))
            return;

        var segments = text.Replace("\r", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
            return;

        var candidate = segments[0].Trim();
        if (string.IsNullOrEmpty(candidate))
            return;

        string path;
        if (Uri.TryCreate(candidate, UriKind.Absolute, out var uri) && uri.IsFile)
            path = uri.LocalPath;
        else if (File.Exists(candidate))
            path = candidate;
        else
            return;

        ApplyFileSelection(path, Path.GetFileName(path));
    }

    void ApplyFileSelection(string path, string displayName)
    {
        _selectedFilePath = path;
        FileNameLabel.Text = displayName;
        ProgressLabel.Text = $"Ready · {displayName}";
        _server.SetFile(_selectedFilePath);
        if (_server.Url != null)
            UpdateQr($"{_server.Url}/download");
        RecordHistory(displayName, path);
    }

    void UpdateQr(string text)
    {
        var generator = new QRCodeGenerator();
        var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q);
        var qrCode = new PngByteQRCode(data);
        var bytes = qrCode.GetGraphic(20);
        QrImage.Source = ImageSource.FromStream(() => new MemoryStream(bytes));
    }

    partial void SetupPlatformDrop(IElementHandler? handler);

    void RecordHistory(string name, string path)
    {
        var existing = History.FirstOrDefault(x => x.Path == path);
        if (existing != null)
            History.Remove(existing);

        History.Insert(0, new SharedFile(name, path));
        while (History.Count > HistoryLimit)
            History.RemoveAt(History.Count - 1);
    }

    void OnServerProgress(long sent, long total, double speed)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (total <= 0)
            {
                ProgressLabel.Text = "Waiting for transfers";
                return;
            }

            var progressText = $"{FormatBytes(sent)} / {FormatBytes(total)}";
            if (speed > 0)
                progressText += $" ({FormatBytes(speed)}/s)";

            if (sent >= total)
                ProgressLabel.Text = $"Transfer complete · {progressText}";
            else
                ProgressLabel.Text = progressText;
        });
    }

    static string FormatBytes(double bytes)
    {
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        var size = bytes;
        var unit = 0;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }
        return $"{size:0.0} {units[unit]}";
    }

    void OnToggleTheme(object sender, EventArgs e)
    {
        _isDarkTheme = !_isDarkTheme;
        ApplyTheme(_isDarkTheme);
    }

    void ApplyTheme(bool useDark)
    {
        var palette = useDark ? _darkPalette : _lightPalette;
        var resources = Application.Current?.Resources;
        if (resources == null)
            return;

        foreach (var entry in palette)
            resources[entry.Key] = Color.FromArgb(entry.Value);

        ThemeButton.Text = useDark ? "Switch to Light Theme" : "Switch to Dark Theme";
    }
}

#if MACCATALYST
partial class MainPage
{
    UIDropInteraction? _dropInteraction;
    UIView? _dropView;
    FileDropDelegate? _dropDelegate;

    partial void SetupPlatformDrop(IElementHandler? handler)
    {
        _dropDelegate ??= new FileDropDelegate(this);
        _dropInteraction ??= new UIDropInteraction(_dropDelegate);
        if (_dropView != null && _dropInteraction != null)
            _dropView.RemoveInteraction(_dropInteraction);

        _dropView = handler?.PlatformView as UIView;
        if (_dropView != null && _dropInteraction != null)
            _dropView.AddInteraction(_dropInteraction);
    }

    class FileDropDelegate : UIDropInteractionDelegate
    {
        readonly MainPage _page;

        public FileDropDelegate(MainPage page) => _page = page;

        public override UIDropProposal SessionDidUpdate(UIDropInteraction interaction, IUIDropSession session)
        {
            return new UIDropProposal(UIDropOperation.Copy);
        }

        public override void PerformDrop(UIDropInteraction interaction, IUIDropSession session)
        {
            if (session.Items.Length == 0)
                return;

            var item = session.Items[0];
            item.ItemProvider.LoadFileRepresentation("public.data", (url, error) =>
            {
                if (url == null)
                    return;

                var path = url.Path ?? string.Empty;
                if (string.IsNullOrEmpty(path))
                    return;

                MainThread.BeginInvokeOnMainThread(() =>
                {
                    _page.ApplyFileSelection(path, Path.GetFileName(path));
                });
            });
        }
    }
}
#else
partial class MainPage
{
    partial void SetupPlatformDrop(IElementHandler? handler)
    {
    }
}
#endif

public class SharedFile
{
    public string Name { get; }
    public string Path { get; }

    public SharedFile(string name, string path)
    {
        Name = name;
        Path = path;
    }
}
