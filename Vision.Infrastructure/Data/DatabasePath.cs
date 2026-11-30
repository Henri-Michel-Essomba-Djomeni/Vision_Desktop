namespace Vision.Infrastructure.Data;

public static class DatabasePath
{
    // %LocalAppData%/Vision/vision.db
    public static string Get()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vision");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "vision.db");
    }
}
