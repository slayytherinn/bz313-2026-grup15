using System.Globalization;

namespace Kroren.Printer.Processing;

/// <summary>
/// Basılan fiş işlerinin id'lerini hatırlar (CONTRACT Bölüm 8.2). Her id dosyaya bir satır olarak eklenir;
/// program kapanıp açılsa da aynı fiş ikinci kez basılmaz (H6 AC2).
/// </summary>
public sealed class PrintedJobStore
{
    public const string DefaultFileName = "printed-jobs.txt";

    private readonly string _path;
    private readonly HashSet<int> _ids = [];
    private readonly Lock _lock = new();

    public PrintedJobStore(string path)
    {
        _path = path;
        if (File.Exists(path))
        {
            foreach (var line in File.ReadLines(path))
            {
                // Yarım yazılmış ya da bozuk satırlar atlanır.
                if (int.TryParse(line, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
                {
                    _ids.Add(id);
                }
            }
        }
    }

    public bool Contains(int jobId)
    {
        lock (_lock)
        {
            return _ids.Contains(jobId);
        }
    }

    public void Add(int jobId)
    {
        lock (_lock)
        {
            if (_ids.Add(jobId))
            {
                File.AppendAllText(_path, jobId.ToString(CultureInfo.InvariantCulture) + "\n");
            }
        }
    }
}
