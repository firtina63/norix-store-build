using System;
using System.Windows;
using System.Windows.Threading;
using Norix.Engine.Core;
using Norixium.Abstractions.Hybrid;

namespace Norix.Store.PC
{
    public partial class App : Application
    {
        private void Application_Startup(object sender, StartupEventArgs e)
        {
            NorixKernel.HostAppName = "NORIX LAUNCHER";
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            var main = new MainWindow();
            MainWindow = main;
            main.Show();
        }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            try
            {
                NorixKernel.Current.Log("UI-HATA", e.Exception.ToString());
                NorixKernel.Current.Diagnostics.Record(NorixiumDiagnosticSeverity.Error, "Launcher.UI", e.Exception.GetType().Name, e.Exception.Message, e.Exception.StackTrace ?? string.Empty);
            }
            catch { }
            MessageBox.Show(
                $"Bir arayüz hatası yakalandı ve uygulama korundu:\n\n{e.Exception.GetType().Name}: {e.Exception.Message}",
                $"NORIX LAUNCHER {NorixVersion.Tag}",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            e.Handled = true;
        }
    }
}
