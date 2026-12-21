namespace Civitas.Core.Generation;

public static partial class PlanetMapGenerator
{
    private const int GeoGridWidth = 540;
    private const int GeoGridHeight = 270;

    private readonly record struct PackedGeoSample(
        short LandMaskBps,
        short BaseElevBps,
        short RidgeBiasBps,
        short MoistBiasBps,
        short WarmthBiasBps);

    private static readonly Lazy<PackedGeoSample[]> CachedEarthGeoGrid = new(BuildEarthGeoGrid);

    private readonly record struct GeoPoint(short LonTenths, short LatTenths);

    private sealed class GeoPolygon
    {
        public GeoPolygon(GeoPoint[] points)
        {
            Points = points;
            short minLon = short.MaxValue;
            short maxLon = short.MinValue;
            short minLat = short.MaxValue;
            short maxLat = short.MinValue;
            for (int i = 0; i < points.Length; i++)
            {
                GeoPoint p = points[i];
                if (p.LonTenths < minLon) minLon = p.LonTenths;
                if (p.LonTenths > maxLon) maxLon = p.LonTenths;
                if (p.LatTenths < minLat) minLat = p.LatTenths;
                if (p.LatTenths > maxLat) maxLat = p.LatTenths;
            }

            MinLon = minLon;
            MaxLon = maxLon;
            MinLat = minLat;
            MaxLat = maxLat;
            WrapsAntimeridian = maxLon > 1800 || minLon < -1800;
        }

        public GeoPoint[] Points { get; }
        public short MinLon { get; }
        public short MaxLon { get; }
        public short MinLat { get; }
        public short MaxLat { get; }
        public bool WrapsAntimeridian { get; }
    }

    private sealed class GeoRidgeChain
    {
        public GeoRidgeChain(GeoPoint[] points, short halfWidthTenths, short elevBoostPct, short ridgePct)
        {
            Points = points;
            HalfWidthTenths = halfWidthTenths;
            ElevBoostPct = elevBoostPct;
            RidgePct = ridgePct;

            short minLon = short.MaxValue;
            short maxLon = short.MinValue;
            short minLat = short.MaxValue;
            short maxLat = short.MinValue;
            for (int i = 0; i < points.Length; i++)
            {
                GeoPoint p = points[i];
                if (p.LonTenths < minLon) minLon = p.LonTenths;
                if (p.LonTenths > maxLon) maxLon = p.LonTenths;
                if (p.LatTenths < minLat) minLat = p.LatTenths;
                if (p.LatTenths > maxLat) maxLat = p.LatTenths;
            }

            MinLon = minLon;
            MaxLon = maxLon;
            MinLat = minLat;
            MaxLat = maxLat;
        }

        public GeoPoint[] Points { get; }
        public short HalfWidthTenths { get; }
        public short ElevBoostPct { get; }
        public short RidgePct { get; }
        public short MinLon { get; }
        public short MaxLon { get; }
        public short MinLat { get; }
        public short MaxLat { get; }
    }

    private readonly record struct GeoBiomeZone(
        short CenterLonTenths,
        short CenterLatTenths,
        short RadiusLonTenths,
        short RadiusLatTenths,
        short FeatherTenths,
        short TargetMoistPct,
        short MoistWeightPct,
        short WarmthDeltaPct);

