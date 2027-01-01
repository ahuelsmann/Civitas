extends RefCounted

# Civitas Sprint B (#129) — Deterministic Per-Exoplanet World Identity Generator
# Every exoplanet across the 36+ system galaxy gets its own deterministic theme,
# painterly sky/horizon/ocean/foliage/terrain color signature, and exotic German landscape fields!

const THEMES := [
	{
		"theme_id": "CrystalSpireWorld",
		"theme_label_de": "KRISTALL-WELT",
		"theme_label_en": "Crystal Spire World",
		"sky_top": Color(0.16, 0.14, 0.44),
		"sky_mid": Color(0.46, 0.30, 0.62),
		"sky_horizon": Color(0.92, 0.68, 0.72),
		"ground_bottom": Color(0.08, 0.12, 0.28),
		"ground_horizon": Color(0.56, 0.64, 0.78),
		"sun_halo": Color(1.00, 0.84, 0.72),
		"cloud_wisp": Color(0.98, 0.88, 0.94),
		"sun_color": Color(1.00, 0.86, 0.76),
		"sky_fill": Color(0.48, 0.46, 0.92),
		"fog_color": Color(0.76, 0.62, 0.78),
		"ocean_shallow": Color(0.14, 0.72, 0.74),
		"ocean_deep": Color(0.05, 0.22, 0.46),
		"ocean_foam": Color(0.88, 0.96, 1.00),
		"terrain_tint_a": Color(0.96, 0.84, 1.12),
		"terrain_tint_b": Color(1.12, 0.92, 0.96),
		"foliage_deep": Color(0.14, 0.12, 0.36),
		"foliage_mid": Color(0.32, 0.24, 0.62),
		"foliage_top": Color(0.58, 0.56, 0.92),
		"foliage_rim": Color(0.96, 0.78, 1.00),
		"pools": {
			"forest": ["exo_amethyst_sporen_wald", "exo_leuchtmoos_urwald", "exo_kristall_saeulen_wueste"],
			"highland": ["exo_kristall_saeulen_wueste", "exo_plasma_geysir_plateau", "exo_doppelstern_schatten_canyon", "exo_gletscher_kristall_fjord"],
			"lowland": ["exo_kristall_saeulen_wueste", "exo_obsidian_spiegel_ebene", "exo_asche_diamant_steppe"],
			"coast": ["exo_indigo_ozean_archipel", "exo_gletscher_kristall_fjord", "exo_korallen_kontinent"],
		},
	},
	{
		"theme_id": "GiantMushroomJungle",
		"theme_label_de": "RIESENPILZ-WELT",
		"theme_label_en": "Giant Mushroom Jungle",
		"sky_top": Color(0.08, 0.26, 0.38),
		"sky_mid": Color(0.22, 0.54, 0.56),
		"sky_horizon": Color(0.86, 0.86, 0.62),
		"ground_bottom": Color(0.05, 0.18, 0.26),
		"ground_horizon": Color(0.36, 0.68, 0.66),
		"sun_halo": Color(1.00, 0.92, 0.68),
		"cloud_wisp": Color(0.92, 0.98, 0.88),
		"sun_color": Color(1.00, 0.93, 0.74),
		"sky_fill": Color(0.28, 0.70, 0.76),
		"fog_color": Color(0.56, 0.78, 0.74),
		"ocean_shallow": Color(0.10, 0.68, 0.64),
		"ocean_deep": Color(0.04, 0.16, 0.42),
		"ocean_foam": Color(0.82, 1.00, 0.94),
		"terrain_tint_a": Color(0.84, 1.08, 0.96),
		"terrain_tint_b": Color(1.04, 1.06, 0.82),
		"foliage_deep": Color(0.06, 0.24, 0.28),
		"foliage_mid": Color(0.14, 0.52, 0.48),
		"foliage_top": Color(0.42, 0.82, 0.66),
		"foliage_rim": Color(0.84, 1.00, 0.82),
		"pools": {
			"forest": ["exo_riesenpilz_dschungel", "exo_leuchtmoos_urwald", "exo_amethyst_sporen_wald"],
			"highland": ["exo_amethyst_sporen_wald", "exo_plasma_geysir_plateau", "exo_riesenpilz_dschungel"],
			"lowland": ["exo_riesenpilz_dschungel", "exo_gold_sporen_moor", "exo_leuchtmoos_urwald"],
			"coast": ["exo_biolumineszente_nacht_lagune", "exo_sternenlicht_paradies_insel", "exo_korallen_kontinent"],
		},
	},
	{
		"theme_id": "PurpleSavannaWorld",
		"theme_label_de": "PURPUR-SAVANNEN-WELT",
		"theme_label_en": "Purple Savanna World",
		"sky_top": Color(0.20, 0.18, 0.46),
		"sky_mid": Color(0.42, 0.44, 0.68),
		"sky_horizon": Color(0.94, 0.74, 0.64),
		"ground_bottom": Color(0.14, 0.12, 0.28),
		"ground_horizon": Color(0.68, 0.58, 0.74),
		"sun_halo": Color(1.00, 0.86, 0.68),
		"cloud_wisp": Color(0.98, 0.90, 0.88),
		"sun_color": Color(1.00, 0.86, 0.72),
		"sky_fill": Color(0.54, 0.46, 0.86),
		"fog_color": Color(0.76, 0.64, 0.74),
		"ocean_shallow": Color(0.44, 0.64, 0.76),
		"ocean_deep": Color(0.14, 0.22, 0.44),
		"ocean_foam": Color(0.94, 0.92, 0.98),
		"terrain_tint_a": Color(1.12, 0.82, 1.04),
		"terrain_tint_b": Color(1.14, 0.92, 0.86),
		"foliage_deep": Color(0.26, 0.10, 0.28),
		"foliage_mid": Color(0.56, 0.22, 0.48),
		"foliage_top": Color(0.84, 0.48, 0.68),
		"foliage_rim": Color(1.00, 0.82, 0.84),
		"pools": {
			"forest": ["exo_purpur_savanne", "exo_amethyst_sporen_wald", "exo_riesenpilz_dschungel"],
			"highland": ["exo_doppelstern_schatten_canyon", "exo_kristall_saeulen_wueste", "exo_asche_diamant_steppe"],
			"lowland": ["exo_purpur_savanne", "exo_asche_diamant_steppe", "exo_gold_sporen_moor"],
			"coast": ["exo_korallen_kontinent", "exo_sternenlicht_paradies_insel", "exo_indigo_ozean_archipel"],
		},
	},
	{
		"theme_id": "IndigoOceanArchipelago",
		"theme_label_de": "INDIGO-ARCHIPEL-WELT",
		"theme_label_en": "Indigo Ocean Archipelago",
		"sky_top": Color(0.08, 0.18, 0.54),
		"sky_mid": Color(0.24, 0.48, 0.82),
		"sky_horizon": Color(0.76, 0.92, 0.96),
		"ground_bottom": Color(0.04, 0.12, 0.36),
		"ground_horizon": Color(0.42, 0.76, 0.88),
		"sun_halo": Color(0.96, 0.94, 0.84),
		"cloud_wisp": Color(0.94, 0.98, 1.00),
		"sun_color": Color(0.96, 0.94, 0.88),
		"sky_fill": Color(0.32, 0.62, 0.96),
		"fog_color": Color(0.56, 0.78, 0.92),
		"ocean_shallow": Color(0.10, 0.68, 0.86),
		"ocean_deep": Color(0.04, 0.12, 0.48),
		"ocean_foam": Color(0.88, 0.98, 1.00),
		"terrain_tint_a": Color(0.86, 0.98, 1.12),
		"terrain_tint_b": Color(0.94, 1.08, 1.04),
		"foliage_deep": Color(0.06, 0.22, 0.38),
		"foliage_mid": Color(0.14, 0.48, 0.62),
		"foliage_top": Color(0.38, 0.78, 0.84),
		"foliage_rim": Color(0.82, 0.98, 1.00),
		"pools": {
			"forest": ["exo_sternenlicht_paradies_insel", "exo_leuchtmoos_urwald", "exo_riesenpilz_dschungel"],
			"highland": ["exo_gletscher_kristall_fjord", "exo_kristall_saeulen_wueste", "exo_plasma_geysir_plateau"],
			"lowland": ["exo_indigo_ozean_archipel", "exo_korallen_kontinent", "exo_biolumineszente_nacht_lagune"],
			"coast": ["exo_indigo_ozean_archipel", "exo_korallen_kontinent", "exo_sternenlicht_paradies_insel"],
		},
	},
	{
		"theme_id": "GoldenSporeMoor",
		"theme_label_de": "GOLD-SPOREN-WELT",
		"theme_label_en": "Golden Spore Moor",
		"sky_top": Color(0.14, 0.32, 0.36),
		"sky_mid": Color(0.46, 0.60, 0.44),
		"sky_horizon": Color(0.96, 0.84, 0.54),
		"ground_bottom": Color(0.12, 0.22, 0.18),
		"ground_horizon": Color(0.68, 0.72, 0.48),
		"sun_halo": Color(1.00, 0.90, 0.58),
		"cloud_wisp": Color(1.00, 0.95, 0.82),
		"sun_color": Color(1.00, 0.90, 0.64),
		"sky_fill": Color(0.44, 0.72, 0.62),
		"fog_color": Color(0.78, 0.76, 0.56),
		"ocean_shallow": Color(0.18, 0.72, 0.52),
		"ocean_deep": Color(0.06, 0.28, 0.24),
		"ocean_foam": Color(0.92, 0.98, 0.78),
		"terrain_tint_a": Color(1.10, 1.04, 0.78),
		"terrain_tint_b": Color(0.92, 1.10, 0.86),
		"foliage_deep": Color(0.24, 0.26, 0.08),
		"foliage_mid": Color(0.58, 0.54, 0.16),
		"foliage_top": Color(0.88, 0.80, 0.32),
		"foliage_rim": Color(1.00, 0.96, 0.64),
		"pools": {
			"forest": ["exo_riesenpilz_dschungel", "exo_leuchtmoos_urwald", "exo_gold_sporen_moor"],
			"highland": ["exo_plasma_geysir_plateau", "exo_smaragd_saeure_see", "exo_doppelstern_schatten_canyon"],
			"lowland": ["exo_gold_sporen_moor", "exo_smaragd_saeure_see", "exo_riesenpilz_dschungel"],
			"coast": ["exo_smaragd_saeure_see", "exo_biolumineszente_nacht_lagune", "exo_sternenlicht_paradies_insel"],
		},
	},
	{
		"theme_id": "BioluminescentTwilightWorld",
		"theme_label_de": "BIOLUMINESZENZ-WELT",
		"theme_label_en": "Bioluminescent Twilight World",
		"sky_top": Color(0.07, 0.10, 0.34),
		"sky_mid": Color(0.26, 0.20, 0.54),
		"sky_horizon": Color(0.76, 0.48, 0.78),
		"ground_bottom": Color(0.04, 0.08, 0.24),
		"ground_horizon": Color(0.36, 0.44, 0.72),
		"sun_halo": Color(0.92, 0.72, 1.00),
		"cloud_wisp": Color(0.86, 0.78, 0.98),
		"sun_color": Color(0.88, 0.82, 1.00),
		"sky_fill": Color(0.30, 0.66, 0.92),
		"fog_color": Color(0.46, 0.44, 0.74),
		"ocean_shallow": Color(0.14, 0.64, 0.84),
		"ocean_deep": Color(0.05, 0.10, 0.38),
		"ocean_foam": Color(0.72, 0.96, 1.00),
		"terrain_tint_a": Color(0.84, 0.88, 1.16),
		"terrain_tint_b": Color(0.96, 0.84, 1.14),
		"foliage_deep": Color(0.08, 0.14, 0.34),
		"foliage_mid": Color(0.18, 0.42, 0.64),
		"foliage_top": Color(0.44, 0.76, 0.92),
		"foliage_rim": Color(0.78, 0.96, 1.00),
		"pools": {
			"forest": ["exo_amethyst_sporen_wald", "exo_riesenpilz_dschungel", "exo_leuchtmoos_urwald"],
			"highland": ["exo_obsidian_spiegel_ebene", "exo_kristall_saeulen_wueste", "exo_plasma_geysir_plateau"],
			"lowland": ["exo_biolumineszente_nacht_lagune", "exo_amethyst_sporen_wald", "exo_obsidian_spiegel_ebene"],
			"coast": ["exo_biolumineszente_nacht_lagune", "exo_indigo_ozean_archipel", "exo_sternenlicht_paradies_insel"],
		},
	},
	# --- 4 NEW EARTH-LIKE EXOTIC PARADISE WORLDS (Erdähnlich mit exotischer Flora & sonderbarer Tierwelt!) ---
	{
		"theme_id": "EmeraldSakuraEden",
		"theme_label_de": "SMARAGD-BLÜTENWELT",
		"theme_label_en": "Emerald Sakura Eden",
		"sky_top": Color(0.18, 0.44, 0.84),
		"sky_mid": Color(0.42, 0.72, 0.94),
		"sky_horizon": Color(0.96, 0.84, 0.88),
		"ground_bottom": Color(0.14, 0.36, 0.46),
		"ground_horizon": Color(0.70, 0.88, 0.84),
		"sun_halo": Color(1.00, 0.95, 0.82),
		"cloud_wisp": Color(1.00, 0.95, 0.96),
		"sun_color": Color(1.00, 0.96, 0.88),
		"sky_fill": Color(0.56, 0.82, 0.96),
		"fog_color": Color(0.76, 0.88, 0.92),
		"ocean_shallow": Color(0.14, 0.78, 0.74),
		"ocean_deep": Color(0.05, 0.30, 0.48),
		"ocean_foam": Color(0.96, 1.00, 0.98),
		"terrain_tint_a": Color(0.94, 1.14, 0.92),
		"terrain_tint_b": Color(1.12, 1.02, 0.88),
		"foliage_deep": Color(0.10, 0.42, 0.34),
		"foliage_mid": Color(0.24, 0.72, 0.56),
		"foliage_top": Color(0.96, 0.64, 0.78),
		"foliage_rim": Color(1.00, 0.88, 0.92),
		"wildlife_tint": Color(0.88, 1.24, 1.16),
		"wildlife_emit": 0.24,
		"future_resources": [
			{"key": "chronoAmber", "de": "Chrono-Bernstein (Biogenetik & Langlebigkeit)"},
			{"key": "neodymium", "de": "Neodym-Seltenerde (Fusions-Magnete)"},
		],
		"pools": {
			"forest": ["exo_sternenlicht_paradies_insel", "exo_leuchtmoos_urwald", "exo_amethyst_sporen_wald"],
			"highland": ["exo_kristall_saeulen_wueste", "exo_plasma_geysir_plateau"],
			"lowland": ["exo_sternenlicht_paradies_insel", "exo_leuchtmoos_urwald"],
			"coast": ["exo_sternenlicht_paradies_insel", "exo_smaragd_saeure_see"],
		},
	},
	{
		"theme_id": "FloatingLotusArchipelago",
		"theme_label_de": "KORALLEN-GARTENWELT",
		"theme_label_en": "Azure Coral Garden",
		"sky_top": Color(0.12, 0.48, 0.78),
		"sky_mid": Color(0.32, 0.78, 0.88),
		"sky_horizon": Color(0.92, 0.96, 0.84),
		"ground_bottom": Color(0.10, 0.42, 0.54),
		"ground_horizon": Color(0.62, 0.92, 0.88),
		"sun_halo": Color(1.00, 0.96, 0.78),
		"cloud_wisp": Color(0.98, 0.99, 0.95),
		"sun_color": Color(1.00, 0.95, 0.84),
		"sky_fill": Color(0.46, 0.86, 0.92),
		"fog_color": Color(0.70, 0.90, 0.90),
		"ocean_shallow": Color(0.10, 0.86, 0.78),
		"ocean_deep": Color(0.04, 0.34, 0.56),
		"ocean_foam": Color(0.96, 1.00, 0.98),
		"terrain_tint_a": Color(0.96, 1.12, 0.96),
		"terrain_tint_b": Color(1.08, 1.06, 0.86),
		"foliage_deep": Color(0.12, 0.44, 0.42),
		"foliage_mid": Color(0.92, 0.56, 0.38),
		"foliage_top": Color(1.00, 0.82, 0.48),
		"foliage_rim": Color(1.00, 0.96, 0.78),
		"wildlife_tint": Color(0.74, 1.18, 1.32),
		"wildlife_emit": 0.28,
		"future_resources": [
			{"key": "biolumResin", "de": "Bio-Lumineszenz-Harz (Öko-Architektur)"},
			{"key": "plasmaThulium", "de": "Plasma-Thulium (Saubere Fusionsenergie)"},
		],
		"pools": {
			"forest": ["exo_sternenlicht_paradies_insel", "exo_gold_sporen_moor", "exo_leuchtmoos_urwald"],
			"highland": ["exo_plasma_geysir_plateau", "exo_kristall_saeulen_wueste"],
			"lowland": ["exo_sternenlicht_paradies_insel", "exo_smaragd_saeure_see"],
			"coast": ["exo_indigo_ozean_archipel", "exo_sternenlicht_paradies_insel"],
		},
	},
	{
		"theme_id": "GoldenAmberSavanna",
		"theme_label_de": "BERNSTEIN-SAVANNE",
		"theme_label_en": "Golden Amber Savanna",
		"sky_top": Color(0.24, 0.46, 0.78),
		"sky_mid": Color(0.62, 0.74, 0.88),
		"sky_horizon": Color(1.00, 0.84, 0.62),
		"ground_bottom": Color(0.32, 0.24, 0.16),
		"ground_horizon": Color(0.92, 0.78, 0.56),
		"sun_halo": Color(1.00, 0.90, 0.64),
		"cloud_wisp": Color(1.00, 0.94, 0.84),
		"sun_color": Color(1.00, 0.92, 0.76),
		"sky_fill": Color(0.64, 0.78, 0.92),
		"fog_color": Color(0.88, 0.80, 0.68),
		"ocean_shallow": Color(0.22, 0.70, 0.64),
		"ocean_deep": Color(0.08, 0.28, 0.42),
		"ocean_foam": Color(0.98, 0.96, 0.88),
		"terrain_tint_a": Color(1.16, 1.04, 0.76),
		"terrain_tint_b": Color(1.06, 0.94, 0.72),
		"foliage_deep": Color(0.42, 0.22, 0.12),
		"foliage_mid": Color(0.78, 0.42, 0.18),
		"foliage_top": Color(1.00, 0.74, 0.30),
		"foliage_rim": Color(1.00, 0.92, 0.64),
		"wildlife_tint": Color(1.26, 0.96, 0.70),
		"wildlife_emit": 0.20,
		"future_resources": [
			{"key": "starIridium", "de": "Sternen-Iridium (Raumschiff-Legierungen)"},
			{"key": "gravitonOre", "de": "Graviton-Erz (Antigravitations-Antriebe)"},
		],
		"pools": {
			"forest": ["exo_gold_sporen_moor", "exo_riesenpilz_dschungel"],
			"highland": ["exo_doppelstern_schatten_canyon", "exo_plasma_geysir_plateau"],
			"lowland": ["exo_gold_sporen_moor", "exo_doppelstern_schatten_canyon"],
			"coast": ["exo_sternenlicht_paradies_insel", "exo_smaragd_saeure_see"],
		},
	},
	{
		"theme_id": "MistJadeHighlands",
		"theme_label_de": "JADE-NEBELHOCHLAND",
		"theme_label_en": "Mist Jade Highlands",
		"sky_top": Color(0.14, 0.36, 0.56),
		"sky_mid": Color(0.36, 0.66, 0.74),
		"sky_horizon": Color(0.84, 0.94, 0.88),
		"ground_bottom": Color(0.10, 0.28, 0.32),
		"ground_horizon": Color(0.64, 0.86, 0.80),
		"sun_halo": Color(0.94, 0.98, 0.88),
		"cloud_wisp": Color(0.94, 0.98, 0.96),
		"sun_color": Color(0.96, 0.98, 0.90),
		"sky_fill": Color(0.46, 0.80, 0.82),
		"fog_color": Color(0.72, 0.88, 0.84),
		"ocean_shallow": Color(0.16, 0.74, 0.66),
		"ocean_deep": Color(0.06, 0.26, 0.34),
		"ocean_foam": Color(0.94, 1.00, 0.96),
		"terrain_tint_a": Color(0.86, 1.16, 0.98),
		"terrain_tint_b": Color(0.92, 1.08, 1.06),
		"foliage_deep": Color(0.08, 0.34, 0.30),
		"foliage_mid": Color(0.18, 0.64, 0.52),
		"foliage_top": Color(0.56, 0.92, 0.76),
		"foliage_rim": Color(0.86, 1.00, 0.92),
		"wildlife_tint": Color(0.82, 1.12, 1.32),
		"wildlife_emit": 0.26,
		"future_resources": [
			{"key": "quantumQuartz", "de": "Quanten-Quarz (Photonik & KI-Kerne)"},
			{"key": "aetherium", "de": "Aetherium-Kristall (Überlicht-Spulen)"},
		],
		"pools": {
			"forest": ["exo_leuchtmoos_urwald", "exo_sternenlicht_paradies_insel"],
			"highland": ["exo_kristall_saeulen_wueste", "exo_obsidian_spiegel_ebene"],
			"lowland": ["exo_leuchtmoos_urwald", "exo_smaragd_saeure_see"],
			"coast": ["exo_smaragd_saeure_see", "exo_biolumineszente_nacht_lagune"],
		},
	},
	# --- 2 NEW RARE SCI-FI / EXOTIC WORLDS ---
	{
		"theme_id": "ObsidianAetherWorld",
		"theme_label_de": "ÄTHER-OBSIDIANWELT",
		"theme_label_en": "Obsidian Aether World",
		"sky_top": Color(0.09, 0.07, 0.26),
		"sky_mid": Color(0.30, 0.16, 0.46),
		"sky_horizon": Color(0.86, 0.48, 0.64),
		"ground_bottom": Color(0.06, 0.05, 0.16),
		"ground_horizon": Color(0.44, 0.28, 0.52),
		"sun_halo": Color(1.00, 0.74, 0.86),
		"cloud_wisp": Color(0.94, 0.74, 0.86),
		"sun_color": Color(0.98, 0.82, 0.90),
		"sky_fill": Color(0.34, 0.58, 0.92),
		"fog_color": Color(0.48, 0.34, 0.62),
		"ocean_shallow": Color(0.18, 0.72, 0.88),
		"ocean_deep": Color(0.06, 0.10, 0.32),
		"ocean_foam": Color(0.80, 0.98, 1.00),
		"terrain_tint_a": Color(0.84, 0.78, 1.16),
		"terrain_tint_b": Color(1.08, 0.80, 1.04),
		"foliage_deep": Color(0.14, 0.08, 0.32),
		"foliage_mid": Color(0.24, 0.52, 0.78),
		"foliage_top": Color(0.56, 0.90, 1.00),
		"foliage_rim": Color(0.92, 0.98, 1.00),
		"wildlife_tint": Color(1.18, 0.82, 1.38),
		"wildlife_emit": 0.34,
		"future_resources": [
			{"key": "aetherium", "de": "Aetherium-Kristall (Quanten-Antrieb)"},
			{"key": "psiAmethyst", "de": "Psi-Amethyst (Neuronale Tiefraum-Sensorik)"},
		],
		"pools": {
			"forest": ["exo_amethyst_sporen_wald", "exo_riesenpilz_dschungel"],
			"highland": ["exo_obsidian_spiegel_ebene", "exo_kristall_saeulen_wueste"],
			"lowland": ["exo_obsidian_spiegel_ebene", "exo_biolumineszente_nacht_lagune"],
			"coast": ["exo_biolumineszente_nacht_lagune", "exo_indigo_ozean_archipel"],
		},
	},
	{
		"theme_id": "SolarQuartzDesert",
		"theme_label_de": "QUARZ-OASENWELT",
		"theme_label_en": "Solar Quartz Oasis",
		"sky_top": Color(0.28, 0.38, 0.76),
		"sky_mid": Color(0.68, 0.62, 0.82),
		"sky_horizon": Color(1.00, 0.80, 0.68),
		"ground_bottom": Color(0.36, 0.22, 0.20),
		"ground_horizon": Color(0.96, 0.76, 0.66),
		"sun_halo": Color(1.00, 0.92, 0.74),
		"cloud_wisp": Color(1.00, 0.92, 0.86),
		"sun_color": Color(1.00, 0.90, 0.78),
		"sky_fill": Color(0.56, 0.74, 0.92),
		"fog_color": Color(0.90, 0.76, 0.72),
		"ocean_shallow": Color(0.16, 0.82, 0.74),
		"ocean_deep": Color(0.06, 0.32, 0.48),
		"ocean_foam": Color(0.98, 0.98, 0.92),
		"terrain_tint_a": Color(1.18, 0.96, 0.84),
		"terrain_tint_b": Color(0.96, 1.10, 1.00),
		"foliage_deep": Color(0.12, 0.38, 0.34),
		"foliage_mid": Color(0.28, 0.74, 0.62),
		"foliage_top": Color(0.74, 0.96, 0.82),
		"foliage_rim": Color(0.96, 1.00, 0.92),
		"wildlife_tint": Color(1.28, 1.04, 0.82),
		"wildlife_emit": 0.22,
		"future_resources": [
			{"key": "quantumQuartz", "de": "Quanten-Quarz (Photonik-Prozessoren)"},
			{"key": "neodymium", "de": "Neodym-Seltenerde (Hochleistungs-Magnete)"},
		],
		"pools": {
			"forest": ["exo_sternenlicht_paradies_insel", "exo_leuchtmoos_urwald"],
			"highland": ["exo_kristall_saeulen_wueste", "exo_doppelstern_schatten_canyon"],
			"lowland": ["exo_kristall_saeulen_wueste", "exo_sternenlicht_paradies_insel"],
			"coast": ["exo_sternenlicht_paradies_insel", "exo_smaragd_saeure_see"],
		},
	},
	# --- 6 NEW "WELTEN VON OBEN" AERIAL MASTERPIECE ARCHETYPES (Inspired by Andreas's 10 Aerial Photos!) ---
	{
		"theme_id": "CoralAtollKarstWorld",
		"theme_label_de": "KORALLEN-ATOLL-WELT",
		"theme_label_en": "Coral Atoll & Karst Lagoon",
		"sky_top": Color(0.10, 0.44, 0.86),
		"sky_mid": Color(0.28, 0.74, 0.94),
		"sky_horizon": Color(0.86, 0.96, 0.98),
		"ground_bottom": Color(0.03, 0.16, 0.42),
		"ground_horizon": Color(0.32, 0.84, 0.88),
		"sun_halo": Color(1.00, 0.98, 0.86),
		"cloud_wisp": Color(0.98, 0.99, 1.00),
		"sun_color": Color(1.00, 0.97, 0.90),
		"sky_fill": Color(0.34, 0.82, 0.94),
		"fog_color": Color(0.68, 0.90, 0.94),
		"ocean_shallow": Color(0.08, 0.88, 0.82),
		"ocean_deep": Color(0.03, 0.16, 0.42),
		"ocean_foam": Color(0.98, 1.00, 1.00),
		"terrain_tint_a": Color(1.06, 1.08, 0.94),
		"terrain_tint_b": Color(0.88, 1.04, 0.92),
		"foliage_deep": Color(0.06, 0.28, 0.16),
		"foliage_mid": Color(0.18, 0.56, 0.28),
		"foliage_top": Color(0.52, 0.82, 0.40),
		"foliage_rim": Color(0.92, 1.00, 0.76),
		"wildlife_tint": Color(0.78, 1.24, 1.22),
		"wildlife_emit": 0.18,
		"future_resources": [
			{"key": "biolumResin", "de": "Korallen-Biolumineszenz-Harz (Öko-Architektur)"},
			{"key": "starIridium", "de": "Atoll-Iridium (Tiefsee-Legierungen)"},
		],
		"pools": {
			"forest": ["exo_sternenlicht_paradies_insel", "exo_leuchtmoos_urwald"],
			"highland": ["exo_kristall_saeulen_wueste", "exo_gletscher_kristall_fjord"],
			"lowland": ["exo_korallen_kontinent", "exo_sternenlicht_paradies_insel"],
			"coast": ["exo_korallen_kontinent", "exo_indigo_ozean_archipel", "exo_sternenlicht_paradies_insel"],
		},
	},
	{
		"theme_id": "EmeraldMangroveDelta",
		"theme_label_de": "SMARAGD-DELTA-WELT",
		"theme_label_en": "Emerald Mangrove Delta",
		"sky_top": Color(0.14, 0.48, 0.76),
		"sky_mid": Color(0.38, 0.76, 0.84),
		"sky_horizon": Color(0.92, 0.98, 0.90),
		"ground_bottom": Color(0.06, 0.26, 0.24),
		"ground_horizon": Color(0.46, 0.82, 0.70),
		"sun_halo": Color(1.00, 0.96, 0.78),
		"cloud_wisp": Color(0.96, 1.00, 0.94),
		"sun_color": Color(1.00, 0.96, 0.84),
		"sky_fill": Color(0.42, 0.84, 0.76),
		"fog_color": Color(0.70, 0.90, 0.82),
		"ocean_shallow": Color(0.12, 0.64, 0.58),
		"ocean_deep": Color(0.05, 0.26, 0.34),
		"ocean_foam": Color(0.96, 0.98, 0.92),
		"terrain_tint_a": Color(0.86, 1.18, 0.84),
		"terrain_tint_b": Color(1.14, 1.04, 0.82),
		"foliage_deep": Color(0.05, 0.26, 0.10),
		"foliage_mid": Color(0.16, 0.56, 0.18),
		"foliage_top": Color(0.46, 0.84, 0.28),
		"foliage_rim": Color(0.88, 1.00, 0.58),
		"wildlife_tint": Color(0.86, 1.28, 0.92),
		"wildlife_emit": 0.16,
		"future_resources": [
			{"key": "xenoMycelium", "de": "Mangroven-Symbiose-Myzel (Biogenetik)"},
			{"key": "chronoAmber", "de": "Delta-Bernstein (Regenerations-Medizin)"},
		],
		"pools": {
			"forest": ["exo_leuchtmoos_urwald", "exo_riesenpilz_dschungel"],
			"highland": ["exo_leuchtmoos_urwald", "exo_plasma_geysir_plateau"],
			"lowland": ["exo_leuchtmoos_urwald", "exo_smaragd_saeure_see"],
			"coast": ["exo_smaragd_saeure_see", "exo_sternenlicht_paradies_insel"],
		},
	},
	{
		"theme_id": "TerracottaCanyonWorld",
		"theme_label_de": "TERRAKOTTA-CANYON-WELT",
		"theme_label_en": "Terracotta River Canyon",
		"sky_top": Color(0.24, 0.44, 0.78),
		"sky_mid": Color(0.68, 0.68, 0.82),
		"sky_horizon": Color(1.00, 0.82, 0.64),
		"ground_bottom": Color(0.36, 0.16, 0.10),
		"ground_horizon": Color(0.92, 0.64, 0.44),
		"sun_halo": Color(1.00, 0.88, 0.60),
		"cloud_wisp": Color(1.00, 0.92, 0.82),
		"sun_color": Color(1.00, 0.88, 0.70),
		"sky_fill": Color(0.54, 0.68, 0.88),
		"fog_color": Color(0.86, 0.68, 0.56),
		"ocean_shallow": Color(0.14, 0.44, 0.48),
		"ocean_deep": Color(0.06, 0.20, 0.28),
		"ocean_foam": Color(0.95, 0.91, 0.84),
		"terrain_tint_a": Color(0.96, 0.72, 0.54),
		"terrain_tint_b": Color(0.86, 0.62, 0.46),
		"foliage_deep": Color(0.26, 0.24, 0.12),
		"foliage_mid": Color(0.52, 0.44, 0.20),
		"foliage_top": Color(0.84, 0.66, 0.30),
		"foliage_rim": Color(1.00, 0.88, 0.56),
		"wildlife_tint": Color(1.28, 0.92, 0.68),
		"wildlife_emit": 0.14,
		"future_resources": [
			{"key": "gravitonOre", "de": "Canyon-Graviton-Erz (Antigravitations-Antriebe)"},
			{"key": "neodymium", "de": "Terrakotta-Neodym (Fusions-Magnete)"},
		],
		"pools": {
			"forest": ["exo_doppelstern_schatten_canyon", "exo_gold_sporen_moor"],
			"highland": ["exo_doppelstern_schatten_canyon", "exo_asche_diamant_steppe"],
			"lowland": ["exo_doppelstern_schatten_canyon", "exo_kristall_saeulen_wueste"],
			"coast": ["exo_doppelstern_schatten_canyon", "exo_indigo_ozean_archipel"],
		},
	},
	{
		"theme_id": "IrisMirrorTerraces",
		"theme_label_de": "BLÜTENTERRASSEN-WELT",
		"theme_label_en": "Iris Mirror Terraces",
		"sky_top": Color(0.22, 0.34, 0.76),
		"sky_mid": Color(0.56, 0.58, 0.88),
		"sky_horizon": Color(0.98, 0.82, 0.92),
		"ground_bottom": Color(0.26, 0.12, 0.34),
		"ground_horizon": Color(0.86, 0.68, 0.88),
		"sun_halo": Color(1.00, 0.92, 0.86),
		"cloud_wisp": Color(1.00, 0.94, 0.98),
		"sun_color": Color(1.00, 0.92, 0.90),
		"sky_fill": Color(0.68, 0.66, 0.96),
		"fog_color": Color(0.84, 0.76, 0.90),
		"ocean_shallow": Color(0.36, 0.66, 0.94),
		"ocean_deep": Color(0.14, 0.28, 0.58),
		"ocean_foam": Color(0.98, 0.94, 1.00),
		"terrain_tint_a": Color(1.18, 0.78, 1.06),
		"terrain_tint_b": Color(0.92, 1.16, 0.86),
		"foliage_deep": Color(0.34, 0.08, 0.30),
		"foliage_mid": Color(0.76, 0.20, 0.54),
		"foliage_top": Color(0.96, 0.58, 0.78),
		"foliage_rim": Color(1.00, 0.88, 0.96),
		"wildlife_tint": Color(1.24, 0.86, 1.28),
		"wildlife_emit": 0.24,
		"future_resources": [
			{"key": "psiAmethyst", "de": "Iris-Psi-Amethyst (Quanten-Sensorik)"},
			{"key": "quantumQuartz", "de": "Spiegel-Quantenquarz (Photonik-Kerne)"},
		],
		"pools": {
			"forest": ["exo_purpur_savanne", "exo_amethyst_sporen_wald"],
			"highland": ["exo_amethyst_sporen_wald", "exo_kristall_saeulen_wueste"],
			"lowland": ["exo_purpur_savanne", "exo_sternenlicht_paradies_insel"],
			"coast": ["exo_sternenlicht_paradies_insel", "exo_biolumineszente_nacht_lagune"],
		},
	},
	{
		"theme_id": "EternalIndianSummer",
		"theme_label_de": "INDIAN-SUMMER-WELT",
		"theme_label_en": "Eternal Indian Summer",
		"sky_top": Color(0.24, 0.36, 0.62),
		"sky_mid": Color(0.60, 0.58, 0.70),
		"sky_horizon": Color(1.00, 0.80, 0.56),
		"ground_bottom": Color(0.28, 0.14, 0.10),
		"ground_horizon": Color(0.88, 0.64, 0.44),
		"sun_halo": Color(1.00, 0.86, 0.54),
		"cloud_wisp": Color(1.00, 0.90, 0.78),
		"sun_color": Color(1.00, 0.88, 0.68),
		"sky_fill": Color(0.58, 0.66, 0.82),
		"fog_color": Color(0.82, 0.74, 0.66),
		"ocean_shallow": Color(0.38, 0.54, 0.68),
		"ocean_deep": Color(0.14, 0.24, 0.38),
		"ocean_foam": Color(0.96, 0.94, 0.90),
		"terrain_tint_a": Color(1.18, 0.94, 0.70),
		"terrain_tint_b": Color(1.20, 0.84, 0.64),
		"foliage_deep": Color(0.36, 0.06, 0.05),
		"foliage_mid": Color(0.84, 0.20, 0.08),
		"foliage_top": Color(1.00, 0.58, 0.14),
		"foliage_rim": Color(1.00, 0.84, 0.38),
		"wildlife_tint": Color(1.26, 0.96, 0.72),
		"wildlife_emit": 0.15,
		"future_resources": [
			{"key": "chronoAmber", "de": "Karmin-Bernstein (Biogenetik & Langlebigkeit)"},
			{"key": "aetherium", "de": "Herbst-Aetherium (Überlicht-Spulen)"},
		],
		"pools": {
			"forest": ["exo_gold_sporen_moor", "exo_purpur_savanne"],
			"highland": ["exo_doppelstern_schatten_canyon", "exo_gold_sporen_moor"],
			"lowland": ["exo_gold_sporen_moor", "exo_sternenlicht_paradies_insel"],
			"coast": ["exo_sternenlicht_paradies_insel", "exo_indigo_ozean_archipel"],
		},
	},
	{
		"theme_id": "AlpineGoldenLakes",
		"theme_label_de": "ALPEN-SEENPLATTE-WELT",
		"theme_label_en": "Alpine Golden Lakes",
		"sky_top": Color(0.12, 0.42, 0.84),
		"sky_mid": Color(0.38, 0.70, 0.94),
		"sky_horizon": Color(0.90, 0.95, 0.96),
		"ground_bottom": Color(0.10, 0.28, 0.44),
		"ground_horizon": Color(0.68, 0.86, 0.90),
		"sun_halo": Color(1.00, 0.96, 0.80),
		"cloud_wisp": Color(0.99, 0.99, 1.00),
		"sun_color": Color(1.00, 0.96, 0.86),
		"sky_fill": Color(0.48, 0.78, 0.96),
		"fog_color": Color(0.74, 0.88, 0.94),
		"ocean_shallow": Color(0.18, 0.62, 0.86),
		"ocean_deep": Color(0.08, 0.28, 0.56),
		"ocean_foam": Color(0.98, 1.00, 1.00),
		"terrain_tint_a": Color(0.98, 1.14, 0.86),
		"terrain_tint_b": Color(1.18, 1.06, 0.72),
		"foliage_deep": Color(0.08, 0.28, 0.14),
		"foliage_mid": Color(0.22, 0.54, 0.22),
		"foliage_top": Color(0.56, 0.80, 0.32),
		"foliage_rim": Color(0.96, 0.96, 0.64),
		"wildlife_tint": Color(1.08, 1.12, 0.94),
		"wildlife_emit": 0.12,
		"future_resources": [
			{"key": "plasmaThulium", "de": "Alpen-Plasma-Thulium (Fusionsenergie)"},
			{"key": "starIridium", "de": "Gletscher-Iridium (Raumschiff-Legierungen)"},
		],
		"pools": {
			"forest": ["exo_leuchtmoos_urwald", "exo_sternenlicht_paradies_insel"],
			"highland": ["exo_gletscher_kristall_fjord", "exo_kristall_saeulen_wueste"],
			"lowland": ["exo_sternenlicht_paradies_insel", "exo_gold_sporen_moor"],
			"coast": ["exo_gletscher_kristall_fjord", "exo_sternenlicht_paradies_insel"],
		},
	},
]


