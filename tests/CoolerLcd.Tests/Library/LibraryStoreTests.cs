using CoolerLcd.Core.Animation;
using CoolerLcd.Core.Settings;
using CoolerLcd.Manager.Imaging;
using CoolerLcd.Manager.Library;
using CoolerLcd.Tests.Fakes;

namespace CoolerLcd.Tests.Library;

public sealed class LibraryStoreTests : IDisposable
{
    private static readonly string ThreeFrameGif = Path.Combine(AppContext.BaseDirectory, "Assets", "tres-quadros.gif");
    private readonly TempDir _dir = new();
    private readonly AppPaths _paths;
    private readonly LibraryStore _store;

    public LibraryStoreTests()
    {
        _paths = new AppPaths(_dir.Path);
        _store = new LibraryStore(_paths);
    }

    [Fact]
    public void Add_CriaItemTocavelComONomeDoArquivo()
    {
        var item = _store.Add(ThreeFrameGif, new ImportOptions());

        var listed = Assert.Single(_store.List());
        Assert.Equal("tres-quadros", listed.Name);
        Assert.True(File.Exists(item.ThumbPath));
        using var reader = LcdAnimationReader.Open(_paths.AnimationFile(item.Id));
        Assert.Equal(3, reader.Index.Frames.Length);
    }

    [Fact]
    public void Add_ArquivoInvalido_NaoDeixaItemPelaMetade()
    {
        var bad = _dir.File("quebrado.gif");
        File.WriteAllText(bad, "lixo");

        Assert.Throws<ImportException>(() => _store.Add(bad, new ImportOptions()));

        Assert.Empty(_store.List());
        Assert.Empty(Directory.EnumerateDirectories(_paths.LibraryDir));
    }

    [Fact]
    public void Build_ReconverteEnquantoOPlayerEstaComOArquivoAberto()
    {
        // Mudar a rotação reconverte a biblioteca com o player tocando o mesmo arquivo.
        var item = _store.Add(ThreeFrameGif, new ImportOptions());
        using var playing = LcdAnimationReader.Open(item.AnimationPath);

        _store.Build(item, new ImportOptions { Rotation = 90 });

        using var reopened = LcdAnimationReader.Open(item.AnimationPath);
        Assert.Equal(3, reopened.Index.Frames.Length);
    }

    [Fact]
    public void Remove_ApagaOItem()
    {
        var item = _store.Add(ThreeFrameGif, new ImportOptions());

        _store.Remove(item.Id);

        Assert.Empty(_store.List());
        Assert.False(Directory.Exists(item.Dir));
    }

    [Theory]
    [InlineData(@"..\..")]
    [InlineData("")]
    public void Remove_IdQueNaoEDaBiblioteca_RecusaSemApagarNada(string id)
    {
        var outside = _dir.File("importante.txt");
        File.WriteAllText(outside, "não apague");

        Assert.Throws<ArgumentException>(() => _store.Remove(id));
        Assert.True(File.Exists(outside));
    }

    [Fact]
    public void List_IgnoraPastasQueNaoSaoItens()
    {
        Directory.CreateDirectory(Path.Combine(_paths.LibraryDir, "pasta-qualquer"));
        Directory.CreateDirectory(Path.Combine(_paths.LibraryDir, LibraryId.New())); // item sem arquivos

        Assert.Empty(_store.List());
    }

    public void Dispose() => _dir.Dispose();
}
