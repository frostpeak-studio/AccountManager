using AccountManager.Contracts;

namespace AccountManager.Core.Services;

public sealed class CustomFaviconService
{
    public const int MaxFaviconBytes = 2 * 1024 * 1024;
    private static readonly byte[] PngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private readonly string _icoPath;
    private readonly string _pngPath;
    private readonly object _sync = new();

    public CustomFaviconService(string dataDir)
    {
        Directory.CreateDirectory(dataDir);
        _icoPath = Path.Combine(dataDir, "custom-favicon.ico");
        _pngPath = Path.Combine(dataDir, "custom-favicon.png");
    }

    public bool HasCustomFavicon
    {
        get
        {
            lock (_sync)
            {
                return File.Exists(_pngPath) || File.Exists(_icoPath);
            }
        }
    }

    public FaviconStatusDto GetStatus()
    {
        lock (_sync)
        {
            if (TryGetActiveFileLocked(out var bytes, out var contentType))
            {
                return new FaviconStatusDto(true, contentType, bytes);
            }

            return new FaviconStatusDto(false, null, null);
        }
    }

    public bool TryGetActiveFavicon(out byte[] bytes, out string contentType)
    {
        lock (_sync)
        {
            return TryGetActiveFileLocked(out bytes, out contentType);
        }
    }

    public (bool Success, FaviconStatusDto Status, string? ErrorMessage) SaveOrClear(byte[]? iconBytes, string? extension)
    {
        lock (_sync)
        {
            if (iconBytes is null || iconBytes.Length == 0)
            {
                TryDelete(_icoPath);
                TryDelete(_pngPath);
                return (true, new FaviconStatusDto(false, null, null), null);
            }

            if (iconBytes.Length > MaxFaviconBytes)
            {
                return (false, GetStatus(), LocalizationService.T("StyleFaviconTooLarge"));
            }

            var isPng = iconBytes.Length >= PngHeader.Length &&
                        iconBytes.AsSpan(0, PngHeader.Length).SequenceEqual(PngHeader);
            var isIco = iconBytes.Length >= 4 &&
                        iconBytes[0] == 0x00 && iconBytes[1] == 0x00 &&
                        (iconBytes[2] == 0x01 || iconBytes[2] == 0x02) && iconBytes[3] == 0x00;

            if (!isPng && !isIco)
            {
                return (false, GetStatus(), LocalizationService.T("StyleFaviconInvalidFormat"));
            }

            var targetPath = isPng ? _pngPath : _icoPath;
            var otherPath = isPng ? _icoPath : _pngPath;
            _ = extension;

            var tmp = targetPath + ".tmp";
            File.WriteAllBytes(tmp, iconBytes);
            File.Move(tmp, targetPath, overwrite: true);
            TryDelete(otherPath);

            return (true, new FaviconStatusDto(true, isPng ? "image/png" : "image/x-icon", iconBytes), null);
        }
    }

    private bool TryGetActiveFileLocked(out byte[] bytes, out string contentType)
    {
        bytes = [];
        contentType = string.Empty;

        try
        {
            if (File.Exists(_pngPath))
            {
                bytes = File.ReadAllBytes(_pngPath);
                contentType = "image/png";
                return bytes.Length > 0;
            }

            if (File.Exists(_icoPath))
            {
                bytes = File.ReadAllBytes(_icoPath);
                contentType = "image/x-icon";
                return bytes.Length > 0;
            }
        }
        catch
        {
            bytes = [];
            contentType = string.Empty;
        }

        return false;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {

        }
    }
}
