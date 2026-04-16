namespace Com.Bnotech.ExtendedWebView;

public class SourceChangedEventArgs(WebViewSource source) : EventArgs
{
    public WebViewSource Source
    {
        get;
        private set;
    } = source;
}

