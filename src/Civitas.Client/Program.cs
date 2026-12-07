using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Client;

internal static class Program
{
    public static int Main(string[] args)
    {
        if (args.Any(static arg => string.Equals(arg, "--headless-check", StringComparison.OrdinalIgnoreCase)))
        {
            return RunHeadlessCheck();
        }

        using var game = new CivitasGame();
        game.Run();
        return 0;
    }

    private static int RunHeadlessCheck()
    {
        HexMapDimensions dimensions = HexMapDimensions.Epic;
        HexCoord origin = HexCoord.FromOffset(0, 4);

        if (!dimensions.TryResolveNeighbor(origin, HexDirection.West, out HexCoord wrappedWest))
        {
            return 1;
        }

        (int wrappedCol, int wrappedRow) = wrappedWest.ToOffset();
        if (wrappedCol != dimensions.Width - 1 || wrappedRow != 4)
        {
            return 2;
        }

        (HexEdgeMask originLinks, HexEdgeMask neighborLinks) = HexEdgeMask.WithSharedEdge(
            HexEdgeMask.None,
            HexEdgeMask.None,
            HexDirection.West);

        if (!originLinks.HasReciprocalEdgeWith(neighborLinks, HexDirection.West))
        {
            return 3;
        }

        var borderGrid = new BorderGrid(dimensions);
        HexCoord seamWall = HexCoord.FromOffset(0, 4);
        HexCoord seamCrossing = HexCoord.FromOffset(dimensions.Width - 1, 4);
        HexCoord seamFort = HexCoord.FromOffset(dimensions.Width - 2, 4);
        HexCoord openAdjacent = HexCoord.FromOffset(1, 4);

        borderGrid.SetTile(seamWall, TileBorderState.ForStructure(BorderTileKind.Wall));
        borderGrid.SetTile(seamCrossing, TileBorderState.ForCrossing(BorderCrossingRegime.Customs));
        borderGrid.SetTile(seamFort, TileBorderState.ForStructure(BorderTileKind.FortifiedLine));

        TileBorderState crossingState = borderGrid.GetTile(seamCrossing);
        if (!crossingState.IsCrossing || crossingState.CrossingRegime != BorderCrossingRegime.Customs)
        {
            return 4;
        }

        HexEdgeMask wallMask = borderGrid.GetConnectionMask(seamWall);
        HexEdgeMask crossingMask = borderGrid.GetConnectionMask(seamCrossing);
        HexEdgeMask openMask = borderGrid.GetConnectionMask(openAdjacent);

        if (!wallMask.HasEdge(HexDirection.West) ||
            !crossingMask.HasEdge(HexDirection.East) ||
            !crossingMask.HasEdge(HexDirection.West) ||
            !wallMask.HasReciprocalEdgeWith(crossingMask, HexDirection.West) ||
            openMask != HexEdgeMask.None)
        {
            return 5;
        }

        if (borderGrid.CountBorderTiles() != 3 ||
            borderGrid.CountTiles(BorderTileKind.BorderCrossing) != 1 ||
            Enum.GetValues<MapScale>().Length != 3)
        {
            return 6;
        }

        CameraViewMode toggled = CivitasGame.NextCameraViewMode(CameraViewMode.TopDown2D);
        CameraViewMode roundtripped = CivitasGame.NextCameraViewMode(toggled);
        return toggled == CameraViewMode.Isometric25D && roundtripped == CameraViewMode.TopDown2D ? 0 : 7;
    }
}
