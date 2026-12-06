namespace Vision.Infrastructure.Services;

// Chemins du dossier media : tout chemin ecrit ou supprime doit rester
// sous la racine (protection contre les « .. » et chemins absolus externes).
public static class MediaPathGuard
{
    public static string DefaultRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vision", "media");

    public static string Root(string? root = null) => root ?? DefaultRoot;

    public static string VideoFolder(string? root, Guid playerId) =>
        Path.Combine(Root(root), "videos", playerId.ToString());

    public static string ThumbnailFolder(string? root) =>
        Path.Combine(Root(root), "thumbnails");

    public static bool IsInsideRoot(string? path, string? root = null)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        try
        {
            var full = Path.GetFullPath(path);
            var rootFull = Path.GetFullPath(Root(root));
            if (!rootFull.EndsWith(Path.DirectorySeparatorChar))
                rootFull += Path.DirectorySeparatorChar;
            return full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    // Resout le chemin complet et refuse tout ce qui sort de la racine media
    public static string EnsureInsideRoot(string path, string? root = null)
    {
        var full = Path.GetFullPath(path);
        if (!IsInsideRoot(full, root))
            throw new InvalidOperationException(
                "Chemin refusé : il est en dehors du dossier média de l'application.");
        return full;
    }
}
