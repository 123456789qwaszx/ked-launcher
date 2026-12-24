namespace Kl.Core;

public sealed partial class LauncherSession
{
    internal void RequireStableProject(string root)
    {
        if (Remote is { Saving: true } remote && string.Equals(remote.Root,root,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("저장·합성을 마친 뒤 다시 시도하세요.");
        foreach (string folder in Directory.EnumerateDirectories(root,".ked-cast-*"))
        {
            ContentUnit.RejectLink(folder);
            if (File.Exists(Path.Combine(folder,"pending.json")))
                throw new InvalidDataException($"이전 저장이 중단되었습니다. 원본과 복구 자료를 확인하세요 · {folder}");
        }
    }
}
