using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

public static partial class PlanetMapGenerator
{
    private const int EarthTemplateWidth = 80;
    private const int EarthTemplateHeight = 48;

    private readonly record struct TemplateSampleQ30(
        long LandMaskQ30,
        long BaseElevQ30,
        long RidgeBiasQ30,
        long MoistBiasQ30,
        long WarmthBiasQ30);

    // 80x48 equirectangular geographic Earth template (cols: -180..+180 deg, rows: +90N..-90S).
    // Legend: .=ocean, ~=shelf/inland sea, g=grassland, p=plains, f=forest/taiga,
    // j=jungle, d=desert, h=hills/highlands, m=mountains, t=tundra, s=snow/ice.
    private static readonly string[] EarthTemplateRows =
    [
        "................................................................................", // 00
        ".................ttt.....sssss..................................................", // 01
        "...............tttttt...sssssss...........tt..........ttt.......................", // 02
        "..............ttttttt...sssssss..........ttt.........tttttttt...................", // 03
        "....tttt.....tttttttt...ssssss..ss.......tttt.......ttttttttttttt....tttt.......", // 04
        "..ttttttt..tttttttttt~...sssss..tt......ttfftt....tttttttttttttttttttttttttt....", // 05
        "..ttmhfftttttttttttt~~~..sstst...tt....tfffhftt..tfffffffffffffffffffffffftttt..", // 06
        ".tffmmffffffffffttt~~~~~~.ttt.....tt...tfffhfffftmfffffffffffffffffffffffffhft..", // 07
        "....mmmmfffffffff~~fffff...............tfffhfffffmffffffffffffffffffffffffhhft..", // 08
        ".....mmhfffffffffggffffff............gg~gffhhfffmfffffffffffffffffffffffffhft...", // 09
        "......mmhhffppppggggggggff...........gg~fmmhggggffppppffffffffffffffffffhhft....", // 10
        "......dmhhppppppgggggggff...........g.gffmmgggggppppppppffffffffffffffffhff.....", // 11
        ".......dmhhpppppggggggff............gggmmmmgggggpppppppppphffffffffffffhff......", // 12
        "........dhhhppppggggggf.............phh~mhhggggpppddddppphhhmggggggffg.hh.......", // 13
        ".........ddhhppgggggg~..............~~~h~mhh~~ppddddddddmmmmmgggggggf..hf.......", // 14
        "..........dddhgg~~~~~~...............~~~~~~~~dddddddddmmmmmmmgggggggg..g........", // 15
        "...........ddhj~~~jj~...............dddddddd~~dddddddmmmhmmmmgggggjjg...........", // 16
        "............dhj~~~~~~...............dddddddddd~dddddddhhgppjjjjjjjjj............", // 17
        ".............hhjj~~j................ddddddddddd~dddddhhggggppjjjjjj.............", // 18
        "...............hhj...................pppddddddd~~ddd.ggggppjjjj~jj..............", // 19
        "................jj...................jjjjpppppdd~dd..ggppp~jjj~~j...............", // 20
        ".................jjmmjj..............jjjjjppppphhmd...ggp~~jj~~~................", // 21
        "...................jmjjjjjj..............jjjjjmmhhd....~jj~~jj~.................", // 22
        "...................jmjjjjjjjj............jjjjjmmh........jj~jjj~~~~.............", // 23
        "....................jmjjjjjjjjj..........jjjjjhhp........~j~~jj~jjjj............", // 24
        "....................mmjjjjjjjjpp.........ppppphhp..j..........~~~~~.............", // 25
        "....................mmppjjjjpppp.........ppppphhp..j............pppppp..........", // 26
        "....................mhppppppppp..........dddpppp...h...........dppppppp.........", // 27
        ".....................mhppppggg...........dddppph...p..........dddddppppg........", // 28
        ".....................mhpppggg............ddppph...............ddddddpppg........", // 29
        "......................mhhggg..............ppph................dddppppgg.........", // 30
        "......................mhggg................hh..................pppgggg..........", // 31
        "......................mhpg.......................................g..g.......g...", // 32
        "......................mpg...........................................g......gh...", // 33
        "......................mg...................................................h....", // 34
        "......................t.........................................................", // 35
        "................................................................................", // 36
        "................................................................................", // 37
        ".......................ts.......................................................", // 38
        "......................sst.......................................................", // 39
        "......................sss..............ttssssst.................................", // 40
        ".....................sssss~~~....ttttsssssssssssssstt..tttsssssssssssstt........", // 41
        ".............ttssssssssss~~~~...ssssssssssssssssssssssssssssssssssssssssst......", // 42
        "..........tssssssssssssss~~~..sssssssssssssssssssssssssssssssssssssssssssssst...", // 43
        "ss.....sssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssss", // 44
        "ssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssss", // 45
        "ssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssssss", // 46
        "................................................................................", // 47
    ];

