using System;
using System.Diagnostics;

namespace InvoiceMaker.Infrastructure;

/// <summary>Windows 기본 프로그램으로 링크·폴더·파일을 연다.</summary>
public static class Shell
{
    public static void OpenUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Error("링크 열기: " + url, ex);
        }
    }

    /// <summary>탐색기에서 파일을 선택한 상태로 폴더를 연다.</summary>
    public static void ShowInFolder(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        try
        {
            var startInfo = new ProcessStartInfo("explorer.exe") { UseShellExecute = true };
            startInfo.ArgumentList.Add("/select," + filePath);
            Process.Start(startInfo);
        }
        catch (Exception ex)
        {
            Log.Error("폴더 열기: " + filePath, ex);
        }
    }

    public static void OpenFolder(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Error("폴더 열기: " + folder, ex);
        }
    }
}
