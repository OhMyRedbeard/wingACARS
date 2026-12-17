using System.Windows;
namespace Acars;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        Branding.Apply(Resources);   // before the window is created
        base.OnStartup(e);
    }
}
