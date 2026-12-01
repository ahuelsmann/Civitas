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

        (HexEdgeMask originWalls, HexEdgeMask neighborWalls) = HexEdgeMask.WithSharedEdge(
            HexEdgeMask.None,
            HexEdgeMask.None,
            HexDirection.West);

        if (!originWalls.HasReciprocalEdgeWith(neighborWalls, HexDirection.West))
        {
            return 3;
        }

        CameraViewMode toggled = CivitasGame.NextCameraViewMode(CameraViewMode.TopDown2D);
        CameraViewMode roundtripped = CivitasGame.NextCameraViewMode(toggled);
        return toggled == CameraViewMode.Isometric25D && roundtripped == CameraViewMode.TopDown2D ? 0 : 4;
    }
}
