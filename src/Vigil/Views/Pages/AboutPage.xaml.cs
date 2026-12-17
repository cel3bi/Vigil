using System.Diagnostics;
using Vigil.Core;

namespace Vigil.Views;

public partial class AboutPage : SettingsPage
{
    public AboutPage()
    {
        InitializeComponent();
        Code.Click += (_, _) =>
        {
            if (TestMode.On) { Log.Write("TEST: not opened."); return; }
            try { Process.Start(new ProcessStartInfo("https://github.com/cel3bi/Vigil") { UseShellExecute = true })?.Dispose(); }
            catch (Exception ex) { Log.Write("Couldn't open the source code: " + ex.GetType().Name); }
        };
    }

    private protected override void Fill() => Version.Text = SelfInstall.Version;
}
