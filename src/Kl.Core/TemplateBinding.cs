namespace Kl.Core;

// 작품 명세에서만 구성한다. 템플릿이 같아도 프로젝트마다 별개의 작업 대상이다.
public sealed record TemplateBinding(string ProjectId, string TemplateId, string Version,
    string Fingerprint, int ContentVersion, int SaveVersion)
{
    internal const string Cycle = "ked-template-cycle";
    internal static bool ValidId(string id) => id is { Length: > 13 and <= 64 } &&
        id.StartsWith("ked-template-", StringComparison.Ordinal) && id[^1] != '-' &&
        !id.Contains("--", StringComparison.Ordinal) &&
        id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-');
    internal static bool Digest(string hash) => hash.Length == 64 && hash.All(char.IsAsciiHexDigitLower);
}
