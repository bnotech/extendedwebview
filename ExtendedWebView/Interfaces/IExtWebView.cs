namespace Com.Bnotech.ExtendedWebView;

/// <summary>
/// Defines the contract for the extended WebView control.
/// All public API surfaces must be added here first, then implemented in <see cref="ExtWebView"/>
/// and handled in each platform handler.
/// </summary>
public interface IExtWebView : IView
{
    /// <summary>Raised when the <see cref="Source"/> bindable property changes.</summary>
    event EventHandler<SourceChangedEventArgs>? SourceChanged;
    /// <summary>Raised when JavaScript calls <c>invokeCSharpAction(data)</c> from the web page.</summary>
    event EventHandler<JavaScriptActionEventArgs>? JavaScriptAction;
    /// <summary>Raised to request JavaScript evaluation on the platform WebView. Handled by platform handlers.</summary>
    event EventHandler<EvaluateJavaScriptAsyncRequest>? RequestEvaluateJavaScript;
    /// <summary>Raised after a web navigation completes (legacy event using <see cref="WebNavigatingEventArgs"/>).</summary>
    event EventHandler<WebNavigationEventArgs>? WebViewNavigated;
    /// <summary>Raised when a navigation is about to start.</summary>
    event EventHandler<WebNavigatingEventArgs>? Navigating;
    /// <summary>Raised when a navigation has completed.</summary>
    event EventHandler<WebNavigatedEventArgs>? Navigated;
    /// <summary>Raised when the displayed URL changes (e.g., SPA/PWA route changes).</summary>
    event EventHandler<UrlChangedEventArgs>? UrlChanged;
    /// <summary>Raised to request setting a cookie on the platform WebView. Handled by platform handlers.</summary>
    event EventHandler<SetCookieRequestEventArgs>? RequestSetCookie;
    /// <summary>Raised to request removal of a specific cookie. Handled by platform handlers.</summary>
    event EventHandler<RemoveCookieRequestEventArgs>? RequestRemoveCookie;
    /// <summary>Raised to request removal of all cookies. Handled by platform handlers.</summary>
    event EventHandler<RemoveAllCookiesRequestEventArgs>? RequestRemoveAllCookies;
    /// <summary>Raised to request native back navigation. Handled by platform handlers.</summary>
    event EventHandler? RequestGoBack;

    /// <summary>Whether the native WebView can navigate back. Read on the UI thread.</summary>
    bool CanGoBack { get; }

    /// <summary>
    /// Gets the zero-based position in the native back/forward list, or -1 when no native
    /// history entry is available. Read on the UI thread after navigation completes.
    /// This is not a persistent entry identifier; it may change when native history is pruned or replaced.
    /// </summary>
    int HistoryPosition { get; }

    /// <summary>
    /// Requests native back navigation if possible. Does not await navigation completion;
    /// read history in <see cref="Navigated"/>. Must be called on the UI thread with a connected handler.
    /// </summary>
    void GoBack();

    /// <summary>Forces a reload of the current <see cref="Source"/> by resetting and re-applying it.</summary>
    void Refresh();

    /// <summary>
    /// Sets a cookie in the platform WebView's cookie store. On iOS, completes only after
    /// the native WKHttpCookieStore completion callback and the shared storage update.
    /// Requires a connected handler.
    /// </summary>
    /// <param name="name">Cookie name.</param>
    /// <param name="value">Cookie value.</param>
    /// <param name="domain">Cookie domain (e.g., <c>.example.com</c>).</param>
    /// <param name="path">Cookie path (e.g., <c>/</c>).</param>
    /// <param name="expires">Optional expiration date. Omit for session cookies.</param>
    /// <param name="isSecure">Whether the cookie requires HTTPS.</param>
    /// <param name="isHttpOnly">Whether the cookie is inaccessible to JavaScript.</param>
    Task SetCookieAsync(string name, string value, string domain, string path, DateTimeOffset? expires = null, bool isSecure = false, bool isHttpOnly = false);

    /// <summary>Updates an existing cookie. Equivalent to <see cref="SetCookieAsync"/> (overwrites by name/domain/path).</summary>
    Task UpdateCookieAsync(string name, string value, string domain, string path, DateTimeOffset? expires = null, bool isSecure = false, bool isHttpOnly = false);

    /// <summary>Removes a specific cookie identified by name, domain, and path.</summary>
    Task RemoveCookieAsync(string name, string domain, string path);

    /// <summary>
    /// Removes all cookies from the platform WebView's cookie store. On iOS, completes only
    /// after all native deletion callbacks and shared storage deletion. Requires a connected handler.
    /// </summary>
    Task RemoveAllCookiesAsync();

    /// <summary>Evaluates a JavaScript expression in the WebView.</summary>
    /// <param name="request">The JavaScript evaluation request containing the script to execute.</param>
    Task EvaluateJavaScriptAsync(EvaluateJavaScriptAsyncRequest request);

    /// <summary>The web content source (URL or HTML) to display.</summary>
    WebViewSource Source { get; set; }

    /// <summary>Cleans up event handlers. Called during handler disconnection.</summary>
    void Cleanup();

    /// <summary>Invoked by the JS bridge when JavaScript calls <c>invokeCSharpAction(data)</c>.</summary>
    /// <param name="data">The string payload sent from JavaScript.</param>
    void InvokeAction(string data);

    /// <summary>Sends a web navigation event from the platform handler to subscribers.</summary>
    void SendWebViewNavigated(WebNavigatingEventArgs e);
    /// <summary>Sends a navigated event from the platform handler to subscribers.</summary>
    void SendNavigated(WebNavigatedEventArgs e);
    /// <summary>Sends a navigating event from the platform handler to subscribers.</summary>
    void SendNavigating(WebNavigatingEventArgs e);
    /// <summary>Sends a URL changed event from the platform handler to subscribers.</summary>
    void SendUrlChanged(UrlChangedEventArgs e);
}
