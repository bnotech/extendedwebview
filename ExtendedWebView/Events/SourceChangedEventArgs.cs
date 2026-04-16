namespace Com.Bnotech.ExtendedWebView;

/// <summary>
/// Event data for <see cref="IExtWebView.SourceChanged"/>. Contains the new <see cref="WebViewSource"/>.
/// </summary>
public class SourceChangedEventArgs(WebViewSource source) : EventArgs
{
    public WebViewSource Source
    {
        get;
        private set;
    } = source;
}