    internal static IReadOnlyList<string> GetEarthTemplateRows() => EarthTemplateRows;

    private static bool ShouldUseEarthContinentShaping(
        HexMapDimensions dimensions,
        PlanetKind kind,
        PlanetBodyKind? bodyKind,
        bool useEarthTemplate) =>
        useEarthTemplate &&
        kind == PlanetKind.EarthLike &&
        bodyKind != PlanetBodyKind.Moon &&
        dimensions.TotalTiles > 1200;

    private static long EvaluateEarthTemplateV4Q30(
        int col,
        int row,
        HexMapDimensions dimensions,
        long rawElevQ30,
        long archElevQ30,
        long angleQ30,
        long latNormQ30,
        WorldSeed elevationSeed,
        ref long ridgeQ30,
        ref long moistureQ30,
        out long warmthBiasQ30)
    {
        // Gentle seed-driven domain warp keeps coastlines fresh across seeds while preserving true Earth geometry.
        long warpRadiusQ30 = (22L * One) / 10L;
        long warpSampleLon = DeterministicNoise.SampleCylinderFbmQ30(
            elevationSeed.Derive(0x4541_5254_4857_0303UL),
            angleQ30,
            latNormQ30,
            warpRadiusQ30,
            warpRadiusQ30,
            octaves: 2);
        long warpSampleLat = DeterministicNoise.SampleCylinderFbmQ30(
            elevationSeed.Derive(0x4541_5254_4857_0404UL),
            angleQ30,
            latNormQ30,
            warpRadiusQ30,
            warpRadiusQ30,
            octaves: 2);

        long uQ30 = ((2L * col + (row & 1)) * One) / (2L * dimensions.Width);
        long vQ30 = (row * One) / Math.Max(1, dimensions.Height - 1);

        long wLonQ30 = ((warpSampleLon - (One / 2L)) * 18L) / 1000L; // +-0.9% map width (~3.2 deg)
        long wLatQ30 = ((warpSampleLat - (One / 2L)) * 22L) / 1000L; // +-1.1% map height (~2.0 deg)

        long warpedUQ30 = WrapUnitQ30(uQ30 + wLonQ30);
        long warpedVQ30 = Math.Clamp(vQ30 + wLatQ30, 0L, One);

        TemplateSampleQ30 sample = SampleEarthTemplateBilinearQ30(warpedUQ30, warpedVQ30);

        // Concentrate organic fractal detail along coastal transitions while keeping continent interiors cohesive.
        long oneMinusLandQ30 = One - sample.LandMaskQ30;
        long coastFactorQ30 = Math.Clamp(4L * DeterministicNoise.MulQ30(sample.LandMaskQ30, oneMinusLandQ30), 0L, One);
        long jitterAmpQ30 = PctQ30(25) + ((coastFactorQ30 * 75L) / 100L);

        long rawReliefQ30 = rawElevQ30 - (One / 2L);
        long archReliefQ30 = archElevQ30 - (One / 2L);
        long rawCoastNoiseQ30 = ((rawReliefQ30 * 24L) / 100L) + ((archReliefQ30 * 14L) / 100L);
        long coastJitterQ30 = DeterministicNoise.MulQ30(rawCoastNoiseQ30, jitterAmpQ30);

        long shapedElevQ30 = Math.Clamp(sample.BaseElevQ30 + coastJitterQ30, 0L, One);

        if (sample.RidgeBiasQ30 > PctQ30(40))
        {
            ridgeQ30 = Math.Clamp(((sample.RidgeBiasQ30 * 72L) + (ridgeQ30 * 28L)) / 100L, 0L, One);
        }
        else
        {
            ridgeQ30 = Math.Clamp((ridgeQ30 * 65L) / 100L, 0L, One);
        }

        moistureQ30 = Math.Clamp(((sample.MoistBiasQ30 * 68L) + (moistureQ30 * 32L)) / 100L, 0L, One);
        warmthBiasQ30 = sample.WarmthBiasQ30;
        return shapedElevQ30;
    }