    private static readonly GeoPolygon[] EarthLandPolygons =
    [
        // North America (Alaska, Canada, USA, Mexico, Central America)
        new([
            new(-1670, 655), new(-1640, 685), new(-1565, 713), new(-1450, 700),
            new(-1360, 695), new(-1250, 702), new(-1100, 685), new(-950, 695),
            new(-850, 685), new(-810, 660), new(-770, 625), new(-660, 600),
            new(-560, 520), new(-640, 495), new(-605, 460), new(-660, 440),
            new(-705, 420), new(-740, 405), new(-760, 355), new(-810, 310),
            new(-802, 255), new(-818, 258), new(-830, 290), new(-875, 303),
            new(-900, 290), new(-970, 260), new(-965, 195), new(-910, 185),
            new(-902, 215), new(-870, 213), new(-882, 165), new(-840, 152),
            new(-825, 116), new(-775, 102), new(-745, 86), new(-768, 60),
            new(-822, 68), new(-862, 95), new(-920, 145), new(-1050, 195), new(-1090, 255), new(-1145, 310),
            new(-1100, 230), new(-1130, 265), new(-1170, 325), new(-1225, 378),
            new(-1245, 460), new(-1275, 505), new(-1345, 575), new(-1470, 605),
            new(-1540, 580), new(-1625, 550), new(-1655, 605),
        ]),
        // Canadian Arctic Archipelago & Newfoundland & Greater Antilles
        new([new(-840, 725), new(-760, 720), new(-640, 660), new(-660, 625), new(-740, 645), new(-830, 690)]),
        new([new(-1240, 735), new(-1160, 765), new(-1000, 775), new(-920, 745), new(-990, 705), new(-1140, 700)]),
        new([new(-590, 510), new(-530, 485), new(-535, 468), new(-590, 478)]),
        new([new(-848, 220), new(-790, 230), new(-743, 203), new(-770, 198), new(-838, 215)]),
        new([new(-740, 198), new(-685, 185), new(-715, 180), new(-742, 186)]),

        // Greenland & Iceland
        new([
            new(-550, 775), new(-350, 815), new(-180, 810), new(-200, 720),
            new(-340, 675), new(-440, 600), new(-520, 645), new(-540, 720), new(-610, 755),
        ]),
        new([new(-240, 662), new(-140, 662), new(-135, 642), new(-225, 636)]),

        // South America
        new([
            new(-798, 95), new(-755, 110), new(-705, 118), new(-610, 105),
            new(-510, 40), new(-485, 0), new(-410, -25), new(-350, -55),
            new(-352, -95), new(-390, -155), new(-415, -225), new(-485, -260),
            new(-535, -335), new(-575, -355), new(-640, -415), new(-675, -475),
            new(-665, -545), new(-715, -550), new(-745, -485), new(-725, -365),
            new(-705, -200), new(-770, -120), new(-810, -50), new(-795, 15), new(-790, 62),
        ]),

        // Great Britain & Ireland
        new([new(-55, 509), new(13, 515), new(18, 530), new(-18, 562), new(-30, 586), new(-60, 578), new(-45, 536)]),
        new([new(-102, 517), new(-60, 524), new(-58, 553), new(-95, 548)]),

        // Eurasia (Iberia, France, Scandinavia, Siberia, Chukotka, East/SE Asia, India, Arabia, Anatolia, Italy, Balkans)
        new([
            new(-56, 368), new(-90, 372), new(-95, 392), new(-93, 430),
            new(-20, 435), new(-48, 476), new(-15, 484), new(20, 492),
            new(55, 535), new(82, 570), new(105, 560), new(100, 542),
            new(190, 545), new(240, 575), new(295, 600), new(220, 605),
            new(245, 652), new(205, 655), new(180, 595), new(130, 558),
            new(105, 595), new(52, 605), new(105, 645), new(150, 685),
            new(260, 712), new(400, 680), new(385, 650), new(440, 670),
            new(550, 685), new(700, 725), new(740, 690), new(950, 755),
            new(1080, 760), new(1260, 735), new(1550, 700), new(1780, 682),
            new(1865, 680), new(1902, 665), new(1878, 644), new(1770, 642),
            new(1620, 595), new(1570, 512),
            new(1555, 565), new(1420, 590), new(1360, 540), new(1410, 490),
            new(1320, 430), new(1290, 390), new(1290, 352), new(1262, 378),
            new(1215, 405), new(1190, 385), new(1225, 372), new(1218, 312),
            new(1140, 225), new(1092, 195), new(1092, 120), new(1050, 88),
            new(1005, 135), new(1038, 15), new(985, 78), new(975, 165),
            new(930, 210), new(900, 220), new(805, 130), new(775, 81),
            new(730, 190), new(690, 225), new(670, 248), new(570, 255),
            new(490, 298), new(515, 260), new(595, 225), new(440, 130),
            new(425, 145), new(355, 285), new(325, 308), new(358, 368),
            new(305, 365), new(265, 385), new(290, 412), new(415, 418),
            new(365, 465), new(295, 458), new(285, 410), new(225, 370),
            new(140, 452), new(125, 454), new(165, 410), new(182, 402),
            new(158, 380), new(122, 418), new(88, 444), new(52, 434),
            new(20, 414), new(-4, 392),
        ]),
        // Sicily
        new([new(125, 382), new(156, 380), new(150, 368), new(126, 375)]),

        // Africa
        new([
            new(325, 308), new(305, 315), new(200, 315), new(120, 330),
            new(105, 368), new(0, 360), new(-56, 348), new(-76, 332),
            new(-175, 148), new(-138, 95), new(-80, 45), new(35, 64),
            new(95, 40), new(118, -60), new(145, -220), new(184, -346),
            new(280, -330), new(350, -200), new(405, -110), new(415, -20),
            new(512, 118), new(432, 118), new(390, 155), new(372, 195),
        ]),
        // Madagascar
        new([new(440, -252), new(472, -250), new(502, -155), new(493, -120), new(445, -172), new(434, -225)]),

        // Sri Lanka & Taiwan & Japan (Kyushu-Honshu + Hokkaido)
        new([new(798, 96), new(818, 82), new(814, 60), new(798, 66)]),
        new([new(1202, 222), new(1219, 251), new(1220, 228), new(1208, 219)]),
        new([
            new(1302, 315), new(1325, 340), new(1368, 348), new(1410, 358),
            new(1416, 412), new(1395, 412), new(1370, 376), new(1315, 348), new(1298, 330),
        ]),
        new([new(1400, 418), new(1455, 434), new(1445, 454), new(1412, 442)]),

        // Maritime Southeast Asia (Sumatra, Java, Borneo, Sulawesi, Philippines, New Guinea)
        new([new(954, 55), new(995, 35), new(1058, -58), new(1040, -60), new(975, 10)]),
        new([new(1055, -66), new(1142, -78), new(1140, -86), new(1060, -75)]),
        new([new(1092, 18), new(1175, 68), new(1188, 12), new(1160, -36), new(1102, -32)]),
        new([new(1192, 15), new(1250, 15), new(1228, -52), new(1194, -52)]),
        new([new(1198, 184), new(1224, 184), new(1238, 134), new(1202, 136)]),
        new([new(1222, 88), new(1264, 92), new(1256, 56), new(1220, 66)]),
        new([new(1315, -18), new(1410, -25), new(1500, -98), new(1475, -104), new(1380, -82), new(1325, -40)]),

        // Australia, Tasmania & New Zealand
        new([
            new(1425, -108), new(1460, -165), new(1535, -275), new(1512, -342),
            new(1450, -385), new(1385, -352), new(1290, -318), new(1152, -344),
            new(1134, -225), new(1225, -178), new(1310, -122), new(1365, -152), new(1410, -150),
        ]),
        new([new(1448, -408), new(1482, -412), new(1478, -436), new(1450, -432)]),
        new([new(1732, -346), new(1782, -378), new(1752, -414), new(1735, -385)]),
        new([new(1715, -412), new(1742, -418), new(1708, -464), new(1666, -460)]),

        // Antarctica (continuous polar ice continent across -180..+180 with Peninsula, Weddell & Ross embayments)
        new([
            new(-1850, -720), new(-1680, -775), new(-1550, -765), new(-1300, -735), new(-950, -720),
            new(-650, -675), new(-625, -625), new(-575, -630), new(-585, -700),
            new(-520, -760), new(-360, -755), new(-200, -705), new(0, -690), new(350, -675),
            new(680, -670), new(730, -695), new(820, -660), new(1150, -662),
            new(1450, -668), new(1680, -715), new(1740, -775), new(1850, -720),
            new(1850, -920), new(-1850, -920),
        ]),
    ];

