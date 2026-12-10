using System;
using System.IO;

namespace InvoiceMaker.Infrastructure;

/// <summary>
/// 문제가 생겼을 때만 남기는 간단한 기록. %LOCALAPPDATA%\InvoiceMaker\app.log
/// 512KB를 넘으면 이전 기록을 지우고 새로 쓴다.
/// </summary>
public static class Log
{
    private const long MaxBytes = 512 * 1024;
    private static readonly object Gate = new();

    public static void Write(string message)
    {
        try
        {
            lock (Gate)
            {
                string path = AppPaths.LogFile;
                if (File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                {
                    File.Delete(path);
                }

                File.AppendAllText(
                    path,
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // 기록 실패로 앱이 멈추면 안 된다.
        }
    }

    public static void Error(string context, Exception exception)
    {
        Write($"[오류] {context}: {exception.GetType().Name}: {exception.Message}{Environment.NewLine}{exception.StackTrace}");
    }
}
