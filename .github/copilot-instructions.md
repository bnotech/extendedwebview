# Copilot Instructions

## Project

This is a .NET MAUI class library (`Com.Bnotech.ExtendedWebView`) providing an extended WebView control with JavaScript interop, navigation events, cookie management, and URL change detection. It targets `net10.0-android` and `net10.0-ios`.

## Code Style

- Use file-scoped namespaces (`namespace X;`)
- Use primary constructors where applicable (see `SourceChangedEventArgs`, `UrlChangedEventArgs`)
- Nullable reference types are enabled — respect nullability annotations
- Platform-specific code lives under `Platforms/{Android,iOS}/Handlers/` and uses `#if ANDROID` / `#elif IOS` conditional compilation in shared files
- All public types and members must have XML doc comments in English

## Architecture Rules

- All public API surfaces go through the `IExtWebView` interface (`Interfaces/IExtWebView.cs`) — add new members there first, then implement in `ExtWebView`
- EventArgs classes go in `Events/` as individual files, one class per file
- Platform handlers extend `ViewHandler<IExtWebView, TNativeView>` with `CreatePlatformView`, `ConnectHandler`, `DisconnectHandler`
- JS bridge classes must use `WeakReference<ExtWebViewHandler>` to avoid preventing GC of the handler
- Event subscriptions in `ConnectHandler` must be unsubscribed in `DisconnectHandler`
- Register new handlers in `AppBuilderExtensions.cs` behind platform `#if` directives
- New cross-platform methods follow the event-driven pattern: method on `ExtWebView` fires a `Request*` event, platform handler subscribes and executes via `SynchronizationContext.Post`

## Build

```bash
dotnet build ExtendedWebView/ExtendedWebView.csproj
dotnet pack ExtendedWebView/ExtendedWebView.csproj -c Release
```

## .NET Skills

This project benefits from the following skills from [dotnet/skills](https://github.com/dotnet/skills):

- **dotnet-maui** — `dotnet-maui-doctor`, `maui-app-lifecycle`, `maui-dependency-injection`
- **dotnet-msbuild** — `msbuild-antipatterns`

Install via Copilot CLI: `/plugin marketplace add dotnet/skills` then `/plugin install dotnet-maui@dotnet-agent-skills`
