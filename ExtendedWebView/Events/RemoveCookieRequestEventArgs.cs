namespace Com.Bnotech.ExtendedWebView;

/// <summary>
/// Event data for <see cref="IExtWebView.RequestRemoveCookie"/>. Identifies a specific cookie
/// by name, domain, and path for removal from the platform WebView's cookie store.
/// </summary>
public class RemoveCookieRequestEventArgs(string name, string domain, string path) : EventArgs
{
    public string Name { get; private set; } = name;
    public string Domain { get; private set; } = domain;
    public string Path { get; private set; } = path;
}
