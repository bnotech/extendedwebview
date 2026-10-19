namespace Com.Bnotech.ExtendedWebView;

/// <summary>
/// Event data for <see cref="IExtWebView.RequestRemoveAllCookies"/>. Signals the platform handler
/// to remove all cookies from both the WebView cookie store and shared storage.
/// </summary>
public class RemoveAllCookiesRequestEventArgs : EventArgs
{
    internal Task Completion { get; set; } = Task.CompletedTask;
}
