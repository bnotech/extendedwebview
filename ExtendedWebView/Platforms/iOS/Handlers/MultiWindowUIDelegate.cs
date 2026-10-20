using CoreGraphics;
using Foundation;
using UIKit;
using WebKit;

namespace Com.Bnotech.ExtendedWebView.Platforms.iOS.Handlers;

internal sealed class MultiWindowUIDelegate : WKUIDelegate
{
    private readonly Dictionary<WKWebView, PopupWindow> _windows = new();

    /// <summary>Creates a separate popup using WebKit's supplied configuration and request.</summary>
    public override WKWebView? CreateWebView(WKWebView webView, WKWebViewConfiguration configuration,
        WKNavigationAction navigationAction, WKWindowFeatures windowFeatures)
    {
        // Keep WebKit's configuration and data store, but do not expose the app's
        // injected scripts or message handlers to payment-provider content.
        var contentController = new WKUserContentController();
        configuration.UserContentController = contentController;
        if (UIDevice.CurrentDevice.CheckSystemVersion(14, 0))
            configuration.LimitsNavigationsToAppBoundDomains = false;
        using var preferences = new WKPreferences { JavaScriptCanOpenWindowsAutomatically = false };
        configuration.Preferences = preferences;

        // Returning the child lets WebKit load the original request, including POST bodies.
        var child = new WKWebView(CGRect.Empty, configuration)
        {
            UIDelegate = this,
            CustomUserAgent = webView.CustomUserAgent,
            TranslatesAutoresizingMaskIntoConstraints = false
        };
        var backgroundColor = UIDevice.CurrentDevice.CheckSystemVersion(13, 0)
            ? UIColor.SystemBackground : UIColor.White;
        var textColor = UIDevice.CurrentDevice.CheckSystemVersion(13, 0)
            ? UIColor.Label : UIColor.Black;
        var container = new UIView
        {
            BackgroundColor = backgroundColor,
            AccessibilityViewIsModal = true,
            TranslatesAutoresizingMaskIntoConstraints = false
        };
        var addressLabel = new UILabel
        {
            Text = navigationAction.Request.Url?.Host ?? "New window",
            TextColor = textColor,
            Lines = 2,
            TranslatesAutoresizingMaskIntoConstraints = false
        };
        var errorLabel = new UILabel
        {
            TextColor = textColor,
            BackgroundColor = backgroundColor,
            Lines = 0,
            Hidden = true,
            TranslatesAutoresizingMaskIntoConstraints = false
        };
        var navigationDelegate = new PopupNavigationDelegate(addressLabel, errorLabel);
        child.NavigationDelegate = navigationDelegate;
        var closeButton = UIButton.FromType(UIButtonType.System);
        closeButton.SetTitle("X", UIControlState.Normal);
        closeButton.AccessibilityLabel = "Close window";
        closeButton.TranslatesAutoresizingMaskIntoConstraints = false;
        EventHandler close = (sender, args) => CloseWindow(child);
        closeButton.TouchUpInside += close;

        container.AddSubview(closeButton);
        container.AddSubview(addressLabel);
        container.AddSubview(child);
        container.AddSubview(errorLabel);
        webView.AddSubview(container);
        NSLayoutConstraint.ActivateConstraints([
            container.TopAnchor.ConstraintEqualTo(webView.TopAnchor),
            container.BottomAnchor.ConstraintEqualTo(webView.BottomAnchor),
            container.LeadingAnchor.ConstraintEqualTo(webView.LeadingAnchor),
            container.TrailingAnchor.ConstraintEqualTo(webView.TrailingAnchor),
            closeButton.TopAnchor.ConstraintEqualTo(container.SafeAreaLayoutGuide.TopAnchor),
            closeButton.TrailingAnchor.ConstraintEqualTo(container.SafeAreaLayoutGuide.TrailingAnchor),
            closeButton.WidthAnchor.ConstraintEqualTo(44),
            closeButton.HeightAnchor.ConstraintEqualTo(44),
            addressLabel.TopAnchor.ConstraintEqualTo(closeButton.TopAnchor),
            addressLabel.BottomAnchor.ConstraintEqualTo(closeButton.BottomAnchor),
            addressLabel.LeadingAnchor.ConstraintEqualTo(container.SafeAreaLayoutGuide.LeadingAnchor, 12),
            addressLabel.TrailingAnchor.ConstraintEqualTo(closeButton.LeadingAnchor, -8),
            child.TopAnchor.ConstraintEqualTo(closeButton.BottomAnchor),
            child.BottomAnchor.ConstraintEqualTo(container.BottomAnchor),
            child.LeadingAnchor.ConstraintEqualTo(container.LeadingAnchor),
            child.TrailingAnchor.ConstraintEqualTo(container.TrailingAnchor),
            errorLabel.TopAnchor.ConstraintEqualTo(child.TopAnchor, 16),
            errorLabel.LeadingAnchor.ConstraintEqualTo(container.SafeAreaLayoutGuide.LeadingAnchor, 16),
            errorLabel.TrailingAnchor.ConstraintEqualTo(container.SafeAreaLayoutGuide.TrailingAnchor, -16)
        ]);
        _windows.Add(child, new PopupWindow(webView, container, closeButton, close,
            addressLabel, errorLabel, navigationDelegate, contentController));
        return child;
    }

