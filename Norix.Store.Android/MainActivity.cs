using Norix.Store.Android.UI;
using System.IO;
using Android.App;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Webkit;
using Norix.Engine.Core;

namespace Norix.Store.Android
{
    [Activity(
        Label = "Norix Store",
        MainLauncher = true,
        Theme = "@android:style/Theme.Material.NoActionBar",
        ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.KeyboardHidden)]
    public sealed class MainActivity : Activity
    {
        private NorixAndroidStoreBridge _bridge;
        private WebView _webView;

        protected override void OnCreate(Bundle savedInstanceState)
        {
            base.OnCreate(savedInstanceState);

            // Nori v1.2.3 çekirdeğini Android'in yazılabilir uygulama klasörüne yönlendir!
            NorixKernel.HostAppName = "NORIX STORE";
            NorixKernel.CustomRuntimeRoot = System.IO.Path.Combine(FilesDir?.AbsolutePath ?? CacheDir?.AbsolutePath ?? "/tmp", "NorixiumRuntime");
            _ = NorixKernel.Current;

            if (Build.VERSION.SdkInt >= BuildVersionCodes.Lollipop && Window != null)
            {
                Window.SetStatusBarColor(Color.ParseColor("#060A14"));
                Window.SetNavigationBarColor(Color.ParseColor("#0A101E"));
            }

            _bridge = new NorixAndroidStoreBridge(this);
            _bridge.Start();

            _webView = new WebView(this);
            _webView.SetBackgroundColor(Color.ParseColor("#060A14"));
            _webView.Settings.JavaScriptEnabled = true;
            _webView.Settings.DomStorageEnabled = true;
            _webView.Settings.AllowFileAccess = true;
            _webView.Settings.MediaPlaybackRequiresUserGesture = false;
            _webView.SetWebViewClient(new WebViewClient());
            _webView.SetWebChromeClient(new WebChromeClient());

            SetContentView(_webView);
        var rootView = Window?.DecorView?.FindViewById(Android.Resource.Id.Content);
        if (rootView != null)
        {
            var insets = NorixLayoutGuard.Normalize(statusBarPx: 64, navBarPx: 64, cutoutPx: 32);
            rootView.SetPadding(insets.LeftPx, insets.TopPx, insets.RightPx, insets.BottomPx);
        }
            _webView.LoadUrl(_bridge.BaseUrl);
        }

        public override void OnBackPressed()
        {
            if (_webView != null && _webView.CanGoBack()) _webView.GoBack();
            else base.OnBackPressed();
        }

        protected override void OnDestroy()
        {
            _bridge?.Dispose();
            NorixKernel.Current.Dispose();
            base.OnDestroy();
        }
    }
}

