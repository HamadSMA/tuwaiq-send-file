# Local File Drop 📡

Local File Drop is a lightweight Mac Catalyst app built with .NET MAUI that lets you beam files across your Wi-Fi network using a friendly QR code and download link.

![ui of a desktop app to allow sharing files using qr code](./send-file.png)

## ⚙️ Requirements

- macOS with Xcode command line tools
- .NET 8 SDK (`dotnet --version` should report 8.0.x)
- .NET MAUI workload (`dotnet workload install maui`)

## 🚀 Getting Started

```
dotnet restore localDrop.csproj
```

```
dotnet build -f net8.0-maccatalyst localDrop.csproj
```

```
dotnet build -t:Run -f net8.0-maccatalyst localDrop.csproj
```

## ✨ Features

- One-click file picker
- Instant QR code for phone downloads
- Recent-files history with quick re-share buttons
- Light/dark theme toggle with curated palettes
- Copy-to-clipboard helper for the share URL
