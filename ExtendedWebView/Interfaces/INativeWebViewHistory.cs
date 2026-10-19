namespace Com.Bnotech.ExtendedWebView;

internal interface INativeWebViewHistory
{
    bool CanGoBack { get; }
    int HistoryPosition { get; }
}
