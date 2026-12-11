namespace Kl.Core;

/// <summary>
/// 프로젝트 목록의 한 줄(docs/SPEC.md §8.4) — 화면은 이것을 그리기만 한다. 기억하는 프로젝트마다 하나, 마지막에 연 차례.
/// </summary>
/// <param name="Folder">기억하는 프로젝트 폴더.</param>
/// <param name="Name">프로젝트 파일의 <c>name</c> — 못 읽었으면 폴더 이름.</param>
/// <param name="Problem">못 읽은 까닭(폴더가 없다 · 프로젝트가 아니다 · 깨졌다) — 읽었으면 <c>null</c>.</param>
/// <param name="Player">프로젝트가 맞춘 플레이어의 판과 깐 판을 견준 것 — <c>player</c> 칸이 없거나 못 읽었으면 <c>null</c>.</param>
/// <param name="IsSample">런처의 견본(<c>samples\sample-project</c>)이다.</param>
/// <param name="NewerSample">견본이고, 깐 플레이어에 더 새 견본이 있으면 그 판 — 「견본 새로 받기」가 선다.</param>
public sealed record ProjectRow(
    string Folder,
    string Name,
    string? Problem,
    PlayerMatch? Player,
    bool IsSample,
    ToolVersion? NewerSample)
{
    /// <summary>읽을 수 있는 프로젝트다 — 누르면 작업대로 간다.</summary>
    public bool CanOpen => Problem is null;

    /// <summary>
    /// 경로의 가운데를 줄인다 — 앞(드라이브)과 끝 폴더들을 남긴다(<c>C:\…\ked-launcher\samples\sample-project</c>).
    /// 끝 폴더 하나로도 넘치면 끝에서 자른다.
    /// </summary>
    public static string ShortPath(string path, int max = 64)
    {
        if (path.Length <= max)
        {
            return path;
        }

        char separator = path.Contains('\\') ? '\\' : '/';
        string[] parts = path.Split(separator);
        string head = parts[0].Length == 0 && parts.Length > 1 ? separator + parts[1] : parts[0];

        for (int keep = Math.Min(parts.Length - 2, 3); keep >= 1; keep--)
        {
            string candidate = $"{head}{separator}…{separator}{string.Join(separator, parts[^keep..])}";

            if (candidate.Length <= max)
            {
                return candidate;
            }
        }

        return "…" + path[^(max - 1)..];
    }
}
