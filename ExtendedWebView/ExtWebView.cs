namespace Com.Bnotech.ExtendedWebView;

public class ExtWebView : View, IExtWebView
{
    public event EventHandler<SourceChangedEventArgs>? SourceChanged;
    public event EventHandler<JavaScriptActionEventArgs>? JavaScriptAction;
    public event EventHandler<EvaluateJavaScriptAsyncRequest>? RequestEvaluateJavaScript;
    public event EventHandler<WebNavigationEventArgs>? WebViewNavigated;
    public event EventHandler<WebNavigatingEventArgs>? Navigating;
    public event EventHandler<WebNavigatedEventArgs>? Navigated;
    public event EventHandler<UrlChangedEventArgs>? UrlChanged;
    public event EventHandler<SetCookieRequestEventArgs>? RequestSetCookie;
    public event EventHandler<RemoveCookieRequestEventArgs>? RequestRemoveCookie;
    public event EventHandler<RemoveAllCookiesRequestEventArgs>? RequestRemoveAllCookies;
    
    public async Task EvaluateJavaScriptAsync(EvaluateJavaScriptAsyncRequest request)
    {
        await Task.Run(() =>
        {
            RequestEvaluateJavaScript?.Invoke(this, request);
        });
    }

    public void Refresh()
    {
        if (Source == null) return;
        var s = Source;
        Source = null!;
        Source = s;
    }

    public async Task SetCookieAsync(string name, string value, string domain, string path, DateTimeOffset? expires = null, bool isSecure = false, bool isHttpOnly = false)
    {
        await Task.Run(() =>
        {
            RequestSetCookie?.Invoke(this, new SetCookieRequestEventArgs(name, value, domain, path, expires, isSecure, isHttpOnly));
        });
    }

    public Task UpdateCookieAsync(string name, string value, string domain, string path, DateTimeOffset? expires = null, bool isSecure = false, bool isHttpOnly = false)
        => SetCookieAsync(name, value, domain, path, expires, isSecure, isHttpOnly);

    public async Task RemoveCookieAsync(string name, string domain, string path)
    {
        await Task.Run(() =>
        {
            RequestRemoveCookie?.Invoke(this, new RemoveCookieRequestEventArgs(name, domain, path));
        });
    }

    public async Task RemoveAllCookiesAsync()
    {
        await Task.Run(() =>
        {
            RequestRemoveAllCookies?.Invoke(this, new RemoveAllCookiesRequestEventArgs());
        });
    }

    public WebViewSource Source
    {
        get { return (WebViewSource)GetValue(SourceProperty); }
        set { SetValue(SourceProperty, value); }
    }

    public static readonly BindableProperty SourceProperty = BindableProperty.Create(
      propertyName: "Source",
      returnType: typeof(WebViewSource),
      declaringType: typeof(ExtWebView),
      defaultValue: new UrlWebViewSource() { Url = "about:blank" },
      propertyChanged: OnSourceChanged);

    private static void OnSourceChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var view = bindable as ExtWebView;

        bindable.Dispatcher.Dispatch(() =>
        {
            view?.SourceChanged?.Invoke(view, new SourceChangedEventArgs((newValue as WebViewSource)!));
        });
    }

    public void Cleanup()
    {
        JavaScriptAction = null;
    }

    public void InvokeAction(string data)
    {
        JavaScriptAction?.Invoke(this, new JavaScriptActionEventArgs(data));
    }

    public void SendWebViewNavigated(WebNavigatingEventArgs e)
    {
        WebViewNavigated?.Invoke(this, e);
    }

    public void SendNavigated(WebNavigatedEventArgs e)
    {
        Navigated?.Invoke(this, e);
    }

    public void SendNavigating(WebNavigatingEventArgs e)
    {
        Navigating?.Invoke(this, e);
    }

    public void SendUrlChanged(UrlChangedEventArgs e)
    {
        UrlChanged?.Invoke(this, e);
    }
}