    /// <summary>Releases a popup when its page calls <c>window.close()</c>.</summary>
    public override void DidClose(WKWebView webView)
    {
        CloseWindow(webView);
    }

    internal void CloseAllWindows()
    {
        while (_windows.Count > 0)
            CloseWindow(_windows.Keys.First());
    }

    private void CloseWindow(WKWebView window)
    {
        if (!_windows.Remove(window, out var popup))
            return;

        foreach (var child in _windows.Where(entry => entry.Value.Parent == window).Select(entry => entry.Key).ToArray())
            CloseWindow(child);

        popup.CloseButton.TouchUpInside -= popup.Close;
        window.StopLoading();
        window.WeakUIDelegate = null;
        window.WeakNavigationDelegate = null;
        window.RemoveFromSuperview();
        popup.Container.RemoveFromSuperview();
        window.Dispose();
        popup.NavigationDelegate.Dispose();
        popup.ContentController.Dispose();
        popup.CloseButton.Dispose();
        popup.AddressLabel.Dispose();
        popup.ErrorLabel.Dispose();
        popup.Container.Dispose();
    }

    private sealed class PopupNavigationDelegate(UILabel addressLabel, UILabel errorLabel) : WKNavigationDelegate
    {
        /// <summary>Clears previous errors when a new main-document navigation starts.</summary>
        public override void DidStartProvisionalNavigation(WKWebView webView, WKNavigation navigation)
        {
            errorLabel.Hidden = true;
            UpdateAddress(webView);
        }

        /// <summary>Updates the displayed host after a server redirect.</summary>
        public override void DidReceiveServerRedirectForProvisionalNavigation(WKWebView webView, WKNavigation navigation)
        {
            UpdateAddress(webView);
        }

        /// <summary>Displays the host of the completed navigation.</summary>
        public override void DidFinishNavigation(WKWebView webView, WKNavigation navigation)
        {
            UpdateAddress(webView);
        }

        /// <summary>Displays failures that occur before content is committed.</summary>
        public override void DidFailProvisionalNavigation(WKWebView webView, WKNavigation navigation, NSError error)
        {
            ShowError(error);
        }

        /// <summary>Displays failures that occur after content is committed.</summary>
        public override void DidFailNavigation(WKWebView webView, WKNavigation navigation, NSError error)
        {
            ShowError(error);
        }

        /// <summary>Notifies the user if WebKit terminates the content process.</summary>
        public override void ContentProcessDidTerminate(WKWebView webView)
        {
            errorLabel.Text = "The window stopped responding. Close it and try again from checkout.";
            errorLabel.Hidden = false;
        }

        private void UpdateAddress(WKWebView webView)
        {
            addressLabel.Text = webView.Url?.Host ?? "New window";
        }

        private void ShowError(NSError error)
        {
            // Redirects and replacement loads can cancel a previous navigation normally.
            if (error.Domain == "NSURLErrorDomain" && error.Code == (nint)NSUrlError.Cancelled)
                return;

            errorLabel.Text = $"Could not load this window: {error.LocalizedDescription}";
            errorLabel.Hidden = false;
        }
    }

    private sealed record PopupWindow(
        WKWebView Parent,
        UIView Container,
        UIButton CloseButton,
        EventHandler Close,
        UILabel AddressLabel,
        UILabel ErrorLabel,
        PopupNavigationDelegate NavigationDelegate,
        WKUserContentController ContentController);
}