    private static readonly GeoPolygon[] EarthInlandSeaCutouts =
    [
        // Hudson Bay
        new([new(-945, 630), new(-810, 625), new(-785, 560), new(-825, 515), new(-880, 545), new(-945, 595)]),
        // Great Lakes
        new([new(-920, 475), new(-845, 465), new(-825, 440), new(-765, 438), new(-820, 420), new(-880, 430), new(-915, 460)]),
        // Caspian Sea
        new([new(472, 465), new(535, 455), new(540, 370), new(495, 368), new(475, 415)]),
    ];

    private static readonly GeoRidgeChain[] EarthMountainChains =
    [
        new([new(-1380, 620), new(-1250, 560), new(-1140, 480), new(-1070, 390), new(-1050, 310)], 44, 30, 97),
        new([new(-1220, 480), new(-1190, 370)], 28, 22, 88),
        new([new(-1050, 290), new(-980, 190)], 30, 24, 92),
        new([new(-840, 345), new(-760, 410), new(-680, 470)], 26, 18, 76),
        new([new(-750, 80), new(-775, -40), new(-705, -180), new(-690, -300), new(-715, -430), new(-725, -520)], 36, 32, 98),
        new([new(60, 452), new(110, 468), new(155, 470)], 28, 28, 96),
        new([new(-20, 428), new(25, 425)], 22, 20, 88),
        new([new(190, 485), new(255, 470), new(250, 440)], 24, 20, 84),
        new([new(75, 610), new(140, 660), new(205, 695)], 30, 22, 90),
        new([new(340, 395), new(420, 425), new(475, 412)], 28, 24, 94),
        new([new(450, 355), new(545, 295)], 30, 24, 92),
        new([new(590, 530), new(600, 650)], 26, 18, 82),
        new([new(680, 345), new(745, 375), new(820, 290), new(930, 280)], 46, 36, 100),
        new([new(790, 330), new(930, 330)], 42, 28, 92),
        new([new(760, 415), new(890, 435), new(960, 485)], 36, 26, 94),
        new([new(380, 120), new(385, 60)], 28, 22, 90),
        new([new(1370, 365), new(1395, 385)], 20, 20, 86),
        new([new(-420, 740), new(-360, 690)], 55, 18, 50),
        new([new(400, -760), new(950, -760), new(1550, -730), new(1650, -780)], 55, 20, 74),
    ];

