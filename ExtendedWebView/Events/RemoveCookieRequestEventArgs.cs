namespace Com.Bnotech.ExtendedWebView;

public class RemoveCookieRequestEventArgs(string name, string domain, string path) : EventArgs
{
    public string Name { get; private set; } = name;
    public string Domain { get; private set; } = domain;
    public string Path { get; private set; } = path;
}

