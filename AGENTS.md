# AGENTS.md

## Project Overview

.NET MAUI library (`Com.Bnotech.ExtendedWebView`) providing an enhanced WebView control with JavaScript interop, navigation events, cookie management, and URL change detection for Android and iOS. Published as NuGet package.

## Architecture

- **`Interfaces/IExtWebView.cs`** — Public API contract. All new members must be added here first.
- **`ExtWebView.cs`** — Cross-platform control implementing `IExtWebView`. Extends MAUI `View` with `BindableProperty` for `Source`, event-driven JS bridge (`InvokeAction`/`JavaScriptAction`), navigation events, and cookie management (`SetCookieAsync`/`UpdateCookieAsync`/`RemoveCookieAsync`/`RemoveAllCookiesAsync`).
- **`Events/`** — EventArgs classes, one per file: `SourceChangedEventArgs`, `UrlChangedEventArgs`, `JavaScriptActionEventArgs`, `SetCookieRequestEventArgs`, `RemoveCookieRequestEventArgs`, `RemoveAllCookiesRequestEventArgs`.
- **`Platforms/Android/Handlers/ExtWebViewHandler.cs`** — Android handler using `Android.Webkit.WebView`. JS bridge via `@JavascriptInterface` + `AddJavascriptInterface`. URL changes detected via `DoUpdateVisitedHistory`. Cookie management via `CookieManager`. Includes `MultiWindowWebChromeClient` for popup/multi-window support (renders child WebView in an `AlertDialog`). Enables `WebContentsDebuggingEnabled` in `DEBUG` builds.
- **`Platforms/iOS/Handlers/ExtWebViewHandler.cs`** — iOS handler using `WKWebView`. JS bridge via `WKScriptMessageHandler`. URL changes detected via KVO observer on `"URL"` property. Cookie management via `WKHttpCookieStore` + `NSHttpCookieStorage.SharedStorage`. Includes `NavigationDelegate` (cookie syncing, navigation events, and a keep-alive timer via `Dispatcher.StartTimer` with `EvaluateJavaScript("1+1;")` every 500ms in `DidFinishNavigation`).
- **`AppBuilderExtensions.cs`** — Registration via `builder.UseExtendedWebView()` using `#if ANDROID`/`#elif IOS` conditional compilation.

## Key Patterns

- **Handler pattern**: Each platform has a `ViewHandler<IExtWebView, NativeView>` subclass with `CreatePlatformView`, `ConnectHandler`, `DisconnectHandler` lifecycle.
- **JS → C# bridge**: Web page calls `invokeCSharpAction(data)` which routes to `IExtWebView.InvokeAction(data)` → `JavaScriptAction` event. The JS function is injected differently per platform (Android: `OnPageStarted`, iOS: `WKUserScript` at document end).
- **C# → JS**: Use `EvaluateJavaScriptAsync(EvaluateJavaScriptAsyncRequest)` which fires `RequestEvaluateJavaScript` event, handled by platform handler via `SynchronizationContext.Post`.
- **Source changes** propagate through `BindableProperty.propertyChanged` → `SourceChanged` event → handler loads URL/HTML. iOS handler deduplicates identical source updates.
- **Cookie management**: `SetCookieAsync`/`UpdateCookieAsync`/`RemoveCookieAsync`/`RemoveAllCookiesAsync` follow the same event-driven pattern as `EvaluateJavaScriptAsync`. `UpdateCookieAsync` delegates to `SetCookieAsync` (setting a cookie with the same name/domain/path overwrites it). On Android, removal sets an expired cookie; on iOS, cookies are matched and deleted from both `WKHttpCookieStore` and `NSHttpCookieStorage`.

## Build & Configuration

- **Targets**: `net10.0-android;net10.0-ios` (MAUI 10.0.41)
- **Namespace**: `Com.Bnotech.ExtendedWebView`
- **Build**: `dotnet build ExtendedWebView/ExtendedWebView.csproj`
- **Pack**: `dotnet pack -c Release` → produces `Com.Bnotech.ExtendedWebView.{version}.nupkg`
- No test project exists in the solution.

## Recommended .NET Skills

Install relevant skills from [dotnet/skills](https://github.com/dotnet/skills) for enhanced AI agent support:

- **`dotnet-maui`** — `dotnet-maui-doctor` (environment diagnostics), `maui-app-lifecycle` (handler lifecycle patterns), `maui-dependency-injection` (service registration via `MauiAppBuilder`)
- **`dotnet-msbuild`** — `msbuild-antipatterns` (csproj hygiene)

Install: `/plugin marketplace add dotnet/skills` → `/plugin install dotnet-maui@dotnet-agent-skills`

## Code Style

- Use file-scoped namespaces (`namespace X;`)
- Use primary constructors where applicable (see `SourceChangedEventArgs`, `UrlChangedEventArgs`)
- Nullable reference types are enabled — respect nullability annotations
- All public types and members must have XML doc comments in English

## When Making Changes

- Any new platform handler must follow the existing `ViewHandler<IExtWebView, T>` pattern and be registered in `AppBuilderExtensions.cs` behind the appropriate `#if` directive.
- New events/methods must be added to both `IExtWebView` interface and `ExtWebView` class, then handled in each platform handler.
- New cross-platform methods follow the event-driven pattern: method on `ExtWebView` fires a `Request*` event, platform handler subscribes and executes via `SynchronizationContext.Post`.
- The `JSBridge` classes use `WeakReference<ExtWebViewHandler>` to avoid preventing GC of the handler — maintain this pattern.
- Resource cleanup happens in `DisconnectHandler` — always unsubscribe events and dispose native resources there.
- New EventArgs classes go in `Events/` as individual files with the same namespace (`Com.Bnotech.ExtendedWebView`).
- All public types and members must have XML doc comments in English.
