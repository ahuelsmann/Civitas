using Godot;

namespace Civitas.Client;

/// <summary>
/// Generates the continuous, high-resolution sculpted Nordic valley terrain mesh,
/// winding boreal river surface, and mossy granite stepping stones for the
/// Super-Grafik Vertical-Slice Showcase. Zero hex grid lines, zero flat polygons.
/// </summary>
internal static class SuperGrafikShowcaseTerrain
{
    public const float TerrainHalfExtent = 24.0f;
    public const float WaterLevel = -0.32f;
    private const int GridResolution = 160;

    public static float GetRiverCenterZ(float x)
    {
        return 9.2f + 2.3f * MathF.Sin(x * 0.17f - 0.45f) + 0.85f * MathF.Cos(x * 0.31f + 0.8f);
    }

    public static float GetRiverHalfWidth(float x)
    {
        return 2.65f + 0.55f * MathF.Sin(x * 0.23f + 1.1f);
    }

    /// <summary>
    /// Evaluates the exact sculpted ground elevation at world <c>(x, z)</c>.
    /// </summary>
    public static float EvaluateHeight(float x, float z)
    {
        // Gentle rolling boreal valley base
        float h = 0.28f
            + 0.18f * MathF.Sin(x * 0.19f + 0.4f) * MathF.Cos(z * 0.17f - 0.3f)
            + 0.08f * MathF.Sin(x * 0.53f - z * 0.41f)
            + 0.04f * MathF.Cos(x * 1.15f + z * 0.92f);

        // 1. Flat walkable Ur-Siedlung clearing around (0, 0)
        float campDist = MathF.Sqrt(x * x + (z - 0.2f) * (z - 0.2f));
        float campBlend = SmoothStep(5.8f, 2.2f, campDist);
        h = Mathf.Lerp(h, 0.30f + 0.025f * MathF.Sin(x * 1.7f) * MathF.Cos(z * 1.5f), campBlend);

        // 2. Elevated mossy knoll for the Megalithic Stone Circle at (6.0, -4.8)
        float dxStone = x - 6.0f;
        float dzStone = z + 4.8f;
        float stoneDist = MathF.Sqrt(dxStone * dxStone + dzStone * dzStone);
        float stoneKnoll = SmoothStep(5.2f, 2.1f, stoneDist) * 1.05f;
        h += stoneKnoll;

        // 3. Dramatic stepped Nordic granite cliff ledges behind the camp (NW & N-NE)
        float nwCliff = SmoothStep(-2.8f, -7.2f, z + x * 0.28f) * SmoothStep(6.5f, -4.0f, x);
        float neCliff = SmoothStep(-4.5f, -9.8f, z - x * 0.15f) * SmoothStep(1.5f, 9.5f, x);
        float cliffRaw = MathF.Max(nwCliff * 3.15f, neCliff * 3.45f);
        if (cliffRaw > 0.01f)
        {
            // Stepped granite strata shelves + organic crag roughness
            float terrace = MathF.Floor(cliffRaw * 1.35f) / 1.35f;
            float stepped = Mathf.Lerp(cliffRaw, terrace, 0.36f);
            float crag = 0.22f * MathF.Sin(x * 0.95f + z * 0.72f) + 0.11f * MathF.Cos(x * 2.1f - z * 1.8f);
            h += stepped + crag * MathF.Min(1.0f, cliffRaw * 0.55f);
        }

        // 4. Outer valley hillsides on West and East flanks
        float westHill = SmoothStep(-8.0f, -19.5f, x) * 2.85f;
        float eastHill = SmoothStep(11.0f, 21.0f, x) * 2.45f;
        h += westHill + eastHill;

        // 5. Winding Boreal River carved along the southern valley edge
        float riverZ = GetRiverCenterZ(x);
        float riverHalfW = GetRiverHalfWidth(x);
        float distRiver = MathF.Abs(z - riverZ);
        float carve = SmoothStep(riverHalfW + 2.4f, riverHalfW * 0.25f, distRiver);
        h = Mathf.Lerp(h, -1.35f, carve);

        // 6. Far forested riverbank rising across the river
        float farBank = SmoothStep(riverZ + riverHalfW + 1.2f, riverZ + riverHalfW + 9.5f, z) * 3.1f;
        h += farBank;

        return h;
    }