    private static readonly GeoBiomeZone[] EarthBiomeZones =
    [
        // Sahara, Arabia, Gobi/Taklamakan, Australian Outback, Kalahari, Sonora
        new(100, 230, 260, 95, 60, 6, 92, 14),
        new(460, 220, 120, 85, 45, 7, 90, 14),
        new(850, 415, 270, 65, 55, 9, 88, 4),
        new(1300, -245, 140, 65, 45, 8, 90, 10),
        new(190, -230, 70, 65, 35, 12, 84, 6),
        new(-1120, 330, 85, 70, 40, 12, 84, 6),
        // Amazon, Congo, Maritime Southeast Asia Rainforests
        new(-610, -50, 150, 105, 50, 94, 92, 10),
        new(200, -10, 95, 65, 40, 92, 90, 10),
        new(1180, 30, 270, 145, 50, 90, 86, 8),
        // Europe / Gulf Stream temperate & Mediterranean warmth
        new(120, 540, 250, 125, 60, 66, 70, 22),
        new(150, 390, 250, 65, 45, 46, 60, 14),
        // Boreal Taiga (Siberia & Canada)
        new(950, 600, 560, 85, 50, 68, 75, -6),
        new(-1000, 570, 390, 75, 50, 68, 75, -6),
        // Greenland & Antarctica Ice Sheets
        new(-400, 720, 220, 120, 40, 56, 80, -62),
        new(0, -790, 1850, 180, 40, 56, 80, -68),
    ];

    private static PackedGeoSample[] BuildEarthGeoGrid()
    {
        var grid = new PackedGeoSample[GeoGridWidth * GeoGridHeight];
        for (int y = 0; y < GeoGridHeight; y++)
        {
            int latTenths = 900 - ((y * 1800) / (GeoGridHeight - 1));
            int rowOffset = y * GeoGridWidth;
            for (int x = 0; x < GeoGridWidth; x++)
            {
                int lonTenths = ((x * 3600) / GeoGridWidth) - 1800;
                TemplateSampleQ30 s = EvaluateEarthGeographySampleQ30(lonTenths, latTenths);
                grid[rowOffset + x] = new PackedGeoSample(
                    ToBps(s.LandMaskQ30),
                    ToBps(s.BaseElevQ30),
                    ToBps(s.RidgeBiasQ30),
                    ToBps(s.MoistBiasQ30),
                    ToBps(s.WarmthBiasQ30));
            }
        }

        return grid;
    }

    private static short ToBps(long valueQ30) => (short)((valueQ30 * 10_000L) / One);

