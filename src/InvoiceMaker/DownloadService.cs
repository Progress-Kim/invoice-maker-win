using System;
using System.IO;
using System.Windows.Forms;
using InvoiceMaker.Infrastructure;
using InvoiceMaker.Logic;
using Microsoft.Web.WebView2.Core;

namespace InvoiceMaker;

/// <summary>
/// 페이지의 PNG 내보내기(blob:)처럼 WebView2가 시작하는 다운로드를 처리한다.
/// 사용자의 "다운로드" 폴더에 겹치지 않는 이름으로 저장하고, 끝나면 아래 알림 막대로 알려 준다.
/// </summary>
internal sealed class DownloadService
{
    private readonly Control _dispatcher;
    private readonly Action<string, int, ToastAction[]> _notify;

    public DownloadService(Control dispatcher, Action<string, int, ToastAction[]> notify)
    {
        _dispatcher = dispatcher;
        _notify = notify;
    }

    public void Handle(CoreWebView2DownloadStartingEventArgs e)
    {
        string? targetPath = null;
        try
        {
            string folder = KnownFolders.Downloads();
            string fileName = Naming.SafeFileName(e.ResultFilePath);
            targetPath = Naming.UniquePath(folder, fileName);

            e.ResultFilePath = targetPath;
            // WebView2 기본 다운로드 UI 대신 앱 알림 막대로 알린다. 다운로드 자체는 그대로 진행된다.
            e.Handled = true;

            Log.Write("다운로드 시작: " + targetPath);

            CoreWebView2DownloadOperation operation = e.DownloadOperation;
            string watchedPath = targetPath;
            operation.StateChanged += (_, _) => BeginOnUiThread(() => OnStateChanged(operation, watchedPath));
        }
        catch (Exception ex)
        {
            Log.Error("다운로드 준비", ex);
            // 준비에 실패하면 WebView2 기본 동작(기본 저장 창)에 맡긴다.
            e.Handled = false;
            _notify("저장 위치를 정하지 못해 기본 저장 창으로 넘어갈게요.", 8, Array.Empty<ToastAction>());
        }
    }

    private void OnStateChanged(CoreWebView2DownloadOperation operation, string path)
    {
        switch (operation.State)
        {
            case CoreWebView2DownloadState.Completed:
                Log.Write("다운로드 완료: " + path);
                _notify(
                    $"{Path.GetFileName(path)} 저장 완료 · 다운로드 폴더",
                    20,
                    new[]
                    {
                        new ToastAction("파일 열기", () => Shell.OpenUrl(path)),
                        new ToastAction("폴더 열기", () => Shell.ShowInFolder(path)),
                    });
                break;

            case CoreWebView2DownloadState.Interrupted:
                Log.Write($"다운로드 중단: {path} / {operation.InterruptReason}");
                _notify(
                    $"저장하지 못했어요. ({DescribeInterrupt(operation.InterruptReason)})",
                    12,
                    new[] { new ToastAction("폴더 열기", () => Shell.ShowInFolder(path)) });
                break;
        }
    }

    private static string DescribeInterrupt(CoreWebView2DownloadInterruptReason reason)
    {
        return reason switch
        {
            CoreWebView2DownloadInterruptReason.FileNoSpace => "저장 공간이 부족해요",
            CoreWebView2DownloadInterruptReason.FileAccessDenied => "폴더에 쓸 권한이 없어요",
            CoreWebView2DownloadInterruptReason.FileBlockedByPolicy => "보안 정책이 파일을 막았어요",
            CoreWebView2DownloadInterruptReason.NetworkFailed => "인터넷 연결이 끊겼어요",
            CoreWebView2DownloadInterruptReason.NetworkTimeout => "응답이 없어요",
            CoreWebView2DownloadInterruptReason.NetworkDisconnected => "인터넷 연결이 끊겼어요",
            CoreWebView2DownloadInterruptReason.UserCanceled => "취소했어요",
            _ => reason.ToString(),
        };
    }

    private void BeginOnUiThread(Action action)
    {
        try
        {
            if (_dispatcher.IsDisposed || _dispatcher.Disposing)
            {
                return;
            }

            if (_dispatcher.InvokeRequired)
            {
                _dispatcher.BeginInvoke(action);
            }
            else
            {
                action();
            }
        }
        catch (Exception ex)
        {
            Log.Error("다운로드 알림", ex);
        }
    }
}
