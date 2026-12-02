using System.Drawing.Imaging;
using CoolerLcd.Core.Animation;
using CoolerLcd.Core.Settings;
using CoolerLcd.Manager.Imaging;

namespace CoolerLcd.Manager.Library;

public sealed record LibraryItem(string Id, string Name, string Dir, string SourcePath)
{
    public string ThumbPath => Path.Combine(Dir, "thumb.png");
    public string AnimationPath => Path.Combine(Dir, "anim.lcdanim");
}

/// <summary>
/// A biblioteca de animações. Cada item guarda o arquivo original (para reconverter quando a
/// rotação ou o enquadramento mudam), a animação pronta para a tela e uma miniatura.
/// </summary>
public sealed class LibraryStore(AppPaths paths)
{
    public const int ThumbSize = 160;
    private const string NameFile = "name.txt";
    private const string SourcePrefix = "source";

    public IReadOnlyList<LibraryItem> List()
    {
        if (!Directory.Exists(paths.LibraryDir))
            return [];
        var items = new List<(LibraryItem Item, DateTime Created)>();
        foreach (var dir in Directory.EnumerateDirectories(paths.LibraryDir))
        {
            var item = TryRead(Path.GetFileName(dir));
            if (item is not null && File.Exists(item.AnimationPath))
                items.Add((item, Directory.GetCreationTimeUtc(dir)));
        }
        return items.OrderBy(x => x.Created).Select(x => x.Item).ToList();
    }

    public LibraryItem? TryRead(string? id)
    {
        if (!LibraryId.IsValid(id))
            return null;
        var dir = paths.ItemDir(id!);
        if (!Directory.Exists(dir))
            return null;
        var source = Directory.EnumerateFiles(dir, SourcePrefix + ".*").FirstOrDefault();
        if (source is null)
            return null;
        var nameFile = Path.Combine(dir, NameFile);
        var name = File.Exists(nameFile) ? File.ReadAllText(nameFile).Trim() : id!;
        return new LibraryItem(id!, name, dir, source);
    }

    /// <summary>Importa um arquivo. Em caso de erro não deixa item pela metade na biblioteca.</summary>
    public LibraryItem Add(string sourceFile, ImportOptions options, IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        var id = LibraryId.New();
        var dir = paths.ItemDir(id);
        Directory.CreateDirectory(dir);
        try
        {
            var ext = Path.GetExtension(sourceFile).ToLowerInvariant();
            var item = new LibraryItem(id, Path.GetFileNameWithoutExtension(sourceFile), dir,
                Path.Combine(dir, SourcePrefix + ext));
            File.Copy(sourceFile, item.SourcePath);
            File.WriteAllText(Path.Combine(dir, NameFile), item.Name);
            Build(item, options, progress, ct);
            return item;
        }
        catch
        {
            TryDeleteDir(dir);
            throw;
        }
    }

    /// <summary>Reconverte a partir do original (após mudar rotação/enquadramento).</summary>
    public void Build(LibraryItem item, ImportOptions options, IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        var frames = FrameImporter.Import(item.SourcePath, options, progress, ct);
        var tmp = item.AnimationPath + ".tmp";
        using (var fs = File.Create(tmp))
            LcdAnimationFormat.Write(fs, options.Width, options.Height, frames);
        ReplaceOpenFile(tmp, item.AnimationPath);

        using var thumb = FrameImporter.RenderThumbnail(item.SourcePath, ThumbSize, options.Fit);
        thumb.Save(item.ThumbPath, ImageFormat.Png);
    }

    /// <summary>
    /// Troca um arquivo que o player pode estar lendo. File.Move com overwrite falha com o destino
    /// aberto; já apagar funciona (o player abre com FileShare.Delete) e, no Windows 10/11, libera o
    /// nome na hora. O player continua lendo a versão antiga até receber o reload.
    /// </summary>
    internal static void ReplaceOpenFile(string source, string destination)
    {
        File.Delete(destination);
        File.Move(source, destination);
    }

    public void Remove(string id)
    {
        if (!LibraryId.IsValid(id))
            throw new ArgumentException("Id inválido.", nameof(id));
        TryDeleteDir(paths.ItemDir(id));
    }

    private static void TryDeleteDir(string dir)
    {
        // O player pode estar segurando o arquivo por alguns ms depois do reload.
        for (var attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                if (Directory.Exists(dir))
                    Directory.Delete(dir, recursive: true);
                return;
            }
            catch (IOException) when (attempt < 9)
            {
                Thread.Sleep(100);
            }
            catch (UnauthorizedAccessException) when (attempt < 9)
            {
                Thread.Sleep(100);
            }
        }
    }
}