    private static TemplateSampleQ30 SampleEarthGeographyBilinearQ30(long uQ30, int latTenths)
    {
        PackedGeoSample[] grid = CachedEarthGeoGrid.Value;
        long fxQ30 = uQ30 * GeoGridWidth;
        int rawX0 = (int)(fxQ30 >> 30);
        long txQ30 = fxQ30 - ((long)rawX0 << 30);
        int x0 = rawX0 % GeoGridWidth;
        int x1 = (x0 + 1) % GeoGridWidth;

        long vGeoQ30 = Math.Clamp(((long)(900 - latTenths) * One) / 1800L, 0L, One);
        long fyQ30 = vGeoQ30 * (GeoGridHeight - 1);
        int y0 = Math.Clamp((int)(fyQ30 >> 30), 0, GeoGridHeight - 1);
        int y1 = Math.Min(y0 + 1, GeoGridHeight - 1);
        long tyQ30 = fyQ30 - ((long)y0 << 30);

        PackedGeoSample s00 = grid[(y0 * GeoGridWidth) + x0];
        PackedGeoSample s10 = grid[(y0 * GeoGridWidth) + x1];
        PackedGeoSample s01 = grid[(y1 * GeoGridWidth) + x0];
        PackedGeoSample s11 = grid[(y1 * GeoGridWidth) + x1];

        return new TemplateSampleQ30(
            LandMaskQ30: BilerpBpsToQ30(s00.LandMaskBps, s10.LandMaskBps, s01.LandMaskBps, s11.LandMaskBps, txQ30, tyQ30),
            BaseElevQ30: BilerpBpsToQ30(s00.BaseElevBps, s10.BaseElevBps, s01.BaseElevBps, s11.BaseElevBps, txQ30, tyQ30),
            RidgeBiasQ30: BilerpBpsToQ30(s00.RidgeBiasBps, s10.RidgeBiasBps, s01.RidgeBiasBps, s11.RidgeBiasBps, txQ30, tyQ30),
            MoistBiasQ30: BilerpBpsToQ30(s00.MoistBiasBps, s10.MoistBiasBps, s01.MoistBiasBps, s11.MoistBiasBps, txQ30, tyQ30),
            WarmthBiasQ30: BilerpBpsToQ30(s00.WarmthBiasBps, s10.WarmthBiasBps, s01.WarmthBiasBps, s11.WarmthBiasBps, txQ30, tyQ30));
    }

    private static long BilerpBpsToQ30(short v00, short v10, short v01, short v11, long txQ30, long tyQ30)
    {
        long a00 = (v00 * One) / 10_000L;
        long a10 = (v10 * One) / 10_000L;
        long a01 = (v01 * One) / 10_000L;
        long a11 = (v11 * One) / 10_000L;
        long top = a00 + DeterministicNoise.MulQ30(a10 - a00, txQ30);
        long bot = a01 + DeterministicNoise.MulQ30(a11 - a01, txQ30);
        return top + DeterministicNoise.MulQ30(bot - top, tyQ30);
    }

