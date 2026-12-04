using Gwcd.Manager.Ui;

namespace Gwcd.Manager;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        // A janela fecha e volta no mesmo lugar quando o idioma muda.
        MainForm.WindowPlacement? placement = null;
        do
        {
            using var form = new MainForm(placement);
            Application.Run(form);
            placement = form.ReopenAt;
        }
        while (placement is not null);
    }
}
