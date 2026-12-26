using Civitas.Application.Settings;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Owns shared CC0 PBR prop materials (<see cref="GetPropMaterial"/>, <see cref="GetMicroScatterMaterial"/>,
/// and <see cref="GetFoliageCardMaterial"/>)
/// and drives smooth GPU zoom-LOD culling for companion micro-scatter <see cref="MultiMeshInstance3D"/>
/// nodes (grass tufts, wildflowers, pebbles, bushes, desert scrub, oasis reeds, ferns, and logs).
/// </summary>
internal sealed class PropLodController : IDisposable
{
    private const float FullVisibleOrtho = 18.0f;
    private const float CullOrtho = 24.5f;

    private readonly PlanetSceneryMeshLod _treeMeshes = new();
    private PlanetSceneryMeshLod.Detail _treeDetail;
    private Node3D? _lastTreeRoot;
    private ShaderMaterial? _propMaterial;
    private ShaderMaterial? _microScatterMaterial;
    private ShaderMaterial? _foliageCardMaterial;
    private ShaderMaterial? _jungleFoliageMaterial;
    private ShaderMaterial? _jungleBarkMaterial;
    private string _terrainSurfaceStyle = UserSettings.TerrainSurfaceStylized;
    private Node3D? _lastLodRoot;
    private bool? _lastMicroVisible;
    private float _lastMicroZoomScale = -1.0f;
    private bool _disposed;

    public ShaderMaterial GetPropMaterial()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        // This is called by planet construction, before the first interactive zoom.
        _treeMeshes.Prepare();
        return _propMaterial ??= PropPbrShaderFactory.CreatePropPbrMaterial(
            _terrainSurfaceStyle,
            PropPbrLayer.GraniteRock,
            defaultUvScale: 1.8f);
    }

    public ShaderMaterial GetMicroScatterMaterial()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _microScatterMaterial ??= PropPbrShaderFactory.CreatePropPbrMaterial(
            _terrainSurfaceStyle,
            PropPbrLayer.MossyBoulder,
            defaultUvScale: 2.2f);
    }

    public ShaderMaterial GetFoliageCardMaterial()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _foliageCardMaterial ??= FoliageCardFactory.CreateMaterial();
    }

    public ShaderMaterial GetJungleFoliageMaterial()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _jungleFoliageMaterial ??= PropPbrShaderFactory.CreatePropPbrMaterial(
            _terrainSurfaceStyle,
            PropPbrLayer.LushFoliage,
            defaultUvScale: 2.2f);
    }

    public ShaderMaterial GetJungleBarkMaterial()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _jungleBarkMaterial ??= PropPbrShaderFactory.CreatePropPbrMaterial(
            _terrainSurfaceStyle,
            PropPbrLayer.TreeBark,
            defaultUvScale: 2.4f);
    }

    public void SetTerrainSurfaceStyle(string terrainSurfaceStyle)
    {
        _terrainSurfaceStyle = UserSettings.NormalizeTerrainSurfaceStyle(terrainSurfaceStyle);
        foreach (ShaderMaterial? mat in new[] { _propMaterial, _microScatterMaterial, _jungleFoliageMaterial, _jungleBarkMaterial })
        {
            if (mat is not null && GodotObject.IsInstanceValid(mat))
            {
                PropPbrShaderFactory.ApplyPropSurfaceStyle(mat, _terrainSurfaceStyle);
            }
        }
    }

    public void InvalidateRoot(Node3D? root)
    {
        if (ReferenceEquals(_lastLodRoot, root))
        {
            _lastLodRoot = null;
        }

        if (ReferenceEquals(_lastTreeRoot, root))
        {
            _lastTreeRoot = null;
        }
    }

    public void UpdateZoomLod(
        Node3D? propModelsRoot,
        MapScale activeScale,
        float orthoSize,
        bool isSymbolic2DMode,
        Node3D? livingResourcesRoot = null)
    {
        if (_disposed || propModelsRoot is null || !GodotObject.IsInstanceValid(propModelsRoot))
        {
            return;
        }

        bool canShowDetail = activeScale == MapScale.Planet && !isSymbolic2DMode;
        if (propModelsRoot is PlanetSceneryRoot sceneryRoot)
        {
            UpdateTreeDetail(sceneryRoot, livingResourcesRoot, canShowDetail, orthoSize);
        }

        bool shouldShow = canShowDetail && orthoSize < CullOrtho;
        float targetScale = shouldShow
            ? Math.Clamp((CullOrtho - orthoSize) / (CullOrtho - FullVisibleOrtho), 0.0f, 1.0f)
            : 0.0f;

        if (_microScatterMaterial is not null && GodotObject.IsInstanceValid(_microScatterMaterial))
        {
            bool becameVisible = shouldShow && (_lastMicroVisible != true);
            bool hitEndpoint =
                (targetScale <= 0.0f && _lastMicroZoomScale > 0.0f) ||
                (targetScale >= 1.0f && _lastMicroZoomScale < 1.0f);
            if (becameVisible || _lastMicroZoomScale < 0.0f || hitEndpoint || MathF.Abs(targetScale - _lastMicroZoomScale) > 0.01f)
            {
                _lastMicroZoomScale = targetScale;
                _microScatterMaterial.SetShaderParameter("zoom_scale", targetScale);
                if (_foliageCardMaterial is not null && GodotObject.IsInstanceValid(_foliageCardMaterial))
                {
                    _foliageCardMaterial.SetShaderParameter("zoom_scale", targetScale);
                }
            }
        }
        else if (_foliageCardMaterial is not null && GodotObject.IsInstanceValid(_foliageCardMaterial))
        {
            _foliageCardMaterial.SetShaderParameter("zoom_scale", targetScale);
        }

        if (_lastMicroVisible == shouldShow && ReferenceEquals(_lastLodRoot, propModelsRoot))
        {
            return;
        }

        _lastMicroVisible = shouldShow;
        _lastLodRoot = propModelsRoot;
        IEnumerable<Node> batches = propModelsRoot is PlanetSceneryRoot scenery
            ? scenery.GetSceneryBatches()
            : propModelsRoot.GetChildren();
        foreach (Node child in batches)
        {
            if (child is MultiMeshInstance3D mm &&
                mm.Name.ToString().StartsWith("MicroScatter_", StringComparison.Ordinal))
            {
                mm.Visible = shouldShow;
            }
        }
    }

    public void ApplyMeshLodToRoot(Node3D? root)
    {
        if (_disposed || root is null || !GodotObject.IsInstanceValid(root))
        {
            return;
        }

        _treeMeshes.Prepare();
        foreach (Node child in root.GetChildren())
        {
            if (child is MultiMeshInstance3D batch)
            {
                _treeMeshes.Apply(batch, _treeDetail);
            }
        }
    }

    private void UpdateTreeDetail(PlanetSceneryRoot root, Node3D? livingResourcesRoot, bool canShowDetail, float orthoSize)
    {
        PlanetSceneryMeshLod.Detail detail = canShowDetail
            ? PlanetSceneryMeshLod.Resolve(_treeDetail, orthoSize)
            : PlanetSceneryMeshLod.Detail.Original;
        if (_treeDetail == detail && ReferenceEquals(_lastTreeRoot, root))
        {
            return;
        }

        _treeDetail = detail;
        _lastTreeRoot = root;
        foreach (Node child in root.GetSceneryBatches())
        {
            if (child is MultiMeshInstance3D batch)
            {
                _treeMeshes.Apply(batch, detail);
            }
        }

        if (livingResourcesRoot is not null && GodotObject.IsInstanceValid(livingResourcesRoot))
        {
            foreach (Node child in livingResourcesRoot.GetChildren())
            {
                if (child is MultiMeshInstance3D batch)
                {
                    _treeMeshes.Apply(batch, detail);
                }
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _treeMeshes.Dispose();
        _lastTreeRoot = null;
        _propMaterial?.Dispose();
        _propMaterial = null;
        _microScatterMaterial?.Dispose();
        _microScatterMaterial = null;
        _foliageCardMaterial?.Dispose();
        _foliageCardMaterial = null;
        _jungleFoliageMaterial?.Dispose();
        _jungleFoliageMaterial = null;
        _jungleBarkMaterial?.Dispose();
        _jungleBarkMaterial = null;
    }

    public static void DisposeStaticCaches()
    {
        PropPbrTextureFactory.DisposeAll();
        PropPbrShaderFactory.DisposeAll();
        FoliageCardFactory.DisposeAll();
        PropGlbMeshLibrary.DisposeAll();
    }
}
