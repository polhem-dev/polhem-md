namespace PolhemMd;

/// <summary>Paths on this computer's file system.</summary>
internal static class FilePaths
{
    /// <summary>Compares paths as the file system does: case-insensitively on Windows and macOS.</summary>
    public static bool AreEqual(string a, string b) =>
        string.Equals(a, b, OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
}
