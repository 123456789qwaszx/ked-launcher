using System.Text;

namespace Kl.Core;

/// <summary>
/// PC의 자리 파일(docs/SPEC.md §6.1 · 런타임 docs/PLAN_player.md §5.5) — <c>%LOCALAPPDATA%\Ked\programs\&lt;이름&gt;.txt</c>.
/// 파일마다 실행 파일의 절대 경로 한 줄을 기록한다(UTF-8, BOM 없음).
/// 독립 저장의 합성기는 <c>st.txt</c>를 사용한다. <c>player.txt</c>는 공용 Player 경로다.
/// </summary>
public sealed class ProgramLocations(string directory)
{
    private const string Extension = ".txt";
    private const string TempSuffix = ".tmp";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>진짜 자리 — 시험은 임시 폴더를 준다.</summary>
    public static string DefaultDirectory()
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ked", "programs");

    public string FileOf(string name) => Path.Combine(directory, name + Extension);

    /// <summary>적힌 실행 파일 — 파일이 없거나 그 자리에 실행 파일이 없으면 <c>null</c>("찾지 못했다").</summary>
    public string? Read(string name)
    {
        try
        {
            string written = File.ReadAllText(FileOf(name)).Trim();
            return written.Length > 0 && File.Exists(written) ? written : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>자리를 적는다 — 한 번에 바꿔 쓴다(읽는 쪽이 쓰다 만 파일을 보지 않는다). 적지 못하면 까닭을 돌려준다.</summary>
    public string? Write(string name, string executable)
    {
        string path = FileOf(name);
        string temp = path + TempSuffix;

        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(temp, executable, Utf8);
            File.Move(temp, path, overwrite: true);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return exception.Message;
        }
    }
}
