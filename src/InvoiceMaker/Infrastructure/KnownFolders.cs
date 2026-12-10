using System;
using System.IO;
using System.Runtime.InteropServices;

namespace InvoiceMaker.Infrastructure;

/// <summary>사용자의 "다운로드" 폴더를 정확히 찾는다 (OneDrive·다른 드라이브로 옮겨 두어도 동작).</summary>
public static class KnownFolders
{
    private static readonly Guid DownloadsFolderId = new("374DE290-123F-4565-9164-39C4925E467B");

    public static string Downloads()
    {
        IntPtr buffer = IntPtr.Zero;
        try
        {
            int hr = SHGetKnownFolderPath(DownloadsFolderId, 0, IntPtr.Zero, out buffer);
            if (hr == 0 && buffer != IntPtr.Zero)
            {
                string? path = Marshal.PtrToStringUni(buffer);
                if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
                {
                    return path;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error("다운로드 폴더 확인", ex);
        }
        finally
        {
            if (buffer != IntPtr.Zero)
            {
                Marshal.FreeCoTaskMem(buffer);
            }
        }

        string fallback = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads");
        return AppPaths.EnsureDirectory(fallback);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHGetKnownFolderPath(
        [MarshalAs(UnmanagedType.LPStruct)] Guid folderId,
        uint flags,
        IntPtr token,
        out IntPtr path);
}
