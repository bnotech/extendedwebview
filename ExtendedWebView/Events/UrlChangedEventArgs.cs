namespace Com.Bnotech.ExtendedWebView;

/// <summary>
/// Event data for <see cref="IExtWebView.UrlChanged"/>. Contains the new URL string
/// detected via platform-specific URL change observation (SPA/PWA route changes).
/// </summary>
public class UrlChangedEventArgs(string url) : EventArgs
{
    public string Url
    {
        get;
        private set;
    } = url;
}
