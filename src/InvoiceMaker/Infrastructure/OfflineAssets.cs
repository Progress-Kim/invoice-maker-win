using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

namespace InvoiceMaker.Infrastructure;

/// <summary>
/// exe 안에 넣어 둔 오프라인 페이지(assets/index.html)를 꺼내 %LOCALAPPDATA%\InvoiceMaker\offline 에 둔다.
/// 웹 페이지가 바뀌어 새 exe를 받으면 내용이 달라지므로, 해시를 비교해 필요할 때만 다시 쓴다.
/// </summary>
public static class OfflineAssets
{
    public const string ResourceName = "InvoiceMaker.assets.index.html";

    private static readonly object Gate = new();
    private static string? _resolvedPath;

    /// <summary>오프라인 페이지 파일의 전체 경로. 실패하면 예외를 던진다.</summary>
    public static string EnsureExtracted()
    {
        lock (Gate)
        {
            if (_resolvedPath is not null && File.Exists(_resolvedPath))
            {
                return _resolvedPath;
            }

            byte[] content = ReadResource();
            string target = AppPaths.OfflineIndexFile;

            if (!HasSameContent(target, content))
            {
                WriteAtomically(target, content);
            }

            _resolvedPath = target;
            return target;
        }
    }

    public static byte[] ReadResource()
    {
        Assembly assembly = typeof(OfflineAssets).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(ResourceName);
        if (stream is null)
        {
            throw new InvalidOperationException(
                "exe 안에서 오프라인 페이지를 찾지 못했습니다. (" + ResourceName + ")");
        }

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        if (buffer.Length == 0)
        {
            throw new InvalidOperationException("exe 안의 오프라인 페이지가 비어 있습니다.");
        }

        return buffer.ToArray();
    }

    private static bool HasSameContent(string path, byte[] content)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length != content.Length)
            {
                return false;
            }

            byte[] current = File.ReadAllBytes(path);
            return SHA256.HashData(current).AsSpan().SequenceEqual(SHA256.HashData(content));
        }
        catch (Exception ex)
        {
            Log.Error("오프라인 페이지 비교", ex);
            return false;
        }
    }

    private static void WriteAtomically(string target, byte[] content)
    {
        string temporary = target + ".tmp";
        File.WriteAllBytes(temporary, content);
        File.Move(temporary, target, overwrite: true);
        Log.Write($"오프라인 페이지 갱신: {target} ({content.Length:N0} bytes)");
    }
}
