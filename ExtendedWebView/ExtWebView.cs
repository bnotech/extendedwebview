namespace Com.Bnotech.ExtendedWebView;

/// <summary>
/// Cross-platform extended WebView control with JavaScript interop, navigation events,
/// cookie management, and URL change detection. Implements <see cref="IExtWebView"/>.
/// </summary>
public class ExtWebView : View, IExtWebView
{
    /// <inheritdoc />
    public event EventHandler<SourceChangedEventArgs>? SourceChanged;
    /// <inheritdoc />
    public event EventHandler<JavaScriptActionEventArgs>? JavaScriptAction;
    /// <inheritdoc />
    public event EventHandler<EvaluateJavaScriptAsyncRequest>? RequestEvaluateJavaScript;
    /// <inheritdoc />
    public event EventHandler<WebNavigationEventArgs>? WebViewNavigated;
    /// <inheritdoc />
    public event EventHandler<WebNavigatingEventArgs>? Navigating;
    /// <inheritdoc />
    public event EventHandler<WebNavigatedEventArgs>? Navigated;
    /// <inheritdoc />
    public event EventHandler<UrlChangedEventArgs>? UrlChanged;
    /// <inheritdoc />
    public event EventHandler<SetCookieRequestEventArgs>? RequestSetCookie;
    /// <inheritdoc />
    public event EventHandler<RemoveCookieRequestEventArgs>? RequestRemoveCookie;
    /// <inheritdoc />
    public event EventHandler<RemoveAllCookiesRequestEventArgs>? RequestRemoveAllCookies;
    /// <inheritdoc />
    public event EventHandler? RequestGoBack;

    /// <inheritdoc />
    public bool CanGoBack => (Handler as INativeWebViewHistory)?.CanGoBack ?? false;

    /// <inheritdoc />
    public int HistoryPosition => (Handler as INativeWebViewHistory)?.HistoryPosition ?? -1;

    /// <inheritdoc />
    public void GoBack()
    {
        var handler = RequestGoBack
            ?? throw new InvalidOperationException("Back navigation requires a connected WebView handler.");
        handler.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    public async Task EvaluateJavaScriptAsync(EvaluateJavaScriptAsyncRequest request)
    {
        await Task.Run(() =>
        {
            RequestEvaluateJavaScript?.Invoke(this, request);
        });
    }

    /// <inheritdoc />
    public void Refresh()
    {
        if (Source == null) return;
        var s = Source;
        Source = null!;
        Source = s;
    }

    /// <inheritdoc />
    public async Task SetCookieAsync(string name, string value, string domain, string path, DateTimeOffset? expires = null, bool isSecure = false, bool isHttpOnly = false)
    {
        var handler = RequestSetCookie
            ?? throw new InvalidOperationException("Setting cookies requires a connected WebView handler.");
        var request = new SetCookieRequestEventArgs(name, value, domain, path, expires, isSecure, isHttpOnly);
        handler.Invoke(this, request);
        await request.Completion;
    }

    /// <inheritdoc />
    public Task UpdateCookieAsync(string name, string value, string domain, string path, DateTimeOffset? expires = null, bool isSecure = false, bool isHttpOnly = false)
        => SetCookieAsync(name, value, domain, path, expires, isSecure, isHttpOnly);

    /// <inheritdoc />
    public async Task RemoveCookieAsync(string name, string domain, string path)
    {
        await Task.Run(() =>
        {
            RequestRemoveCookie?.Invoke(this, new RemoveCookieRequestEventArgs(name, domain, path));
        });
    }

    /// <inheritdoc />
    public async Task RemoveAllCookiesAsync()
    {
        var handler = RequestRemoveAllCookies
            ?? throw new InvalidOperationException("Removing cookies requires a connected WebView handler.");
        var request = new RemoveAllCookiesRequestEventArgs();
        handler.Invoke(this, request);
        await request.Completion;
    }

    /// <summary>
    /// The web content source (URL or HTML) displayed in the WebView.
    /// Changes trigger the <see cref="SourceChanged"/> event, which platform handlers use to load content.
    /// </summary>
    public WebViewSource Source
    {
        get { return (WebViewSource)GetValue(SourceProperty); }
        set { SetValue(SourceProperty, value); }
    }

    /// <summary>
    /// Bindable property for <see cref="Source"/>. Default value is <c>about:blank</c>.
    /// </summary>
    public static readonly BindableProperty SourceProperty = BindableProperty.Create(
      propertyName: "Source",
      returnType: typeof(WebViewSource),
      declaringType: typeof(ExtWebView),
      defaultValue: new UrlWebViewSource() { Url = "about:blank" },
      propertyChanged: OnSourceChanged);

    /// <summary>
    /// Callback for <see cref="SourceProperty"/> changes. Dispatches the <see cref="SourceChanged"/> event on the UI thread.
    /// </summary>
    private static void OnSourceChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var view = bindable as ExtWebView;

        bindable.Dispatcher.Dispatch(() =>
        {
            view?.SourceChanged?.Invoke(view, new SourceChangedEventArgs((newValue as WebViewSource)!));
        });
    }

    /// <inheritdoc />
    public void Cleanup()
    {
        JavaScriptAction = null;
    }

    /// <inheritdoc />
    public void InvokeAction(string data)
    {
        JavaScriptAction?.Invoke(this, new JavaScriptActionEventArgs(data));
    }

    /// <inheritdoc />
    public void SendWebViewNavigated(WebNavigatingEventArgs e)
    {
        WebViewNavigated?.Invoke(this, e);
    }

    /// <inheritdoc />
    public void SendNavigated(WebNavigatedEventArgs e)
    {
        Navigated?.Invoke(this, e);
    }

    /// <inheritdoc />
    public void SendNavigating(WebNavigatingEventArgs e)
    {
        Navigating?.Invoke(this, e);
    }

    /// <inheritdoc />
    public void SendUrlChanged(UrlChangedEventArgs e)
    {
        UrlChanged?.Invoke(this, e);
    }
}