    private static TemplateSampleQ30 EvaluateEarthGeographySampleQ30(int lonTenths, int latTenths)
    {
        const int landPadTenths = 30;
        int landSignedHundredths = -10_000;

        for (int i = 0; i < EarthLandPolygons.Length; i++)
        {
            GeoPolygon poly = EarthLandPolygons[i];
            if (latTenths < poly.MinLat - landPadTenths || latTenths > poly.MaxLat + landPadTenths)
            {
                continue;
            }

            int bestForPoly = EvaluatePolygonSignedDistWrapped(poly, lonTenths, latTenths, landPadTenths);
            if (bestForPoly > landSignedHundredths)
            {
                landSignedHundredths = bestForPoly;
            }
        }

        for (int i = 0; i < EarthInlandSeaCutouts.Length; i++)
        {
            GeoPolygon sea = EarthInlandSeaCutouts[i];
            if (latTenths < sea.MinLat - landPadTenths || latTenths > sea.MaxLat + landPadTenths ||
                lonTenths < sea.MinLon - landPadTenths || lonTenths > sea.MaxLon + landPadTenths)
            {
                continue;
            }

            int seaSigned = EvaluatePolygonSignedDistTenths(sea.Points, lonTenths, latTenths);
            if (-seaSigned < landSignedHundredths)
            {
                landSignedHundredths = -seaSigned;
            }
        }

        long landMaskQ30 = MapSignedDistToLandMaskQ30(landSignedHundredths);
        long baseElevQ30 = MapSignedDistToBaseElevQ30(landSignedHundredths);

        long ridgeBiasQ30 = PctQ30(20);
        if (landSignedHundredths > -60)
        {
            long maxElevBoostQ30 = 0L;
            for (int i = 0; i < EarthMountainChains.Length; i++)
            {
                GeoRidgeChain chain = EarthMountainChains[i];
                if (latTenths < chain.MinLat - chain.HalfWidthTenths ||
                    latTenths > chain.MaxLat + chain.HalfWidthTenths ||
                    lonTenths < chain.MinLon - chain.HalfWidthTenths ||
                    lonTenths > chain.MaxLon + chain.HalfWidthTenths)
                {
                    continue;
                }

                long distHundredths = EvaluatePolylineDistHundredths(chain.Points, lonTenths, latTenths);
                long halfWidthHundredths = chain.HalfWidthTenths * 10L;
                if (distHundredths < halfWidthHundredths)
                {
                    long strengthQ30 = ((halfWidthHundredths - distHundredths) * One) / halfWidthHundredths;
                    long boostQ30 = DeterministicNoise.MulQ30(strengthQ30, PctQ30(chain.ElevBoostPct));
                    if (boostQ30 > maxElevBoostQ30)
                    {
                        maxElevBoostQ30 = boostQ30;
                    }

                    long candidateRidgeQ30 = DeterministicNoise.MulQ30(strengthQ30, PctQ30(chain.RidgePct));
                    if (candidateRidgeQ30 > ridgeBiasQ30)
                    {
                        ridgeBiasQ30 = candidateRidgeQ30;
                    }
                }
            }

            baseElevQ30 = Math.Clamp(baseElevQ30 + maxElevBoostQ30, 0L, One);
        }

        long moistBiasQ30 = PctQ30(54);
        long warmthBiasQ30 = 0L;
        for (int i = 0; i < EarthBiomeZones.Length; i++)
        {
            GeoBiomeZone zone = EarthBiomeZones[i];
            int dLon = Math.Abs(lonTenths - zone.CenterLonTenths);
            int dLat = Math.Abs(latTenths - zone.CenterLatTenths);
            int boundLon = zone.RadiusLonTenths + zone.FeatherTenths;
            int boundLat = zone.RadiusLatTenths + zone.FeatherTenths;
            if (dLon >= boundLon || dLat >= boundLat)
            {
                continue;
            }

            // Smooth elliptical distance falloff in Q30 keeps biome belts organic instead of straight hex rows.
            long nxQ30 = ((long)dLon * One) / boundLon;
            long nyQ30 = ((long)dLat * One) / boundLat;
            long rSqQ30 = DeterministicNoise.MulQ30(nxQ30, nxQ30) + DeterministicNoise.MulQ30(nyQ30, nyQ30);
            if (rSqQ30 >= One)
            {
                continue;
            }

            long coreRatioQ30 = ((long)zone.RadiusLatTenths * One) / boundLat;
            long coreSqQ30 = DeterministicNoise.MulQ30(coreRatioQ30, coreRatioQ30);
            long weightQ30 = rSqQ30 <= coreSqQ30
                ? One
                : ((One - rSqQ30) * One) / Math.Max(1L, One - coreSqQ30);

            long blendQ30 = DeterministicNoise.MulQ30(weightQ30, PctQ30(zone.MoistWeightPct));
            moistBiasQ30 = moistBiasQ30 + DeterministicNoise.MulQ30(PctQ30(zone.TargetMoistPct) - moistBiasQ30, blendQ30);
            warmthBiasQ30 += DeterministicNoise.MulQ30(weightQ30, PctQ30(zone.WarmthDeltaPct));
        }

        // Gentle wetland basins in deep Amazon, Congo, and Ganges delta enable natural tropical marshes.
        if (landSignedHundredths > 40 &&
            ((lonTenths is >= -660 and <= -490 && latTenths is >= -70 and <= 20) ||
             (lonTenths is >= 150 and <= 240 && latTenths is >= -30 and <= 30) ||
             (lonTenths is >= 870 and <= 920 && latTenths is >= 215 and <= 248)))
        {
            baseElevQ30 = Math.Min(baseElevQ30, PctQ30(50));
        }

        return new TemplateSampleQ30(
            LandMaskQ30: landMaskQ30,
            BaseElevQ30: baseElevQ30,
            RidgeBiasQ30: ridgeBiasQ30,
            MoistBiasQ30: Math.Clamp(moistBiasQ30, 0L, One),
            WarmthBiasQ30: Math.Clamp(warmthBiasQ30, -PctQ30(75), PctQ30(40)));
    }

