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

    private ShaderMaterial? _propMaterial;
    private ShaderMaterial? _microScatterMaterial;
    private ShaderMaterial? _foliageCardMaterial;
    private ShaderMaterial? _jungleFoliageMaterial;
    private ShaderMaterial? _jungleBarkMaterial;
    private ShaderMaterial? _crystalIceMaterial;
    private string _terrainSurfaceStyle = UserSettings.TerrainSurfaceStylized;
    private Node3D? _lastLodRoot;
    private bool? _lastMicroVisible;
    private float _lastMicroZoomScale = -1.0f;
    private bool _disposed;

    public ShaderMaterial GetPropMaterial()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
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

    public ShaderMaterial GetCrystalIceMaterial()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _crystalIceMaterial ??= PropPbrShaderFactory.CreateCrystalIcePbrMaterial(_terrainSurfaceStyle);
    }

    public void SetTerrainSurfaceStyle(string terrainSurfaceStyle)
    {
        _terrainSurfaceStyle = UserSettings.NormalizeTerrainSurfaceStyle(terrainSurfaceStyle);
        foreach (ShaderMaterial? mat in new[] { _propMaterial, _microScatterMaterial, _jungleFoliageMaterial, _jungleBarkMaterial, _crystalIceMaterial })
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
    }

    public void UpdateZoomLod(Node3D? propModelsRoot, MapScale activeScale, float orthoSize, bool isSymbolic2DMode)
    {
        if (_disposed || propModelsRoot is null || !GodotObject.IsInstanceValid(propModelsRoot))
        {
            return;
        }

        bool shouldShow = activeScale == MapScale.Planet && !isSymbolic2DMode && orthoSize < CullOrtho;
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
        foreach (Node child in propModelsRoot.GetChildren())
        {
            if (child is MultiMeshInstance3D mm &&
                mm.Name.ToString().StartsWith("MicroScatter_", StringComparison.Ordinal))
            {
                mm.Visible = shouldShow;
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
        _crystalIceMaterial?.Dispose();
        _crystalIceMaterial = null;
    }

    public static void DisposeStaticCaches()
    {
        PropPbrTextureFactory.DisposeAll();
        PropPbrShaderFactory.DisposeAll();
        FoliageCardFactory.DisposeAll();
        PropGlbMeshLibrary.DisposeAll();
    }
}
