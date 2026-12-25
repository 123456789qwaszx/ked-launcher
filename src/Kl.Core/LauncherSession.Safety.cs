namespace Kl.Core;

public sealed partial class LauncherSession
{
    internal void RequireStableProject(string root)
    {
        if (Remote is { Saving: true } remote && string.Equals(remote.Root,root,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("저장·합성을 마친 뒤 다시 시도하세요.");
        CastingBatch.RequireRecovered(root);
    }
}