    public static MeshInstance3D BuildTerrainMesh(ShaderMaterial terrainMaterial)
    {
        int vertsPerSide = GridResolution + 1;
        float size = TerrainHalfExtent * 2.0f;
        float step = size / GridResolution;

        var positions = new Vector3[vertsPerSide * vertsPerSide];
        var normals = new Vector3[vertsPerSide * vertsPerSide];
        var colors = new Color[vertsPerSide * vertsPerSide];
        var uvs = new Vector2[vertsPerSide * vertsPerSide];

        for (int gz = 0; gz < vertsPerSide; gz++)
        {
            float z = -TerrainHalfExtent + gz * step;
            for (int gx = 0; gx < vertsPerSide; gx++)
            {
                float x = -TerrainHalfExtent + gx * step;
                float y = EvaluateHeight(x, z);
                int idx = gz * vertsPerSide + gx;

                positions[idx] = new Vector3(x, y, z);
                uvs[idx] = new Vector2(gx / (float)GridResolution, gz / (float)GridResolution);
                colors[idx] = ComputeSplatWeights(x, y, z);
            }
        }

        // Finite-difference smooth normals
        const float eps = 0.22f;
        for (int gz = 0; gz < vertsPerSide; gz++)
        {
            float z = -TerrainHalfExtent + gz * step;
            for (int gx = 0; gx < vertsPerSide; gx++)
            {
                float x = -TerrainHalfExtent + gx * step;
                float hL = EvaluateHeight(x - eps, z);
                float hR = EvaluateHeight(x + eps, z);
                float hD = EvaluateHeight(x, z - eps);
                float hU = EvaluateHeight(x, z + eps);
                normals[gz * vertsPerSide + gx] = new Vector3(hL - hR, 2.0f * eps, hD - hU).Normalized();
            }
        }

        var indices = new int[GridResolution * GridResolution * 6];
        int ptr = 0;
        for (int gz = 0; gz < GridResolution; gz++)
        {
            for (int gx = 0; gx < GridResolution; gx++)
            {
                int i00 = gz * vertsPerSide + gx;
                int i10 = i00 + 1;
                int i01 = i00 + vertsPerSide;
                int i11 = i01 + 1;

                indices[ptr++] = i00;
                indices[ptr++] = i10;
                indices[ptr++] = i11;
                indices[ptr++] = i00;
                indices[ptr++] = i11;
                indices[ptr++] = i01;
            }
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = positions;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = indices;

        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

        return new MeshInstance3D
        {
            Name = "NordicValleyTerrain",
            Mesh = mesh,
            MaterialOverride = terrainMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        };
    }

    public static MeshInstance3D BuildBorealRiverMesh(ShaderMaterial waterMaterial)
    {
        const int segX = 110;
        const int segZ = 20;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        for (int ix = 0; ix < segX; ix++)
        {
            float x0 = -TerrainHalfExtent + (ix / (float)segX) * (TerrainHalfExtent * 2.0f);
            float x1 = -TerrainHalfExtent + ((ix + 1) / (float)segX) * (TerrainHalfExtent * 2.0f);
            float cz0 = GetRiverCenterZ(x0);
            float cz1 = GetRiverCenterZ(x1);
            float hw0 = GetRiverHalfWidth(x0) + 1.35f;
            float hw1 = GetRiverHalfWidth(x1) + 1.35f;

            for (int iz = 0; iz < segZ; iz++)
            {
                float t0 = (iz / (float)segZ) * 2.0f - 1.0f;
                float t1 = ((iz + 1) / (float)segZ) * 2.0f - 1.0f;

                var v00 = new Vector3(x0, WaterLevel, cz0 + t0 * hw0);
                var v10 = new Vector3(x1, WaterLevel, cz1 + t0 * hw1);
                var v11 = new Vector3(x1, WaterLevel, cz1 + t1 * hw1);
                var v01 = new Vector3(x0, WaterLevel, cz0 + t1 * hw0);

                st.SetNormal(Vector3.Up);
                st.SetUV(new Vector2(x0 * 0.1f, t0));
                st.AddVertex(v00);
                st.SetUV(new Vector2(x1 * 0.1f, t0));
                st.AddVertex(v10);
                st.SetUV(new Vector2(x1 * 0.1f, t1));
                st.AddVertex(v11);

                st.SetUV(new Vector2(x0 * 0.1f, t0));
                st.AddVertex(v00);
                st.SetUV(new Vector2(x1 * 0.1f, t1));
                st.AddVertex(v11);
                st.SetUV(new Vector2(x0 * 0.1f, t1));
                st.AddVertex(v01);
            }
        }

        return new MeshInstance3D
        {
            Name = "BorealRiverWater",
            Mesh = st.Commit(),
            MaterialOverride = waterMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    private static Color ComputeSplatWeights(float x, float y, float z)
    {
        // R: worn camp clearing mud + footpath to stone circle + path down to river
        float campMud = SmoothStep(5.8f, 1.8f, MathF.Sqrt((x + 0.5f) * (x + 0.5f) + (z - 0.5f) * (z - 0.5f)));
        float pathToCircle = DistanceToSegmentWeight(new Vector2(x, z), new Vector2(0.4f, 0.1f), new Vector2(5.6f, -4.4f), 1.45f);
        float pathToRiver = DistanceToSegmentWeight(new Vector2(x, z), new Vector2(0.0f, 1.5f), new Vector2(-0.6f, 6.8f), 1.35f);
        float mud = MathF.Min(1.0f, MathF.Max(campMud, MathF.Max(pathToCircle * 0.90f, pathToRiver * 0.72f)));

        // G: wet dark mud near river waterline
        float wet = SmoothStep(WaterLevel + 0.85f, WaterLevel + 0.05f, y);

        // B: subtle Nordic frost / snow patches on upper cool cliff ledges
        float frost = SmoothStep(1.85f, 3.15f, y) * (0.55f + 0.45f * MathF.Sin(x * 0.62f + z * 0.48f));
        return new Color(mud, wet, MathF.Max(0.0f, frost), 1.0f);
    }

    private static float DistanceToSegmentWeight(Vector2 p, Vector2 a, Vector2 b, float width)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        float t = lenSq > 1e-5f ? Math.Clamp((p - a).Dot(ab) / lenSq, 0.0f, 1.0f) : 0.0f;
        float dist = (p - (a + ab * t)).Length();
        return SmoothStep(width, width * 0.25f, dist);
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0.0f, 1.0f);
        return t * t * (3.0f - 2.0f * t);
    }
}
