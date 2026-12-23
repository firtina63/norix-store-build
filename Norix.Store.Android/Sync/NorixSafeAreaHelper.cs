using Android.OS;
using Android.Views;
using AndroidX.Core.Graphics;
using AndroidX.Core.View;

namespace Norix.Store.Android.Sync;

public static class NorixSafeAreaHelper
{
    public static void ApplyEdgeToEdgeInsets(Android.App.Activity activity, View rootView)
    {
        if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
            activity.Window?.SetDecorFitsSystemWindows(false);

        ViewCompat.SetOnApplyWindowInsetsListener(rootView, new InsetsListener());
    }

    private sealed class InsetsListener : Java.Lang.Object, IOnApplyWindowInsetsListener
    {
        public WindowInsetsCompat OnApplyWindowInsets(View v, WindowInsetsCompat insets)
        {
            Insets bars = insets.GetInsets(
                WindowInsetsCompat.Type.SystemBars() | WindowInsetsCompat.Type.DisplayCutout()
            );
            v.SetPadding(bars.Left, bars.Top, bars.Right, bars.Bottom);
            return WindowInsetsCompat.CONSUMED;
        }
    }
}
