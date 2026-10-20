using CoreGraphics;

using Foundation;

using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

using WebKit;

using UIKit;
using ObjCRuntime;

namespace Com.Bnotech.ExtendedWebView.Platforms.iOS.Handlers;

    /// <summary>
    /// iOS platform handler for <see cref="IExtWebView"/>. Uses <see cref="WKWebView"/>
    /// with a JavaScript bridge via <see cref="IWKScriptMessageHandler"/>, cookie management,
    /// KVO-based URL change detection, and a navigation delegate for cookie syncing and keep-alive.
    /// </summary>
    public class ExtWebViewHandler : ViewHandler<IExtWebView, WKWebView>, INativeWebViewHistory
    {
        bool INativeWebViewHistory.CanGoBack => PlatformView?.CanGoBack ?? false;

        int INativeWebViewHistory.HistoryPosition =>
            PlatformView?.BackForwardList.CurrentItem == null
                ? -1
                : PlatformView.BackForwardList.BackList.Length;

        public static PropertyMapper<IExtWebView, ExtWebViewHandler> ExtWebViewMapper = new PropertyMapper<IExtWebView, ExtWebViewHandler>(ViewHandler.ViewMapper);

        /// <summary>JavaScript function injected at document end to enable the JS → C# bridge via WKScriptMessageHandler.</summary>
        const string JavaScriptFunction = "function invokeCSharpAction(data){window.webkit.messageHandlers.invokeAction.postMessage(data);}";

        private WKUserContentController? _userController;
        private JSBridge? _jsBridgeHandler;
        static SynchronizationContext? _sync;
        private WebViewSource? _currentSource;
        private IDisposable? _observer;
        private MultiWindowUIDelegate? _uiDelegate;
        
        public ExtWebViewHandler() : base(ExtWebViewMapper)
        {
            _sync = SynchronizationContext.Current;
        }

        /// <summary>
        /// Handles source changes with deduplication — skips reload if the new source
        /// is identical to the current one (compares HTML content or URL string).
        /// </summary>
        private void VirtualView_SourceChanged(object sender, SourceChangedEventArgs e)
        {
            var source = e.Source;
            if ((source is HtmlWebViewSource htmla) && (_currentSource is HtmlWebViewSource htmlb))
            {
                if (htmla.Html.Equals(htmlb.Html))
                    return;
            }
            else if ((source is UrlWebViewSource urla) && (_currentSource is UrlWebViewSource urlb))
            {
                if (urla.Url.Equals(urlb.Url))
                    return;
            }

            _currentSource = e.Source;
            LoadSource(e.Source, PlatformView);
        }

        /// <summary>
        /// Creates the native WKWebView with user content controller, JS bridge script,
        /// JavaScript preferences (iOS 14+ vs legacy), and cookie acceptance policy.
        /// </summary>
        protected override WKWebView CreatePlatformView()
        {
            _sync = _sync ?? SynchronizationContext.Current;
            _jsBridgeHandler = new JSBridge(this);
            _userController = new WKUserContentController();

            var script = new WKUserScript(new NSString(JavaScriptFunction), WKUserScriptInjectionTime.AtDocumentEnd, false);

            _userController.AddUserScript(script);
            _userController.AddScriptMessageHandler(_jsBridgeHandler, "invokeAction");
            
            WKWebViewConfiguration config;
            if (UIDevice.CurrentDevice.CheckSystemVersion(14, 0))
            {
                config = new WKWebViewConfiguration { LimitsNavigationsToAppBoundDomains = true, UserContentController = _userController };
                if (config is { DefaultWebpagePreferences: not null })
                    config.DefaultWebpagePreferences.AllowsContentJavaScript = true;
            }
            else
            {
                var prefs = new WKPreferences();
                prefs.JavaScriptEnabled = true;
                config = new WKWebViewConfiguration { UserContentController = _userController, Preferences = prefs };
            }
            config.WebsiteDataStore = WKWebsiteDataStore.DefaultDataStore;
            var webView = new WKWebView(CGRect.Empty, config);

            if (NSHttpCookieStorage.SharedStorage.AcceptPolicy != NSHttpCookieAcceptPolicy.Always)
                NSHttpCookieStorage.SharedStorage.AcceptPolicy = NSHttpCookieAcceptPolicy.Always;

            return webView;
        }

        /// <summary>
        /// Sets up the popup UI delegate, navigation delegate, KVO observer for URL changes,
        /// loads initial source, and subscribes to all virtual view events.
        /// </summary>
        protected override void ConnectHandler(WKWebView platformView)
        {
            base.ConnectHandler(platformView);
            _uiDelegate = new MultiWindowUIDelegate();
            platformView.UIDelegate = _uiDelegate;
            PlatformView.NavigationDelegate = new NavigationDelegate(VirtualView);
            _observer = PlatformView.AddObserver(new Foundation.NSString("URL"), Foundation.NSKeyValueObservingOptions.OldNew, (o) =>
            {
                switch (o.NewValue)
                {
                    case NSUrl url:
                        VirtualView.SendUrlChanged(new UrlChangedEventArgs(url: url.ToString()));
                        break;
                    case NSString urlStr:
                        VirtualView.SendUrlChanged(new UrlChangedEventArgs(url: urlStr));
                        break;
                }
            });
            
            if (VirtualView.Source != null)
            {
                _currentSource = VirtualView.Source;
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
                if (webView.CanGoBack)
                    webView.GoBack();
            }, null);
        }

        /// <summary>Evaluates JavaScript on the native WKWebView via the UI synchronization context.</summary>
        private void VirtualView_RequestEvaluateJavaScript(object sender, EvaluateJavaScriptAsyncRequest e)
        {
            if (_sync == null) return;
            _sync.Post((o) =>
            {
                PlatformView.EvaluateJavaScript(e);
            }, null);
        }

        /// <summary>
        /// Sets a cookie using <see cref="NSHttpCookie"/> properties and adds it to both
        /// the WKWebView's <see cref="WKHttpCookieStore"/> and <see cref="NSHttpCookieStorage.SharedStorage"/>.
        /// </summary>
        private void VirtualView_RequestSetCookie(object sender, SetCookieRequestEventArgs e)
        {
            e.Completion = ExecuteCookieOperationAsync(async cookieStore =>
            {
                using var properties = new NSMutableDictionary();
                properties.SetValueForKey(new NSString(e.Name), NSHttpCookie.KeyName);
                properties.SetValueForKey(new NSString(e.Value), NSHttpCookie.KeyValue);
                properties.SetValueForKey(new NSString(e.Domain), NSHttpCookie.KeyDomain);
                properties.SetValueForKey(new NSString(e.Path), NSHttpCookie.KeyPath);
                if (e.Expires.HasValue)
                    properties.SetValueForKey((NSDate)e.Expires.Value.UtcDateTime, NSHttpCookie.KeyExpires);
                if (e.IsSecure)
                    properties.SetValueForKey(NSObject.FromObject(true), NSHttpCookie.KeySecure);
                if (e.IsHttpOnly)
                    properties.SetValueForKey(NSObject.FromObject(true), new NSString("HttpOnly"));

                using var cookie = NSHttpCookie.CookieFromProperties(properties)
                    ?? throw new ArgumentException("The supplied properties do not define a valid native cookie.");

                await cookieStore.SetCookieAsync(cookie);
                NSHttpCookieStorage.SharedStorage.SetCookie(cookie);
            });
        }

        /// <summary>
        /// Removes a specific cookie by matching name, domain, and path from both
        /// <see cref="WKHttpCookieStore"/> and <see cref="NSHttpCookieStorage.SharedStorage"/>.
        /// </summary>
        private void VirtualView_RequestRemoveCookie(object sender, RemoveCookieRequestEventArgs e)
        {
            if (_sync == null) return;
            _sync.Post((o) =>
            {
                var cookieStore = PlatformView.Configuration.WebsiteDataStore.HttpCookieStore;
                cookieStore.GetAllCookies(cookies =>
                {
                    foreach (var cookie in cookies)
                    {
                        if (cookie.Name == e.Name && cookie.Domain == e.Domain && cookie.Path == e.Path)
                        {
                            cookieStore.DeleteCookie(cookie, null);
                            NSHttpCookieStorage.SharedStorage.DeleteCookie(cookie);
                        }
                    }
                });
            }, null);
        }

        /// <summary>
        /// Removes all cookies from both <see cref="WKHttpCookieStore"/> and <see cref="NSHttpCookieStorage.SharedStorage"/>.
        /// </summary>
        private void VirtualView_RequestRemoveAllCookies(object sender, RemoveAllCookiesRequestEventArgs e)
        {
            e.Completion = ExecuteCookieOperationAsync(async cookieStore =>
            {
                var cookies = await cookieStore.GetAllCookiesAsync();
                await Task.WhenAll(cookies.Select(cookie => cookieStore.DeleteCookieAsync(cookie)));

                foreach (var cookie in NSHttpCookieStorage.SharedStorage.Cookies ?? [])
                {
                    NSHttpCookieStorage.SharedStorage.DeleteCookie(cookie);
                }
            });
        }

        private Task ExecuteCookieOperationAsync(Func<WKHttpCookieStore, Task> operation)
        {
            var sync = _sync
                ?? throw new InvalidOperationException("Cookie operations require a UI synchronization context.");
            var webView = PlatformView;
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            sync.Post(async _ =>
            {
                try
                {
                    await operation(webView.Configuration.WebsiteDataStore.HttpCookieStore);
                    completion.SetResult();
                }
                catch (Exception exception)
                {
                    // Propagate failures from the posted callback to the awaiting caller.
                    completion.SetException(exception);
                }
            }, null);
            return completion.Task;
        }

        /// <summary>
        /// Closes popup windows, unsubscribes all events, disposes the KVO observer, removes user scripts
        /// and script message handlers, and cleans up the JS bridge.
        /// </summary>
        protected override void DisconnectHandler(WKWebView platformView)
        {
            _uiDelegate?.CloseAllWindows();
            platformView.WeakUIDelegate = null;
            _uiDelegate?.Dispose();
            _uiDelegate = null;

            base.DisconnectHandler(platformView);

            VirtualView.SourceChanged -= VirtualView_SourceChanged!;
            VirtualView.RequestEvaluateJavaScript -= VirtualView_RequestEvaluateJavaScript!;
            VirtualView.RequestSetCookie -= VirtualView_RequestSetCookie!;
            VirtualView.RequestRemoveCookie -= VirtualView_RequestRemoveCookie!;
            VirtualView.RequestRemoveAllCookies -= VirtualView_RequestRemoveAllCookies!;
            VirtualView.RequestGoBack -= VirtualView_RequestGoBack!;
            _observer?.Dispose();
            
            _userController?.RemoveAllUserScripts();
            _userController?.RemoveScriptMessageHandler("invokeAction");

            _jsBridgeHandler?.Dispose();
            _jsBridgeHandler = null;
        }


        /// <summary>Loads a <see cref="WebViewSource"/> (URL or HTML) into the native WKWebView.</summary>
        private static void LoadSource(WebViewSource source, WKWebView control)
        {
            if (source is HtmlWebViewSource html)
            {
                System.Diagnostics.Debug.WriteLine("ExtWebViewHandler: Load HTML");
                control.LoadHtmlString(html.Html, new NSUrl(html.BaseUrl ?? "http://localhost", true));
            }
            else if (source is UrlWebViewSource url)
            {
                System.Diagnostics.Debug.WriteLine($"ExtWebViewHandler: Load Url {url.Url}");
                control.LoadRequest(new NSUrlRequest(new NSUrl(url.Url)));
            }

        }

    }

    /// <summary>
    /// iOS JavaScript bridge implementing <see cref="IWKScriptMessageHandler"/>.
    /// Receives messages from web content via <c>window.webkit.messageHandlers.invokeAction.postMessage(data)</c>.
    /// Uses <see cref="WeakReference{T}"/> to the handler to avoid preventing GC.
    /// </summary>
    public class JSBridge : NSObject, IWKScriptMessageHandler
    {
        readonly WeakReference<ExtWebViewHandler> _extWebViewRenderer;

        internal JSBridge(ExtWebViewHandler hybridRenderer)
        {
            _extWebViewRenderer = new WeakReference<ExtWebViewHandler>(hybridRenderer);
        }

        /// <summary>Called by WebKit when JavaScript posts a message to the <c>invokeAction</c> handler.</summary>
        public void DidReceiveScriptMessage(WKUserContentController userContentController, WKScriptMessage message)
        {
            if (_extWebViewRenderer.TryGetTarget(out var hybridRenderer))
            {
                hybridRenderer.VirtualView?.InvokeAction(message.Body.ToString());
            }
        }
    }

    /// <summary>
    /// WKWebView navigation delegate that handles cookie syncing between <see cref="WKHttpCookieStore"/>
    /// and <see cref="NSHttpCookieStorage.SharedStorage"/>, fires navigation events, and runs a
    /// keep-alive timer (<c>EvaluateJavaScript("1+1;")</c> every 500ms) after each navigation.
    /// </summary>
    public class NavigationDelegate : WKNavigationDelegate
    {
        NSMutableArray multiCookieArr = new NSMutableArray();
        IExtWebView VirtualView;

        bool runTimer = true;

        public NavigationDelegate(IExtWebView virtualView)
            : base()
        {
            VirtualView = virtualView;
        }

        /// <summary>
        /// Called when navigation completes. Fires navigated events and starts a keep-alive
        /// timer that periodically evaluates a no-op JavaScript expression.
        /// </summary>
        public override void DidFinishNavigation(WKWebView webView, WKNavigation navigation)
        {
            System.Diagnostics.Debug.WriteLine("DidFinishNavigation: " + webView?.Url?.ToString());
            VirtualView.SendWebViewNavigated(new WebNavigatingEventArgs(WebNavigationEvent.NewPage, VirtualView.Source,
                webView?.Url?.ToString()));
            VirtualView.SendNavigated(new WebNavigatedEventArgs(WebNavigationEvent.NewPage, VirtualView.Source,
                webView?.Url?.ToString(), WebNavigationResult.Success));

            Dispatcher.GetForCurrentThread()?.StartTimer(TimeSpan.FromMilliseconds(500), () =>
            {
                webView?.EvaluateJavaScript("1+1;", null!);
                return runTimer;
            });
        }

        /// <summary>Fires the <see cref="IExtWebView.Navigating"/> event when provisional navigation starts.</summary>
        public override void DidStartProvisionalNavigation(WKWebView webView, WKNavigation navigation)
        {
            VirtualView.SendNavigating(new WebNavigatingEventArgs(WebNavigationEvent.NewPage, VirtualView.Source,
                webView?.Url?.ToString()));
        }

        /// <summary>Logs provisional navigation failures for debugging.</summary>
        public override void DidFailProvisionalNavigation(WKWebView webView, WKNavigation navigation, NSError error)
        {
            System.Diagnostics.Debug.WriteLine(
                $"{error.Code} {error.Domain} {error.HelpAnchor} {error.LocalizedFailureReason}");
        }

        /// <summary>
        /// Syncs cookies from <see cref="WKHttpCookieStore"/> to <see cref="NSHttpCookieStorage.SharedStorage"/>
        /// on every navigation response (iOS 12+), or parses response headers for older versions.
        /// </summary>
        [Foundation.Export("webView:decidePolicyForNavigationResponse:decisionHandler:")]
        public override void DecidePolicy(WKWebView webView, WKNavigationResponse navigationResponse,
            [BlockProxy(typeof(Action))] Action<WKNavigationResponsePolicy> decisionHandler)
        {
            if (UIDevice.CurrentDevice.CheckSystemVersion(12, 0))
            {
                Uri url = navigationResponse.Response.Url!;
                var wKHttpCookieStore = webView.Configuration.WebsiteDataStore.HttpCookieStore;
                System.Diagnostics.Debug.WriteLine("wKHttpCookieStore is :" + wKHttpCookieStore.GetDebugDescription());
                wKHttpCookieStore.GetAllCookies(cookies =>
                {
                    if (cookies.Length > 0)
                    {
                        foreach (NSHttpCookie cookie in cookies)
                        {
                            NSHttpCookieStorage.SharedStorage.SetCookie(cookie);
                        }
                    }
                });
            }
            else
            {
                if (navigationResponse.Response is not NSHttpUrlResponse response) return;
                var cookiesAll =
                    NSHttpCookie.CookiesWithResponseHeaderFields(response.AllHeaderFields, response.Url);
                foreach (var cookie in cookiesAll)
                {
                    var cookieArr = NSArray.FromObjects(cookie.Name, cookie.Value, cookie.Domain, cookie.Path);
                    multiCookieArr.Add(cookieArr);
                }

                System.Diagnostics.Debug.WriteLine("cookie is :" + cookiesAll);
            }

            decisionHandler(WKNavigationResponsePolicy.Allow);
        }
    }
