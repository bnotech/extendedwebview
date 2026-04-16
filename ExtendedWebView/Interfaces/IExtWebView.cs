namespace Com.Bnotech.ExtendedWebView;

public interface IExtWebView : IView
{
    event EventHandler<SourceChangedEventArgs>? SourceChanged;
    event EventHandler<JavaScriptActionEventArgs>? JavaScriptAction;
    event EventHandler<EvaluateJavaScriptAsyncRequest>? RequestEvaluateJavaScript;
    event EventHandler<WebNavigationEventArgs>? WebViewNavigated;
    event EventHandler<WebNavigatingEventArgs>? Navigating;
    event EventHandler<WebNavigatedEventArgs>? Navigated;
    event EventHandler<UrlChangedEventArgs>? UrlChanged;
    event EventHandler<SetCookieRequestEventArgs>? RequestSetCookie;
    event EventHandler<RemoveCookieRequestEventArgs>? RequestRemoveCookie;
    event EventHandler<RemoveAllCookiesRequestEventArgs>? RequestRemoveAllCookies;
    
    void Refresh();
    Task SetCookieAsync(string name, string value, string domain, string path, DateTimeOffset? expires = null, bool isSecure = false, bool isHttpOnly = false);
    Task UpdateCookieAsync(string name, string value, string domain, string path, DateTimeOffset? expires = null, bool isSecure = false, bool isHttpOnly = false);
    Task RemoveCookieAsync(string name, string domain, string path);
    Task RemoveAllCookiesAsync();

    Task EvaluateJavaScriptAsync(EvaluateJavaScriptAsyncRequest request);

    WebViewSource Source { get; set; }

    void Cleanup();

    void InvokeAction(string data);

    void SendWebViewNavigated(WebNavigatingEventArgs e);
    void SendNavigated(WebNavigatedEventArgs e);
    void SendNavigating(WebNavigatingEventArgs e);
    void SendUrlChanged(UrlChangedEventArgs e);
}

