using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace InvoiceMaker.Logic;

/// <summary>
/// 내려받는 파일의 이름을 정리하고, 같은 이름이 있으면 겹치지 않는 경로를 만든다.
/// Windows Forms에 기대지 않는 순수 로직이라 테스트(tests/LogicTests)에서 그대로 실행한다.
/// </summary>
public static class Naming
{
    public const string FallbackBaseName = "계산서";
    public const string FallbackExtension = ".png";

    private const int MaxBaseNameLength = 100;

    /// <summary>Windows가 파일 이름에 허용하지 않는 글자 (경로 구분자 포함).</summary>
    private static readonly HashSet<char> InvalidChars = BuildInvalidChars();

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    private static HashSet<char> BuildInvalidChars()
    {
        var set = new HashSet<char>(Path.GetInvalidFileNameChars());
        foreach (char c in "<>:\"/\\|?*")
        {
            set.Add(c);
        }

        for (int i = 0; i < 32; i++)
        {
            set.Add((char)i);
        }

        return set;
    }

    /// <summary>
    /// 브라우저가 제안한 파일 이름(전체 경로일 수 있음)을 저장 가능한 파일 이름으로 바꾼다.
    /// 이름이 비었거나 확장자가 없으면 PNG로 본다 (이 앱의 내보내기는 PNG 하나뿐).
    /// </summary>
    public static string SafeFileName(string? suggested)
    {
        string name = (suggested ?? string.Empty).Trim();

        // 경로가 통째로 들어와도 마지막 구성 요소만 쓴다.
        int separator = name.LastIndexOfAny(new[] { '\\', '/' });
        if (separator >= 0)
        {
            name = name[(separator + 1)..];
        }

        var cleaned = new StringBuilder(name.Length);
        foreach (char ch in name)
        {
            cleaned.Append(InvalidChars.Contains(ch) ? '_' : ch);
        }

        name = cleaned.ToString().Trim().TrimEnd('.', ' ');

        string extension = Path.GetExtension(name);
        string baseName = extension.Length > 0 ? name[..^extension.Length] : name;

        if (baseName.Length == 0)
        {
            baseName = FallbackBaseName;
        }

        if (baseName.Length > MaxBaseNameLength)
        {
            baseName = baseName[..MaxBaseNameLength].TrimEnd('.', ' ');
        }

        if (ReservedNames.Contains(baseName))
        {
            baseName = "_" + baseName;
        }

        if (extension.Length is 0 or > 12)
        {
            extension = FallbackExtension;
        }

        return baseName + extension;
    }

    /// <summary>
    /// 폴더 안에서 겹치지 않는 경로를 만든다. 같은 이름이 있으면 "이름 (2).png", "이름 (3).png" … 로 늘린다.
    /// </summary>
    public static string UniquePath(string folder, string fileName, Func<string, bool>? exists = null)
    {
        exists ??= File.Exists;

        string safeName = SafeFileName(fileName);
        string path = Combine(folder, safeName);
        if (!exists(path))
        {
            return path;
        }

        string extension = Path.GetExtension(safeName);
        string baseName = safeName[..^extension.Length];

        for (int index = 2; index <= 999; index++)
        {
            string candidate = Combine(folder, $"{baseName} ({index}){extension}");
            if (!exists(candidate))
            {
                return candidate;
            }
        }

        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        return Combine(folder, $"{baseName}-{stamp}{extension}");
    }

    /// <summary>
    /// 폴더 경로에 파일 이름을 붙인다. Windows 경로(D:\...)는 실행 환경과 상관없이 \\ 로 잇는다.
    /// </summary>
    private static string Combine(string folder, string fileName)
    {
        if (string.IsNullOrEmpty(folder))
        {
            return fileName;
        }

        char separator = folder.Contains('\\') && !folder.Contains('/')
            ? '\\'
            : Path.DirectorySeparatorChar;

        return folder.TrimEnd('\\', '/') + separator + fileName;
    }
}
