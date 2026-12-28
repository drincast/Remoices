namespace RemoteDevices.Video.Recorder;

/// <summary>
/// Un archivo mientras se graba. Hasta que está completo lleva otro nombre, para que nadie intente abrir uno a medias.
/// </summary>
internal sealed class RecordingFile : IDisposable
{
    private const string Unfinished = ".part";
    private readonly string _path;
    private readonly string _temporary;
    private readonly FileStream _stream;
    private int _number;
    private bool _isKept;

    /// <param name="path">Nombre deseado.</param>
    /// <param name="number">Con más de uno, el nombre lleva el número al final.</param>
    public RecordingFile(string path, int number)
    {
        (_path, _number) = (path, number);
        while (File.Exists(Numbered()) || File.Exists(Numbered() + Unfinished))
        {
            _number++;
        }

        _temporary = Numbered() + Unfinished;
        _stream = new FileStream(_temporary, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 256 * 1024);
    }

    public Stream Stream => _stream;

    /// <summary>Le da su nombre definitivo, sin reemplazar otro archivo.</summary>
    /// <returns>Dónde quedó.</returns>
    public string Keep()
    {
        _stream.Dispose();
        while (true)
        {
            string final = Numbered();
            try
            {
                File.Move(_temporary, final);
                _isKept = true;
                return final;
            }
            catch (IOException) when (File.Exists(final))
            {
                _number++;
            }
        }
    }

    /// <summary>Si no se conservó, lo borra: un MP4 sin terminar no se puede ver.</summary>
    public void Dispose()
    {
        if (_isKept)
        {
            return;
        }

        try
        {
            _stream.Dispose();
        }
        catch (IOException)
        {
            // Sin espacio, ni siquiera se puede escribir lo que quedaba.
        }

        try
        {
            File.Delete(_temporary);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // El disco ya no está.
        }
    }

    private string Numbered() => _number == 1
        ? _path
        : Path.Combine(Path.GetDirectoryName(_path)!, $"{Path.GetFileNameWithoutExtension(_path)} ({_number}){Path.GetExtension(_path)}");
}