static func _fnv1a_32(text: String) -> int:
	var h: int = 2166136261
	var s := text.strip_edges().to_lower()
	for i in range(s.length()):
		h = int(((h ^ s.unicode_at(i)) * 16777619) & 0x7FFFFFFF)
	return h


static func _shift_color(c: Color, hue_delta: float, sat_mul: float = 1.0) -> Color:
	var out := Color.from_hsv(fposmod(c.h + hue_delta, 1.0), clampf(c.s * sat_mul, 0.0, 1.0), c.v, c.a)
	return out


static func build_profile(body_id: String, display_name: String = "") -> Dictionary:
	var norm_id := body_id.strip_edges().to_lower()
	if norm_id.is_empty():
		norm_id = "kepler-442b"

	# Curated iconic defaults for flagship showcase worlds + deterministic FNV-1a for every other world in the galaxy!
	var h1 := _fnv1a_32(norm_id)
	var h2 := _fnv1a_32(norm_id + ":palette")
	var theme_idx := h1 % THEMES.size()
	if norm_id == "kepler" or norm_id == "kepler-442b":
		theme_idx = 12 # CoralAtollKarstWorld — iconic aerial Coral Atoll & Karst Lagoon showcase!
	elif norm_id == "azuria-atoll":
		theme_idx = 12 # CoralAtollKarstWorld
	elif norm_id == "smaragd-delta":
		theme_idx = 13 # EmeraldMangroveDelta
	elif norm_id == "rubin-canyon":
		theme_idx = 14 # TerracottaCanyonWorld
	elif norm_id == "iris-terraces":
		theme_idx = 15 # IrisMirrorTerraces
	elif norm_id == "karmin-herbst":
		theme_idx = 16 # EternalIndianSummer
	elif norm_id == "alpen-seen":
		theme_idx = 17 # AlpineGoldenLakes
	elif norm_id == "antares-1" or norm_id.begins_with("antares"):
		theme_idx = 0 # CrystalSpireWorld — iconic faceted crystal world!
	elif norm_id == "vega-2" or norm_id.begins_with("vega"):
		theme_idx = 3 # IndigoOceanArchipelago
	elif norm_id == "sirius-3" or norm_id.begins_with("sirius"):
		theme_idx = 5 # BioluminescentTwilightWorld
	elif norm_id == "centauri-4" or norm_id.begins_with("centauri"):
		theme_idx = 2 # PurpleSavannaWorld
	elif norm_id == "orion-2" or norm_id.begins_with("orion"):
		theme_idx = 4 # GoldenSporeMoor

	var base: Dictionary = THEMES[theme_idx]
	# Subtle per-planet hue offset (-0.04..+0.04) so even worlds sharing a theme have their own unique color key!
	var hue_shift := ((float(h2 % 1000) / 1000.0) - 0.5) * 0.075
	var resolved_name := display_name.strip_edges()
	if resolved_name.is_empty():
		resolved_name = "Kepler-442b" if (norm_id == "kepler" or norm_id == "kepler-442b") else norm_id.replace("-", " ").capitalize()

	return {
		"body_id": norm_id,
		"display_name": resolved_name,
		"seed": h1,
		"theme_id": str(base["theme_id"]),
		"theme_label_de": str(base["theme_label_de"]),
		"theme_label_en": str(base["theme_label_en"]),
		"sky_top": _shift_color(base["sky_top"], hue_shift),
		"sky_mid": _shift_color(base["sky_mid"], hue_shift),
		"sky_horizon": _shift_color(base["sky_horizon"], hue_shift * 0.7),
		"ground_bottom": _shift_color(base["ground_bottom"], hue_shift),
		"ground_horizon": _shift_color(base["ground_horizon"], hue_shift * 0.7),
		"sun_halo": base["sun_halo"],
		"cloud_wisp": base["cloud_wisp"],
		"sun_color": base["sun_color"],
		"sky_fill": _shift_color(base["sky_fill"], hue_shift),
		"fog_color": _shift_color(base["fog_color"], hue_shift * 0.8),
		"ocean_shallow": _shift_color(base["ocean_shallow"], hue_shift),
		"ocean_deep": _shift_color(base["ocean_deep"], hue_shift),
		"ocean_foam": base["ocean_foam"],
		"terrain_tint_a": base["terrain_tint_a"],
		"terrain_tint_b": base["terrain_tint_b"],
		"foliage_deep": _shift_color(base["foliage_deep"], hue_shift),
		"foliage_mid": _shift_color(base["foliage_mid"], hue_shift),
		"foliage_top": _shift_color(base["foliage_top"], hue_shift),
		"foliage_rim": base["foliage_rim"],
		"wildlife_tint": base.get("wildlife_tint", _shift_color(Color(0.92, 1.14, 1.24), hue_shift * 2.0)),
		"wildlife_emit": float(base.get("wildlife_emit", 0.24)),
		"future_resources": base.get("future_resources", [
			{"key": "xenoMycelium", "de": "Xeno-Myzel (Symbiotisches Terraforming)"},
			{"key": "biolumResin", "de": "Bio-Lumineszenz-Harz (Zukunfts-Medizin)"},
		]),
		"pools": base["pools"],
	}


