namespace Com.Bnotech.ExtendedWebView;

/// <summary>
/// Event data for <see cref="IExtWebView.RequestSetCookie"/>. Contains all properties
/// needed to create a cookie on the platform WebView's cookie store.
/// </summary>
public class SetCookieRequestEventArgs(string name, string value, string domain, string path, DateTimeOffset? expires = null, bool isSecure = false, bool isHttpOnly = false) : EventArgs
{
    internal Task Completion { get; set; } = Task.CompletedTask;

    public string Name { get; private set; } = name;
    public string Value { get; private set; } = value;
    public string Domain { get; private set; } = domain;
    public string Path { get; private set; } = path;
    public DateTimeOffset? Expires { get; private set; } = expires;
    public bool IsSecure { get; private set; } = isSecure;
    public bool IsHttpOnly { get; private set; } = isHttpOnly;
}
