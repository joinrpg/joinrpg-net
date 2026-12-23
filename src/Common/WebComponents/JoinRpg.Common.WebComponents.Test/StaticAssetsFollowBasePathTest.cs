namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Статика пакета берётся от базового адреса сайта, а не от корня домена (#5974):
/// у сайта в подкаталоге (<c>PathBase</c>) адрес <c>/_content/...</c> не найдётся.
/// Если тест упал — стройте адрес от <c>NavigationManager.BaseUri</c> (так делают <c>JoinIcon</c>
/// и <c>JoinPrintableBadge</c>) или импортируйте модуль по <c>./_content/...</c> (так делает <c>JoinDialog</c>).
/// </summary>
public class StaticAssetsFollowBasePathTest
{
    private const string PackageFolder = "src/Common/WebComponents/JoinRpg.Common.WebComponents";

    private static readonly string[] ScannedExtensions = [".razor", ".cs", ".js", ".css"];

    private static readonly string[] AbsoluteMarkers = ["\"/_content/", "'/_content/", "(/_content/", "`/_content/"];

    [Fact]
    public void PackageDoesNotReferenceStaticAssetsFromDomainRoot()
    {
        var repositoryRoot = RepositoryLocator.FindRoot();

        var offenders = Directory
            .EnumerateFiles(Path.Combine(repositoryRoot, PackageFolder), "*", SearchOption.AllDirectories)
            .Where(path => ScannedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
            .Select(path => Path.GetRelativePath(repositoryRoot, path).Replace('\\', '/'))
            .Where(path => !path.Contains("/obj/", StringComparison.OrdinalIgnoreCase)
                && !path.Contains("/bin/", StringComparison.OrdinalIgnoreCase))
            .Where(path =>
            {
                var text = File.ReadAllText(Path.Combine(repositoryRoot, path));
                return AbsoluteMarkers.Any(marker => text.Contains(marker, StringComparison.Ordinal));
            })
            .Order()
            .ToList();

        offenders.ShouldBeEmpty(
            $"Статика пакета грузится по /_content/ от корня домена:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }
}
