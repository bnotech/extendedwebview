namespace Com.Bnotech.ExtendedWebView;

/// <summary>
/// Event data for <see cref="IExtWebView.JavaScriptAction"/>. Contains the string payload
/// sent from JavaScript via <c>invokeCSharpAction(data)</c>.
/// </summary>
public class JavaScriptActionEventArgs : EventArgs
{
    public string Payload { get; private set; }

    public JavaScriptActionEventArgs(string payload)
    {
        Payload = payload;
    }
}
