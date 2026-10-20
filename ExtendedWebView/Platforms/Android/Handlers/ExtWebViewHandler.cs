using Android.Graphics;
using AApp = Android.App;
using AOS = Android.OS;
using AWebKit = Android.Webkit;

using Java.Interop;

using Microsoft.Maui.Handlers;

using Android.OS;

namespace Com.Bnotech.ExtendedWebView.Platforms.Android.Handlers;

    /// <summary>
    /// Android platform handler for <see cref="IExtWebView"/>. Uses <see cref="AWebKit.WebView"/>
    /// with a JavaScript bridge, cookie management, multi-window support, and URL change detection.
    /// </summary>
    public class ExtWebViewHandler : ViewHandler<IExtWebView, AWebKit.WebView>, INativeWebViewHistory
    {
        bool INativeWebViewHistory.CanGoBack => PlatformView?.CanGoBack() ?? false;

        int INativeWebViewHistory.HistoryPosition
        {
            get
            {
                using var history = PlatformView?.CopyBackForwardList();
                return history?.CurrentIndex ?? -1;
            }
        }

        public static PropertyMapper<IExtWebView, ExtWebViewHandler> ExtWebViewMapper = new PropertyMapper<IExtWebView, ExtWebViewHandler>(ViewHandler.ViewMapper);

        /// <summary>JavaScript function injected into every page to enable the JS → C# bridge.</summary>
        const string JavascriptFunction = "function invokeCSharpAction(data){jsBridge.invokeAction(data);}";

        private JSBridge? _jsBridgeHandler;
        private MultiWindowWebChromeClient? _webChromeClient;
        static SynchronizationContext? _sync;

        public ExtWebViewHandler() : base(ExtWebViewMapper)
        {
            _sync = SynchronizationContext.Current;
        }

        /// <summary>Handles source changes by loading the new content into the native WebView.</summary>
        private void VirtualView_SourceChanged(object sender, SourceChangedEventArgs e)
        {
            LoadSource(e.Source, PlatformView);
        }

        /// <summary>
        /// Creates the native Android WebView with JavaScript enabled, DOM storage,
        /// JS bridge interface, multi-window chrome client, third-party cookies, and debug settings.
        /// </summary>
        protected override AWebKit.WebView CreatePlatformView()
        {
            _sync = _sync ?? SynchronizationContext.Current;

            var webView = new AWebKit.WebView(Context);
            _jsBridgeHandler = new JSBridge(this);

            webView.Settings.JavaScriptEnabled = true;
            webView.Settings.DomStorageEnabled = true;
            webView.Settings.SetSupportMultipleWindows(true);

            webView.SetWebViewClient(new JavascriptWebViewClient($"javascript: {JavascriptFunction}", VirtualView));
            _webChromeClient = new MultiWindowWebChromeClient();
            webView.SetWebChromeClient(_webChromeClient);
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

        /// <summary>
        /// Subscribes to all virtual view events and loads the initial source if set.
        /// </summary>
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
            VirtualView.RequestGoBack += VirtualView_RequestGoBack!;
        }

        private void VirtualView_RequestGoBack(object? sender, EventArgs e)
        {
            var sync = _sync
                ?? throw new InvalidOperationException("Back navigation requires a UI synchronization context.");
            var webView = PlatformView;
            sync.Post(_ =>
            {
                if (webView.CanGoBack())
                    webView.GoBack();
            }, null);
        }

        /// <summary>Evaluates JavaScript on the native WebView via the UI synchronization context.</summary>
        private void VirtualView_RequestEvaluateJavaScript(object sender, EvaluateJavaScriptAsyncRequest e)
        {
            _sync?.Post((o) => PlatformView.EvaluateJavascript(e.Script, null), null);
        }

        /// <summary>Sets a cookie using Android's <see cref="AWebKit.CookieManager"/> and flushes to persistent storage.</summary>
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

        /// <summary>Removes a cookie by setting it with a past expiration date via <see cref="AWebKit.CookieManager"/>.</summary>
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

        /// <summary>Removes all cookies via <see cref="AWebKit.CookieManager.RemoveAllCookies"/>.</summary>
        private void VirtualView_RequestRemoveAllCookies(object sender, RemoveAllCookiesRequestEventArgs e)
        {
            _sync?.Post((o) =>
            {
                var cookieManager = AWebKit.CookieManager.Instance;
                cookieManager?.RemoveAllCookies(null);
                cookieManager?.Flush();
            }, null);
        }

        /// <summary>
        /// Unsubscribes all events, cleans up the JS bridge, and disposes native resources.
        /// </summary>
        protected override void DisconnectHandler(AWebKit.WebView platformView)
        {
            _webChromeClient?.CloseAllWindows();
            platformView.SetWebChromeClient(null);
            _webChromeClient?.Dispose();
            _webChromeClient = null;

            base.DisconnectHandler(platformView);

            VirtualView.SourceChanged -= VirtualView_SourceChanged!;
            VirtualView.RequestEvaluateJavaScript -= VirtualView_RequestEvaluateJavaScript!;
            VirtualView.RequestSetCookie -= VirtualView_RequestSetCookie!;
            VirtualView.RequestRemoveCookie -= VirtualView_RequestRemoveCookie!;
            VirtualView.RequestRemoveAllCookies -= VirtualView_RequestRemoveAllCookies!;
            VirtualView.RequestGoBack -= VirtualView_RequestGoBack!;
            VirtualView.Cleanup();

            _jsBridgeHandler?.Dispose();
            _jsBridgeHandler = null;
        }

        /// <summary>Loads a <see cref="WebViewSource"/> (URL or HTML) into the native WebView.</summary>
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

    /// <summary>
    /// Custom <see cref="AWebKit.WebViewClient"/> that injects the JS bridge function on every page start
    /// and detects URL changes via <see cref="DoUpdateVisitedHistory"/>.
    /// </summary>
    public class JavascriptWebViewClient : AWebKit.WebViewClient
    {
        private readonly string _javascript;
        private object _virtualView;
        
        public JavascriptWebViewClient(string javascript, object virtualView)
        {
            _javascript = javascript;
            _virtualView = virtualView;
        }

        /// <summary>Injects the JavaScript bridge function when a page starts loading.</summary>
        public override void OnPageStarted(AWebKit.WebView? view, string? url, Bitmap? favicon)
        {
            base.OnPageStarted(view, url, favicon);
            view?.EvaluateJavascript(_javascript, null);
        }

        /// <summary>Detects URL changes (including SPA/PWA navigation) and notifies the virtual view.</summary>
        public override void DoUpdateVisitedHistory(AWebKit.WebView? view, string? url, bool isReload)
        {
            base.DoUpdateVisitedHistory(view, url, isReload);
            if (_virtualView is IExtWebView virtualView)
            {
                virtualView.SendUrlChanged(new UrlChangedEventArgs(url: url ?? ""));
            }
        }
    }

    /// <summary>
    /// Android JavaScript bridge exposed as <c>jsBridge</c> to web content.
    /// Uses <see cref="WeakReference{T}"/> to the handler to avoid preventing GC.
    /// </summary>
    public class JSBridge : Java.Lang.Object
    {
        readonly WeakReference<ExtWebViewHandler> _extWebViewRenderer;

        internal JSBridge(ExtWebViewHandler hybridRenderer)
        {
            _extWebViewRenderer = new WeakReference<ExtWebViewHandler>(hybridRenderer);
        }

        /// <summary>Called from JavaScript via <c>jsBridge.invokeAction(data)</c>. Routes to <see cref="IExtWebView.InvokeAction"/>.</summary>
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

    /// <summary>
    /// Chrome client that supports multi-window/popup requests by rendering a child WebView
    /// inside an <see cref="AApp.AlertDialog"/>.
    /// </summary>
    public class MultiWindowWebChromeClient : AWebKit.WebChromeClient
    {
        private readonly Dictionary<AWebKit.WebView, PopupWindow> _windows = new();

        /// <summary>Creates a new WebView for popup windows and displays it in a dialog.</summary>
        public override bool OnCreateWindow(AWebKit.WebView? view, bool isDialog, bool isUserGesture, AOS.Message? resultMsg)
        {
            ArgumentNullException.ThrowIfNull(view);
            if (resultMsg?.Obj is not AWebKit.WebView.WebViewTransport transport)
                throw new InvalidOperationException("A popup request requires a WebView transport.");
            var context = view.Context
                ?? throw new InvalidOperationException("A popup request requires an Android context.");

            var newWebView = new AWebKit.WebView(context);
            newWebView.LayoutParameters = new global::Android.Views.ViewGroup.LayoutParams(
                global::Android.Views.ViewGroup.LayoutParams.MatchParent,
                global::Android.Views.ViewGroup.LayoutParams.MatchParent);
            newWebView.Settings.JavaScriptEnabled = true;
            newWebView.Settings.DomStorageEnabled = true;
            newWebView.Settings.SetSupportMultipleWindows(true);
            newWebView.SetWebChromeClient(this);
            if (Build.VERSION.SdkInt >= BuildVersionCodes.M)
                AWebKit.CookieManager.Instance?.SetAcceptThirdPartyCookies(newWebView, true);

            using var builder = new AApp.AlertDialog.Builder(context);
            builder.SetTitle("New window");
            builder.SetView(newWebView);
            builder.SetPositiveButton("X", (sender, args) => CloseWindow(newWebView));
            var dialog = builder.Create()
                ?? throw new InvalidOperationException("Could not create a popup dialog.");
            var client = new PopupWebViewClient(dialog);
            newWebView.SetWebViewClient(client);
            EventHandler dismissed = (sender, args) => CloseWindow(newWebView);
            dialog.DismissEvent += dismissed;
            _windows.Add(newWebView, new PopupWindow(view, dialog, client, dismissed));
            dialog.Show();
            dialog.Window?.SetLayout(
                global::Android.Views.ViewGroup.LayoutParams.MatchParent,
                global::Android.Views.ViewGroup.LayoutParams.MatchParent);

            transport.WebView = newWebView;
            resultMsg.SendToTarget();
            return true;
        }

        /// <summary>Destroys the popup WebView and dismisses the dialog.</summary>
        public override void OnCloseWindow(AWebKit.WebView? window)
        {
            ArgumentNullException.ThrowIfNull(window);
            CloseWindow(window);
        }

        /// <summary>Closes and releases all popup windows owned by this client.</summary>
        internal void CloseAllWindows()
        {
            while (_windows.Count > 0)
                CloseWindow(_windows.Keys.First());
        }

        private void CloseWindow(AWebKit.WebView window)
        {
            if (!_windows.Remove(window, out var popup))
                return;

            foreach (var child in _windows.Where(entry => entry.Value.Parent == window).Select(entry => entry.Key).ToArray())
                CloseWindow(child);

            popup.Dialog.DismissEvent -= popup.Dismissed;
            popup.Dialog.Dismiss();
            window.StopLoading();
            window.SetWebChromeClient(null);
            if (window.Parent is global::Android.Views.ViewGroup parent)
                parent.RemoveView(window);
            window.Destroy();
            window.Dispose();
            popup.Client.Dispose();
            popup.Dialog.Dispose();
        }

        private sealed record PopupWindow(
            AWebKit.WebView Parent,
            AApp.AlertDialog Dialog,
            AWebKit.WebViewClient Client,
            EventHandler Dismissed);

        private sealed class PopupWebViewClient(AApp.AlertDialog dialog) : AWebKit.WebViewClient
        {
            /// <summary>Displays the current host without exposing query strings or payment tokens.</summary>
            public override void DoUpdateVisitedHistory(AWebKit.WebView? view, string? url, bool isReload)
            {
                base.DoUpdateVisitedHistory(view, url, isReload);
                dialog.SetTitle(Uri.TryCreate(url, UriKind.Absolute, out var address) &&
                    !string.IsNullOrEmpty(address.Host) ? address.Host : "New window");
            }
        }
    }
