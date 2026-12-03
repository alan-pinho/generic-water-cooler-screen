using Gwcd.Manager.Ui;

namespace Gwcd.Tests.Ui;

public sealed class TileTests
{
    private static (Tile Tile, List<string> Events) NewTile(bool isAddButton = false)
    {
        var tile = new Tile("0123456789abcdef0123456789abcdef", "miku.gif", thumb: null, isAddButton);
        var events = new List<string>();
        tile.Activated += (_, _) => events.Add("tocar");
        tile.RemoveRequested += (_, _) => events.Add("remover");
        return (tile, events);
    }

    private static Point Center(Rectangle r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    [Fact]
    public void CliqueNoX_PedeRemocaoESemTocar()
    {
        // Se o clique no "×" também tocasse, o GIF iria para a tela logo antes de ser apagado.
        var (tile, events) = NewTile();

        tile.HandleLeftClick(Center(tile.RemoveBounds));

        Assert.Equal(["remover"], events);
    }

    [Fact]
    public void CliqueNaMiniatura_TocaSemRemover()
    {
        var (tile, events) = NewTile();

        tile.HandleLeftClick(new Point(Tile.TileWidth / 2, Tile.TileHeight / 2));

        Assert.Equal(["tocar"], events);
    }

    [Fact]
    public void BotaoRemover_FicaNoCantoSuperiorDireitoDentroDoCartao()
    {
        var (tile, _) = NewTile();
        var r = tile.RemoveBounds;

        Assert.False(r.IsEmpty);
        Assert.True(new Rectangle(Point.Empty, tile.Size).Contains(r));
        Assert.True(r.Left > Tile.TileWidth / 2, "deve ficar na metade direita");
        Assert.True(r.Bottom < Tile.TileHeight / 4, "deve ficar no topo, longe do nome");
    }

    [Fact]
    public void CartaoDeAdicionar_NaoTemBotaoRemover()
    {
        // O cartão "Adicionar GIF" não é um item: clicar no canto dele tem que abrir arquivos.
        var (tile, events) = NewTile(isAddButton: true);

        tile.HandleLeftClick(new Point(Tile.TileWidth - 10, 10));

        Assert.True(tile.RemoveBounds.IsEmpty);
        Assert.Equal(["tocar"], events);
    }
}
