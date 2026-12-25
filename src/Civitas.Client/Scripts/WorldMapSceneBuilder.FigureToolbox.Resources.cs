using Civitas.Application.Presentation;
using Godot;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
    private void EnsureShowcaseRenderResources()
    {
        if (_showcaseShadowRingMaterial is not null)
        {
            return;
        }

        _showcaseShadowRingMaterial = HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true);
        _showcaseShadowRingMaterial.DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled;

        _showcaseAirShader = new Shader { Code = TurkeyEasterEggBuilder.AirVehicleHoverShaderSource };
        _showcaseKaanMaterial = TurkeyEasterEggBuilder.CreateAirHoverMaterial(
            _showcaseAirShader,
            hoverSpeed: 2.35f,
            hoverAmp: 0.036f,
            bankAmp: 0.095f,
            phaseOffset: 0.4f);
        _showcaseBayraktarMaterial = TurkeyEasterEggBuilder.CreateAirHoverMaterial(
            _showcaseAirShader,
            hoverSpeed: 1.85f,
            hoverAmp: 0.028f,
            bankAmp: 0.065f,
            phaseOffset: 2.1f);

        _showcaseAnadoluMesh = TurkeyEasterEggBuilder.BuildAnadoluCarrierMesh();
        _showcaseAltayMesh = TurkeyEasterEggBuilder.BuildAltayTankMesh();
        _showcaseKaanMesh = TurkeyEasterEggBuilder.BuildKaanFighterMesh();
        _showcaseBayraktarMesh = TurkeyEasterEggBuilder.BuildBayraktarDroneMesh();
        _showcaseAirShadowMesh = TurkeyEasterEggBuilder.BuildAirShadowMarkerMesh();
    }

    private void DisposeShowcaseRenderResources()
    {
        _showcaseFiguresBySession.Clear();
        _showcaseAnadoluMesh?.Dispose();
        _showcaseAnadoluMesh = null;
        _showcaseAltayMesh?.Dispose();
        _showcaseAltayMesh = null;
        _showcaseKaanMesh?.Dispose();
        _showcaseKaanMesh = null;
        _showcaseBayraktarMesh?.Dispose();
        _showcaseBayraktarMesh = null;
        _showcaseAirShadowMesh?.Dispose();
        _showcaseAirShadowMesh = null;
        _showcaseShadowRingMaterial?.Dispose();
        _showcaseShadowRingMaterial = null;
        _showcaseKaanMaterial?.Dispose();
        _showcaseKaanMaterial = null;
        _showcaseBayraktarMaterial?.Dispose();
        _showcaseBayraktarMaterial = null;
        _showcaseAirShader?.Dispose();
        _showcaseAirShader = null;
    }
}
