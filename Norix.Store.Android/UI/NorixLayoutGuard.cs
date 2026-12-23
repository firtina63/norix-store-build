namespace Norix.Store.Android.UI;

public sealed record SafeAreaPadding(int TopPx, int BottomPx, int LeftPx, int RightPx);

public static class NorixLayoutGuard
{
    public static SafeAreaPadding Normalize(int statusBarPx, int navBarPx, int cutoutPx = 0)
    {
        var top = Math.Max(statusBarPx, cutoutPx) + 12;
        var bottom = Math.Max(navBarPx, 24) + 16;
        return new SafeAreaPadding(top, bottom, 16, 16);
    }
}
