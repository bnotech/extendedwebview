namespace Com.Bnotech.ExtendedWebView;

public class UrlChangedEventArgs(string url) : EventArgs
{
    public string Url
    {
        get;
        private set;
    } = url;
}