static func apply_to_loader(loader: RefCounted, profile: Dictionary) -> void:
	if loader == null or profile.is_empty():
		return
	var pools: Dictionary = profile.get("pools", {})
	var seed_val := int(profile.get("seed", 12900))
	var archetypes: Dictionary = loader.archetypes_by_id
	if archetypes.is_empty():
		return

	var ph_x := float(seed_val % 997) * 0.013
	var ph_z := float((seed_val / 7) % 991) * 0.017
	var theme_id := str(profile.get("theme_id", "GiantMushroomJungle"))
	var open_meadow_de := "Leuchtmoos-Weide"
	var open_meadow_en := "Luminous Meadow"
	match theme_id:
		"CrystalSpireWorld":
			open_meadow_de = "Kristall-Steppe"
			open_meadow_en = "Crystal Steppe"
		"PurpleSavannaWorld":
			open_meadow_de = "Purpur-Savanne"
			open_meadow_en = "Purple Savanna"
		"IndigoOceanArchipelago":
			open_meadow_de = "Indigo-Küstenwiese"
			open_meadow_en = "Indigo Coastal Meadow"
		"GoldenSporeMoor":
			open_meadow_de = "Goldsporen-Ebene"
			open_meadow_en = "Golden Spore Plain"
		"BioluminescentTwilightWorld":
			open_meadow_de = "Sternenlicht-Lichtung"
			open_meadow_en = "Starlight Clearing"
		"CoralAtollKarstWorld":
			open_meadow_de = "Korallen-Sandbank"
			open_meadow_en = "Coral Sandbar"
		"EmeraldMangroveDelta":
			open_meadow_de = "Smaragd-Flussaue"
			open_meadow_en = "Emerald Floodplain"
		"TerracottaCanyonWorld":
			open_meadow_de = "Sandstein-Plateau"
			open_meadow_en = "Sandstone Plateau"
		"IrisMirrorTerraces":
			open_meadow_de = "Spiegel-Blütenterrasse"
			open_meadow_en = "Mirror Blossom Terrace"
		"EternalIndianSummer":
			open_meadow_de = "Goldene Herbstlichtung"
			open_meadow_en = "Golden Autumn Clearing"
		"AlpineGoldenLakes":
			open_meadow_de = "Alpenvorland-Wiese"
			open_meadow_en = "Alpine Meadow"

	# 1. Calm, coherent Earth-generator layout philosophy:
	#    Wide sweeping contiguous alien pastures (~55% of lowland) framed by natural alien groves & dramatic highlands!
	for tile in loader.tiles:
		var biome := str(tile.get("biome", "ocean"))
		if biome == "ocean":
			continue
		var q := int(tile.get("q", 0))
		var r := int(tile.get("r", 0))
		var elev := str(tile.get("elevation", "l1Lowland"))
		var is_forest := bool(tile.get("is_forest", false))

		var category := "lowland"
		if elev == "l3Alpine" or elev == "l2Highland" or biome == "alpineMountain" or biome == "rockyMesa" or biome == "redCanyon" or biome == "volcanicCaldera" or biome == "snowGlacier":
			category = "highland"
		elif is_forest or biome.contains("Forest") or biome.contains("Jungle") or biome.contains("Grove") or biome.contains("Taiga"):
			category = "forest"
		elif biome == "coastalCove" or biome == "coralLagoon" or biome == "coralReefAtoll" or biome == "shellLagoon" or biome == "crystalPond" or biome == "mangroveDelta":
			category = "coast"

		# 60/30/10 Diorama Composition Rule (Art Director Gate):
		# Keep ~60% breathing open terrain/canyon floor, 30% macro-clustered groves/formations, 10% hero landmarks!
		var grove_wave := sin(float(q) * 0.34 + ph_x) * cos(float(r) * 0.31 - ph_z) \
			+ 0.45 * sin(float(q + r) * 0.22 + ph_x * 1.4)
		var is_open_pasture := (category == "lowland" and grove_wave < 0.56) \
			or (category == "forest" and grove_wave < 0.14) \
			or (category == "highland" and grove_wave < 0.48) \
			or (category == "coast" and grove_wave < 0.36)

		if is_open_pasture:
			tile["biome"] = "wildflowerMeadow"
			tile["archetype_id"] = ""
			tile["is_custom_archetype"] = false
			tile["is_forest"] = false
			tile["name_de"] = open_meadow_de
			tile["name_en"] = open_meadow_en
			tile["prop_rules"] = []
			continue

		var pool: Array = pools.get(category, pools.get("lowland", []))
		if pool.is_empty():
			continue

		var h := _fnv1a_32("%d:%d:%d:%s" % [seed_val, q, r, category])
		var chosen_id := str(pool[h % pool.size()])
		if not archetypes.has(chosen_id):
			continue
		var arch_def: Dictionary = archetypes[chosen_id]
		var raw_rules: Variant = arch_def.get("propRules", [])
		tile["archetype_id"] = chosen_id
		tile["is_custom_archetype"] = true
		tile["name_de"] = str(arch_def.get("displayNameDe", tile.get("name_de", biome)))
		tile["name_en"] = str(arch_def.get("displayNameEn", tile.get("name_en", biome)))
		tile["is_forest"] = bool(arch_def.get("isForestOrJungle", is_forest))
		tile["prop_rules"] = raw_rules as Array if raw_rules is Array else []

	# 2. Calm, strategic resource spacing (matching our 40x40 Earth — ZERO medallion spam!)
	var max_res := 16 if loader.width >= 20 else 9
	var min_res_dist := 3.6 if loader.width >= 20 else 2.8
	var kept_coords: Array[Vector2] = []
	var res_tiles: Array[Dictionary] = []
	for tile in loader.tiles:
		var res := str(tile.get("resource", "none"))
		if not res.is_empty() and res != "none":
			res_tiles.append(tile)

	# Prioritize rare strategic landmarks first, then food/wood/fish
	var _prio := func(r_name: String) -> int:
		if r_name in ["diamonds", "gold", "silver", "marble", "copperIron", "coal", "oil"]:
			return 0
		if r_name in ["wheat", "horses", "wine", "silk", "spices", "tea", "coffee"]:
			return 1
		return 2
	res_tiles.sort_custom(func(a: Dictionary, b: Dictionary) -> bool:
		return _prio.call(str(a.get("resource", ""))) < _prio.call(str(b.get("resource", "")))
	)

	for tile in res_tiles:
		var pt := Vector2(float(tile.get("q", 0)), float(tile.get("r", 0)))
		var too_close := false
		for kpt in kept_coords:
			if pt.distance_to(kpt) < min_res_dist:
				too_close = true
				break
		if kept_coords.size() < max_res and not too_close:
			kept_coords.append(pt)
		else:
			tile["resource"] = "none"

	# 3. Infuse 3-5 signature Future-Tech Rare-Earth & Exotic Deposits unique to this Exoplanet!
	var future_pool: Array = profile.get("future_resources", [])
	if not future_pool.is_empty():
		var future_budget := 4 if loader.width >= 20 else 3
		var assigned := 0
		for tile in res_tiles:
			if assigned >= future_budget:
				break
			var r_cur := str(tile.get("resource", "none"))
			if r_cur.is_empty() or r_cur == "none":
				continue
			# Convert strategic/mineral hotspots into this world's signature Future-Tech Rare-Earths!
			var f_entry: Dictionary = future_pool[assigned % future_pool.size()]
			tile["resource"] = str(f_entry.get("key", "aetherium"))
			tile["res_de"] = str(f_entry.get("de", "Aetherium-Kristall"))
			assigned += 1