    private static int EvaluatePolygonSignedDistWrapped(GeoPolygon poly, int lonTenths, int latTenths, int padTenths)
    {
        int best = -10_000;
        if (lonTenths >= poly.MinLon - padTenths && lonTenths <= poly.MaxLon + padTenths)
        {
            best = EvaluatePolygonSignedDistTenths(poly.Points, lonTenths, latTenths);
        }

        if (poly.WrapsAntimeridian)
        {
            int shiftedEast = lonTenths + 3600;
            if (shiftedEast >= poly.MinLon - padTenths && shiftedEast <= poly.MaxLon + padTenths)
            {
                best = Math.Max(best, EvaluatePolygonSignedDistTenths(poly.Points, shiftedEast, latTenths));
            }

            int shiftedWest = lonTenths - 3600;
            if (shiftedWest >= poly.MinLon - padTenths && shiftedWest <= poly.MaxLon + padTenths)
            {
                best = Math.Max(best, EvaluatePolygonSignedDistTenths(poly.Points, shiftedWest, latTenths));
            }
        }

        return best;
    }

    private static int EvaluatePolygonSignedDistTenths(GeoPoint[] pts, int px, int py)
    {
        bool inside = false;
        long minDistSq = long.MaxValue;
        int n = pts.Length;

        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            int ax = pts[j].LonTenths;
            int ay = pts[j].LatTenths;
            int bx = pts[i].LonTenths;
            int by = pts[i].LatTenths;

            if ((ay > py) != (by > py))
            {
                long lhs = (long)(px - ax) * (by - ay);
                long rhs = (long)(bx - ax) * (py - ay);
                if (by > ay ? lhs < rhs : lhs > rhs)
                {
                    inside = !inside;
                }
            }

            long distSq = PointToSegmentDistSqTenths(px, py, ax, ay, bx, by);
            if (distSq < minDistSq)
            {
                minDistSq = distSq;
            }
        }

        int distHundredths = (int)DeterministicNoise.IntegerSqrt(minDistSq * 100L);
        return inside ? distHundredths : -distHundredths;
    }

    private static long EvaluatePolylineDistHundredths(GeoPoint[] pts, int px, int py)
    {
        long minDistSq = long.MaxValue;
        for (int i = 0; i < pts.Length - 1; i++)
        {
            long distSq = PointToSegmentDistSqTenths(
                px,
                py,
                pts[i].LonTenths,
                pts[i].LatTenths,
                pts[i + 1].LonTenths,
                pts[i + 1].LatTenths);
            if (distSq < minDistSq)
            {
                minDistSq = distSq;
            }
        }

        return DeterministicNoise.IntegerSqrt(minDistSq * 100L);
    }

    private static long PointToSegmentDistSqTenths(int px, int py, int ax, int ay, int bx, int by)
    {
        long abx = bx - ax;
        long aby = by - ay;
        long apx = px - ax;
        long apy = py - ay;
        long lenSq = (abx * abx) + (aby * aby);
        long dot = (apx * abx) + (apy * aby);
        if (dot <= 0L)
        {
            return (apx * apx) + (apy * apy);
        }

        if (dot >= lenSq)
        {
            long bpx = px - bx;
            long bpy = py - by;
            return (bpx * bpx) + (bpy * bpy);
        }

        long cross = (apx * aby) - (apy * abx);
        return (cross * cross) / lenSq;
    }

    private static long MapSignedDistToLandMaskQ30(int signedHundredths)
    {
        const int halfBand = 120;
        if (signedHundredths >= halfBand)
        {
            return One;
        }

        if (signedHundredths <= -halfBand)
        {
            return 0L;
        }

        return ((long)(signedHundredths + halfBand) * One) / (2L * halfBand);
    }

    private static long MapSignedDistToBaseElevQ30(int signedHundredths)
    {
        if (signedHundredths >= 260)
        {
            return PctQ30(60);
        }

        if (signedHundredths >= 0)
        {
            return PctQ30(50) + (((long)signedHundredths * PctQ30(10)) / 260L);
        }

        if (signedHundredths >= -200)
        {
            return PctQ30(49) + (((long)signedHundredths * PctQ30(35)) / 200L);
        }

        return PctQ30(14);
    }
}
