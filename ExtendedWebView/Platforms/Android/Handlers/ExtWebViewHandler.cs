using Android.Graphics;
using AApp = Android.App;
using AOS = Android.OS;
using AWebKit = Android.Webkit;

using Java.Interop;

using Microsoft.Maui.Handlers;

using Android.OS;

namespace Com.Bnotech.ExtendedWebView.Platforms.Android.Handlers;
    public class ExtWebViewHandler : ViewHandler<IExtWebView, AWebKit.WebView>
    {
        public static PropertyMapper<IExtWebView, ExtWebViewHandler> ExtWebViewMapper = new PropertyMapper<IExtWebView, ExtWebViewHandler>(ViewHandler.ViewMapper);

        const string JavascriptFunction = "function invokeCSharpAction(data){jsBridge.invokeAction(data);}";

        private JSBridge? _jsBridgeHandler;
        static SynchronizationContext? _sync;

        public ExtWebViewHandler() : base(ExtWebViewMapper)
        {
            _sync = SynchronizationContext.Current;
        }

        private void VirtualView_SourceChanged(object sender, SourceChangedEventArgs e)
        {
            LoadSource(e.Source, PlatformView);
        }

        protected override AWebKit.WebView CreatePlatformView()
        {
            _sync = _sync ?? SynchronizationContext.Current;

            var webView = new AWebKit.WebView(Context);
            _jsBridgeHandler = new JSBridge(this);

            webView.Settings.JavaScriptEnabled = true;
            webView.Settings.DomStorageEnabled = true;

            webView.SetWebViewClient(new JavascriptWebViewClient($"javascript: {JavascriptFunction}", VirtualView));
            webView.SetWebChromeClient(new MultiWindowWebChromeClient()); // Multi-Window Unterstützung
            webView.AddJavascriptInterface(_jsBridgeHandler, "jsBridge");

            if (Build.VERSION.SdkInt >= BuildVersionCodes.M)
            {
                AWebKit.CookieManager.Instance?.SetAcceptThirdPartyCookies(webView, true);
            }
            if (Build.VERSION.SdkInt >= BuildVersionCodes.Kitkat)
            {
#if DEBUG
                AWebKit.WebView.SetWebContentsDebuggingEnabled(true);
#else
                AWebKit.WebView.SetWebContentsDebuggingEnabled(false);
#endif
            }

            return webView;
        }

        protected override void ConnectHandler(AWebKit.WebView platformView)
        {
            base.ConnectHandler(platformView);

            if (VirtualView.Source != null)
            {
                LoadSource(VirtualView.Source, PlatformView);
            }

            VirtualView.SourceChanged += VirtualView_SourceChanged!;
            VirtualView.RequestEvaluateJavaScript += VirtualView_RequestEvaluateJavaScript!;
            VirtualView.RequestSetCookie += VirtualView_RequestSetCookie!;
            VirtualView.RequestRemoveCookie += VirtualView_RequestRemoveCookie!;
            VirtualView.RequestRemoveAllCookies += VirtualView_RequestRemoveAllCookies!;
        }

        private void VirtualView_RequestEvaluateJavaScript(object sender, EvaluateJavaScriptAsyncRequest e)
        {
            _sync?.Post((o) => PlatformView.EvaluateJavascript(e.Script, null), null);
        }

        private void VirtualView_RequestSetCookie(object sender, SetCookieRequestEventArgs e)
        {
            _sync?.Post((o) =>
            {
                var cookieManager = AWebKit.CookieManager.Instance;
                if (cookieManager == null) return;

                var cookieString = $"{e.Name}={e.Value}; Domain={e.Domain}; Path={e.Path}";
                if (e.Expires.HasValue)
                    cookieString += $"; Expires={e.Expires.Value.UtcDateTime:R}";
                if (e.IsSecure)
                    cookieString += "; Secure";
                if (e.IsHttpOnly)
                    cookieString += "; HttpOnly";

                var url = $"https://{e.Domain}{e.Path}";
                cookieManager.SetCookie(url, cookieString);
                cookieManager.Flush();
            }, null);
        }

        private void VirtualView_RequestRemoveCookie(object sender, RemoveCookieRequestEventArgs e)
        {
            _sync?.Post((o) =>
            {
                var cookieManager = AWebKit.CookieManager.Instance;
                if (cookieManager == null) return;

                var url = $"https://{e.Domain}{e.Path}";
                var cookieString = $"{e.Name}=; Domain={e.Domain}; Path={e.Path}; Expires={DateTime.UtcNow.AddDays(-1):R}";
                cookieManager.SetCookie(url, cookieString);
                cookieManager.Flush();
            }, null);
        }

        private void VirtualView_RequestRemoveAllCookies(object sender, RemoveAllCookiesRequestEventArgs e)
        {
            _sync?.Post((o) =>
            {
                var cookieManager = AWebKit.CookieManager.Instance;
                cookieManager?.RemoveAllCookies(null);
                cookieManager?.Flush();
            }, null);
        }

        protected override void DisconnectHandler(AWebKit.WebView platformView)
        {
            base.DisconnectHandler(platformView);

            VirtualView.SourceChanged -= VirtualView_SourceChanged!;
            VirtualView.RequestEvaluateJavaScript -= VirtualView_RequestEvaluateJavaScript!;
            VirtualView.RequestSetCookie -= VirtualView_RequestSetCookie!;
            VirtualView.RequestRemoveCookie -= VirtualView_RequestRemoveCookie!;
            VirtualView.RequestRemoveAllCookies -= VirtualView_RequestRemoveAllCookies!;
            VirtualView.Cleanup();

            _jsBridgeHandler?.Dispose();
            _jsBridgeHandler = null;
        }

        private static void LoadSource(WebViewSource source, AWebKit.WebView control)
        {
            try
            {
                if (source is HtmlWebViewSource html)
                {
                    control.LoadDataWithBaseURL(html.BaseUrl, html.Html, null, "charset=UTF-8", null);
                }
                else if (source is UrlWebViewSource url)
                {
                    control.LoadUrl(url.Url);
                }
            }
            catch { }
        }
    }

    public class JavascriptWebViewClient : AWebKit.WebViewClient
    {
        private readonly string _javascript;
        private object _virtualView;
        
        public JavascriptWebViewClient(string javascript, object virtualView)
        {
            _javascript = javascript;
            _virtualView = virtualView;
        }

        public override void OnPageStarted(AWebKit.WebView? view, string? url, Bitmap? favicon)
        {
            base.OnPageStarted(view, url, favicon);
            view?.EvaluateJavascript(_javascript, null);
        }

        public override void DoUpdateVisitedHistory(AWebKit.WebView? view, string? url, bool isReload)
        {
            base.DoUpdateVisitedHistory(view, url, isReload);
            if (_virtualView is IExtWebView virtualView)
            {
                virtualView.SendUrlChanged(new UrlChangedEventArgs(url: url ?? ""));
            }
        }
    }

    public class JSBridge : Java.Lang.Object
    {
        readonly WeakReference<ExtWebViewHandler> _extWebViewRenderer;

        internal JSBridge(ExtWebViewHandler hybridRenderer)
        {
            _extWebViewRenderer = new WeakReference<ExtWebViewHandler>(hybridRenderer);
        }

        [AWebKit.JavascriptInterface]
        [Export("invokeAction")]
        public void InvokeAction(string data)
        {
            if (_extWebViewRenderer != null && _extWebViewRenderer.TryGetTarget(out var hybridRenderer))
            {
                hybridRenderer.VirtualView.InvokeAction(data);
            }
        }
    }

    public class MultiWindowWebChromeClient : AWebKit.WebChromeClient
    {
        private AApp.AlertDialog? _dialog;

        public override bool OnCreateWindow(AWebKit.WebView view, bool isDialog, bool isUserGesture, AOS.Message resultMsg)
        {
            var newWebView = new AWebKit.WebView(view.Context);
            newWebView.Settings.JavaScriptEnabled = true;
            newWebView.Settings.DomStorageEnabled = true;
            newWebView.SetWebChromeClient(this);

            var transport = (AWebKit.WebView.WebViewTransport)resultMsg.Obj;
            transport.WebView = newWebView;
            resultMsg.SendToTarget();

            _dialog = new AApp.AlertDialog.Builder(view.Context)
                .SetView(newWebView)
                .SetPositiveButton("X", (sender, args) => newWebView.Destroy())
                .Create();
            _dialog.Show();

            return true;
        }

        public override void OnCloseWindow(AWebKit.WebView window)
        {
            window.Destroy();
            _dialog?.Dismiss();
            _dialog = null;
        }
    }