    private static TemplateSampleQ30 SampleEarthTemplateBilinearQ30(long uQ30, long vQ30)
    {
        long fxQ30 = uQ30 * EarthTemplateWidth;
        int x0 = (int)(fxQ30 >> 30);
        long txQ30 = fxQ30 - ((long)x0 << 30);
        x0 %= EarthTemplateWidth;
        if (x0 < 0)
        {
            x0 += EarthTemplateWidth;
        }

        int x1 = (x0 + 1) % EarthTemplateWidth;

        long fyQ30 = vQ30 * (EarthTemplateHeight - 1);
        int y0 = Math.Clamp((int)(fyQ30 >> 30), 0, EarthTemplateHeight - 1);
        int y1 = Math.Min(y0 + 1, EarthTemplateHeight - 1);
        long tyQ30 = y0 == y1 ? 0L : fyQ30 - ((long)y0 << 30);

        TemplateSampleQ30 s00 = DecodeTemplateCell(EarthTemplateRows[y0][x0]);
        TemplateSampleQ30 s10 = DecodeTemplateCell(EarthTemplateRows[y0][x1]);
        TemplateSampleQ30 s01 = DecodeTemplateCell(EarthTemplateRows[y1][x0]);
        TemplateSampleQ30 s11 = DecodeTemplateCell(EarthTemplateRows[y1][x1]);

        return new TemplateSampleQ30(
            LandMaskQ30: BilerpQ30(s00.LandMaskQ30, s10.LandMaskQ30, s01.LandMaskQ30, s11.LandMaskQ30, txQ30, tyQ30),
            BaseElevQ30: BilerpQ30(s00.BaseElevQ30, s10.BaseElevQ30, s01.BaseElevQ30, s11.BaseElevQ30, txQ30, tyQ30),
            RidgeBiasQ30: BilerpQ30(s00.RidgeBiasQ30, s10.RidgeBiasQ30, s01.RidgeBiasQ30, s11.RidgeBiasQ30, txQ30, tyQ30),
            MoistBiasQ30: BilerpQ30(s00.MoistBiasQ30, s10.MoistBiasQ30, s01.MoistBiasQ30, s11.MoistBiasQ30, txQ30, tyQ30),
            WarmthBiasQ30: BilerpQ30(s00.WarmthBiasQ30, s10.WarmthBiasQ30, s01.WarmthBiasQ30, s11.WarmthBiasQ30, txQ30, tyQ30));
    }

    private static TemplateSampleQ30 DecodeTemplateCell(char code) =>
        code switch
        {
            '~' => new(PctQ30(12), PctQ30(32), PctQ30(15), PctQ30(52), 0L),
            'g' => new(One, PctQ30(56), PctQ30(22), PctQ30(60), 0L),
            'p' => new(One, PctQ30(56), PctQ30(20), PctQ30(40), 0L),
            'f' => new(One, PctQ30(59), PctQ30(26), PctQ30(68), 0L),
            'j' => new(One, PctQ30(55), PctQ30(18), PctQ30(92), PctQ30(8)),
            'd' => new(One, PctQ30(56), PctQ30(24), PctQ30(14), PctQ30(10)),
            'h' => new(One, PctQ30(76), PctQ30(52), PctQ30(46), -PctQ30(4)),
            'm' => new(One, PctQ30(88), PctQ30(94), PctQ30(48), -PctQ30(12)),
            't' => new(One, PctQ30(57), PctQ30(26), PctQ30(52), -PctQ30(26)),
            's' => new(One, PctQ30(70), PctQ30(60), PctQ30(56), -PctQ30(48)),
            _ => new(0L, PctQ30(14), PctQ30(15), PctQ30(50), 0L),
        };

    private static long BilerpQ30(long v00, long v10, long v01, long v11, long txQ30, long tyQ30)
    {
        long top = v00 + DeterministicNoise.MulQ30(v10 - v00, txQ30);
        long bot = v01 + DeterministicNoise.MulQ30(v11 - v01, txQ30);
        return top + DeterministicNoise.MulQ30(bot - top, tyQ30);
    }

    private static long WrapUnitQ30(long uQ30)
    {
        long m = uQ30 % One;
        return m < 0L ? m + One : m;
    }
}
