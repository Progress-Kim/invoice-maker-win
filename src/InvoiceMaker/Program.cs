using System;
using System.Windows.Forms;
using InvoiceMaker.Infrastructure;

namespace InvoiceMaker;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // 창 없이 확인만 하는 모드 (CI에서 실행)
        if (SelfCheck.IsRequested(args))
        {
            return SelfCheck.Run();
        }

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Log.Error("처리되지 않은 예외", e.ExceptionObject as Exception ?? new Exception("알 수 없는 오류"));

        Application.ThreadException += (_, e) => Log.Error("화면 예외", e.Exception);

        try
        {
            Application.Run(new MainForm());
            return 0;
        }
        catch (Exception ex)
        {
            Log.Error("앱 시작", ex);
            MessageBox.Show(
                "계산서 발행기를 시작하지 못했어요." + Environment.NewLine + Environment.NewLine + ex.Message,
                AppConfig.AppTitle,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 1;
        }
    }
}
