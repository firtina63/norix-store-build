using System.IO;
using Android.Content;
using Android.Database;
using Android.OS;
using AndroidUri = Android.Net.Uri;

namespace Norix.Store.Android
{
    [ContentProvider(
        new[] { "com.norixium.store.apkprovider" },
        Name = "com.norixium.store.NorixApkFileProvider",
        Exported = false,
        GrantUriPermissions = true)]
    public sealed class NorixApkFileProvider : ContentProvider
    {
        public const string Authority = "com.norixium.store.apkprovider";

        public override bool OnCreate() => true;

        public override string GetType(AndroidUri uri) => "application/vnd.android.package-archive";

        public override ParcelFileDescriptor OpenFile(AndroidUri uri, string mode)
        {
            string fileName = Path.GetFileName(uri?.LastPathSegment ?? string.Empty);
            if (string.IsNullOrWhiteSpace(fileName) || !fileName.EndsWith(".apk", System.StringComparison.OrdinalIgnoreCase))
                throw new Java.IO.FileNotFoundException("Geçersiz APK dosyası.");

            var baseDir = Context?.GetExternalFilesDir(null)?.AbsolutePath ?? Context?.FilesDir?.AbsolutePath ?? string.Empty;
            string fullPath = Path.Combine(baseDir, "apks", fileName);
            if (!File.Exists(fullPath))
                throw new Java.IO.FileNotFoundException($"APK bulunamadı: {fileName}");

            return ParcelFileDescriptor.Open(new Java.IO.File(fullPath), ParcelFileMode.ReadOnly);
        }

        public override ICursor Query(AndroidUri uri, string[] projection, string selection, string[] selectionArgs, string sortOrder) => null;
        public override AndroidUri Insert(AndroidUri uri, ContentValues values) => null;
        public override int Delete(AndroidUri uri, string selection, string[] selectionArgs) => 0;
        public override int Update(AndroidUri uri, ContentValues values, string selection, string[] selectionArgs) => 0;
    }
}
