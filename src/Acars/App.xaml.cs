using System.Windows;
namespace Acars;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        bool light = Settings.Load().Light;
        Branding.Apply(Resources, light);   // before the window is created
        ThemeMode = light ? ThemeMode.Light : ThemeMode.Dark;
        base.OnStartup(e);
    }
}
