extends RefCounted

# Civitas #123 — Subtle, Varied Biome & Space Ambient Soundscape Controller
# Lightweight procedural-PCM AudioStreamGenerator soundscape with unobtrusive volume (-20 dB),
# natural quiet pauses, and smooth crossfades across layers/biomes/weather/time-of-day:
#   - Surface (Erde/Kepler): Soft breathing wind breeze + sparse varied birdsong (day/sunset)
#                            or soft nocturnal cricket shimmer (night) + distant river murmur
#                            + gentle rain pattering / distant storm rumble during Schauer/Sturm.
#   - Surface (Mars):        Deep, subtle low Martian desert wind whisper with quiet lulls.
#   - System & Galaxy:       Calm, airy, warm deep-space harmonic pad with slow evolving chord drift.
# Quick [M] Audio: AN/AUS toggle; automatically silent in --auto-quit / --test-zoom-transitions runs.

const SAMPLE_RATE := 22050.0
const BUFFER_LENGTH := 0.85
const DEFAULT_VOLUME_DB := -20.0
const MAX_FRAMES_PER_TICK := 8192

var _player: AudioStreamPlayer
var _playback: AudioStreamGeneratorPlayback
var _muted: bool = false
var _auto_silent: bool = false
var _is_built: bool = false
var _volume_percent: float = 50.0

var _layer: String = "surface"
var _planet: String = "earth"
var _time_of_day: String = "day"
var _weather: String = "clear"

# Smooth crossfade weights: [earth_surface, mars_surface, space]
var _w_earth: float = 1.0
var _w_mars: float = 0.0
var _w_space: float = 0.0
var _w_rain: float = 0.0
var _w_storm: float = 0.0
var _w_night: float = 0.0

# Synthesis state
var _sample_clock: float = 0.0
var _rng := RandomNumberGenerator.new()
var _lp_wind: float = 0.0
var _lp_wind2: float = 0.0
var _lp_mars: float = 0.0
var _lp_river: float = 0.0
var _lp_rain: float = 0.0
var _lp_rumble: float = 0.0
var _lp_thunder1: float = 0.0
var _lp_thunder2: float = 0.0
var _thunder_delay: float = 0.0
var _thunder_env: float = 0.0
var _thunder_intensity: float = 0.0
var _thunder_pan: float = 0.0
var _thunder_age: float = 0.0

# Varied 5-species birdsong state (Blackbird, Cuckoo, Finch, Seagull, Wood Dove)
var _bird_cooldown: float = 1.6
var _bird_active: bool = false
var _bird_species: int = 0
var _bird_time: float = 0.0
var _bird_duration: float = 0.24
var _bird_base_freq: float = 2400.0
var _bird_sweep: float = 520.0
var _bird_notes_left: int = 0
var _bird_note_gap: float = 0.0
var _bird_pan: float = 0.0
var _bird_phase: float = 0.0

# Dual-voice meadow cricket & cicada chirping (warm summer meadows by day + rich chorus by night!)
var _cricket_cooldown: float = 1.4
var _cricket_active: bool = false
var _cricket_time: float = 0.0
var _cricket_duration: float = 0.72
var _cricket_freq: float = 3950.0
var _cricket_pulse_hz: float = 22.0
var _cricket_pan: float = 0.0
var _cricket_phase: float = 0.0

var _cricket2_cooldown: float = 3.2
var _cricket2_active: bool = false
var _cricket2_time: float = 0.0
var _cricket2_duration: float = 0.55
var _cricket2_freq: float = 4380.0
var _cricket2_pan: float = 0.0
var _cricket2_phase: float = 0.0

# Distant nocturnal owl hoot ("hu-huuu")
var _owl_cooldown: float = 7.5
var _owl_active: bool = false
var _owl_time: float = 0.0
var _owl_phase: float = 0.0
var _owl_pan: float = 0.0
var _lp_wave: float = 0.0
var _lp_leaves: float = 0.0

# Evolving deep-space pad chord state
var _chord_index: int = 0
var _chord_timer: float = 0.0
var _pad_phases := PackedFloat32Array([0.0, 0.0, 0.0, 0.0])
var _pad_freqs := PackedFloat32Array([110.0, 164.81, 220.0, 293.66])
var _pad_target_freqs := PackedFloat32Array([110.0, 164.81, 220.0, 293.66])

const SPACE_CHORDS := [
	[110.00, 164.81, 220.00, 293.66], # A sus2 / add4 airy
	[98.00,  146.83, 220.00, 246.94], # G add9 warm
	[130.81, 196.00, 246.94, 293.66], # C maj9 serene
	[87.31,  130.81, 196.00, 261.63], # F sus2 deep
	[116.54, 174.61, 233.08, 311.13], # Bb sus4 cosmic
]


func build(parent: Node3D, auto_silent: bool = false) -> void:
	_auto_silent = auto_silent
	_muted = auto_silent
	_rng.seed = 2026123

	var stream := AudioStreamGenerator.new()
	stream.mix_rate = SAMPLE_RATE
	stream.buffer_length = BUFFER_LENGTH

	_player = AudioStreamPlayer.new()
	_player.name = "CivitasAmbientAudioPlayer"
	_player.stream = stream
	_player.volume_db = DEFAULT_VOLUME_DB
	parent.add_child(_player)

	_is_built = true
	if not _auto_silent and not _muted:
		_player.play()
		_playback = _player.get_stream_playback() as AudioStreamGeneratorPlayback


func set_context(layer_key: String, planet_key: String, time_mode: String, weather_mode: String) -> void:
	_layer = layer_key
	_planet = planet_key
	_time_of_day = time_mode
	_weather = weather_mode


func trigger_thunder(intensity: float = 0.85, pan: float = 0.0) -> void:
	if _muted or _auto_silent or _layer != "surface":
		return
	if _planet == "mars" or _planet == "moon" or _planet == "europa" or _planet == "titan":
		return
	# Short natural speed-of-sound delay before the rolling coastal thunderclap arrives
	_thunder_delay = _rng.randf_range(0.18, 0.42)
	_thunder_intensity = clampf(intensity, 0.35, 1.0)
	_thunder_pan = clampf(pan, -0.75, 0.75)
	_thunder_age = 0.0


func is_muted() -> bool:
	return _muted


func get_volume_percent() -> float:
	return _volume_percent


func set_volume_percent(pct: float) -> void:
	_volume_percent = clampf(pct, 0.0, 100.0)
	if is_instance_valid(_player):
		if _volume_percent <= 0.5:
			_player.volume_db = -60.0
		else:
			# 50% -> DEFAULT_VOLUME_DB (-20 dB), 100% -> -12 dB, 10% -> -34 dB
			_player.volume_db = DEFAULT_VOLUME_DB + linear_to_db(_volume_percent / 50.0) * 1.15


func set_muted(muted: bool) -> void:
	_muted = muted
	if not _is_built or not is_instance_valid(_player):
		return
	if _muted or _auto_silent:
		if _player.playing:
			_player.stop()
		_playback = null
	else:
		if not _player.playing:
			_player.play()
		_playback = _player.get_stream_playback() as AudioStreamGeneratorPlayback


func toggle_muted() -> bool:
	if _auto_silent:
		_muted = not _muted
		return _muted
	set_muted(not _muted)
	return _muted


func get_status_label() -> String:
	if _auto_silent:
		return "Stumm (Auto)"
	if _muted:
		return "AUS"
	var scene := "Weltraum-Pad"
	if _layer == "surface":
		scene = "Mars-Wind" if _planet == "mars" else ("Nacht-Natur" if _time_of_day == "night" else "Biom-Natur")
		if _weather == "rain" or _weather == "storm":
			scene += " + Regen"
	return "AN (%s · %.0f dB)" % [scene, DEFAULT_VOLUME_DB]


func update(delta: float) -> void:
	if not _is_built or _muted or _auto_silent:
		return
	if not is_instance_valid(_player):
		return
	if not _player.playing:
		_player.play()
		_playback = _player.get_stream_playback() as AudioStreamGeneratorPlayback
	if _playback == null:
		return

	# Smooth context crossfades (~1.2s)
	var blend := clampf(delta * 1.4, 0.0, 1.0)
	var tgt_earth := 1.0 if (_layer == "surface" and _planet != "mars") else 0.0
	var tgt_mars := 1.0 if (_layer == "surface" and _planet == "mars") else 0.0
	var tgt_space := 1.0 if (_layer != "surface") else 0.0
	var tgt_rain := 1.0 if (_layer == "surface" and _planet != "mars" and (_weather == "rain" or _weather == "storm")) else 0.0
	var tgt_storm := 1.0 if (_layer == "surface" and _planet != "mars" and _weather == "storm") else 0.0
	var tgt_night := 1.0 if (_time_of_day == "night") else 0.0

	_w_earth = lerpf(_w_earth, tgt_earth, blend)
	_w_mars = lerpf(_w_mars, tgt_mars, blend)
	_w_space = lerpf(_w_space, tgt_space, blend)
	_w_rain = lerpf(_w_rain, tgt_rain, blend)
	_w_storm = lerpf(_w_storm, tgt_storm, blend)
	_w_night = lerpf(_w_night, tgt_night, blend)

	# Slowly evolve space pad chord every 22 seconds
	_chord_timer += delta
	if _chord_timer >= 22.0:
		_chord_timer = 0.0
		_chord_index = (_chord_index + 1 + _rng.randi_range(0, 1)) % SPACE_CHORDS.size()
		var chord: Array = SPACE_CHORDS[_chord_index]
		for i in range(4):
			_pad_target_freqs[i] = float(chord[i])

	var freq_blend := clampf(delta * 0.28, 0.0, 1.0)
	for i in range(4):
		_pad_freqs[i] = lerpf(_pad_freqs[i], _pad_target_freqs[i], freq_blend)

	var frames_avail := mini(_playback.get_frames_available(), MAX_FRAMES_PER_TICK)
	if frames_avail <= 0:
		return

	var dt_sample := 1.0 / SAMPLE_RATE
	var frames := PackedVector2Array()
	frames.resize(frames_avail)

	for i in range(frames_avail):
		_sample_clock += dt_sample
		var white := _rng.randf_range(-1.0, 1.0)
		var out_l := 0.0
		var out_r := 0.0

		# 1. Surface (Erde / Kepler): living, varied nature soundscape!
		#    Breathing ocean waves, rustling foliage gusts, bubbling river, 5 bird species,
		#    dual-voice meadow crickets (day & night!), distant nocturnal owls, rain & thunder!
		if _w_earth > 0.005:
			# Soft breathing wind & rustling leaves (stereo shifting gusts, quiet lulls — NEVER a flat drone!)
			var breeze_lfo := 0.20 + 0.80 * pow(0.5 + 0.5 * sin(_sample_clock * 0.23 + sin(_sample_clock * 0.09) * 1.6), 2.1)
			_lp_wind += (white - _lp_wind) * 0.042
			_lp_wind2 += (_lp_wind - _lp_wind2) * 0.075
			var wind := _lp_wind2 * breeze_lfo * 0.16

			# Gentle distant ocean surf swells (slow 14s calm stereo wave rhythm — soft & smooth!)
			var wave_cycle := pow(0.5 + 0.5 * sin(_sample_clock * 0.42 + sin(_sample_clock * 0.13) * 1.1), 2.2)
			_lp_wave += (white - _lp_wave) * 0.065
			var wave_sig := _lp_wave * wave_cycle * 0.075 * (1.0 - _w_rain * 0.5)
			var wave_pan := sin(_sample_clock * 0.19) * 0.42
			var wave_l := wave_sig * (0.55 - wave_pan * 0.40)
			var wave_r := wave_sig * (0.55 + wave_pan * 0.40)

			# Gentle rustling leaves & sparkling brook murmur (high-mid organic texture)
			_lp_leaves += (white - _lp_leaves) * 0.26
			var leaves_bp := (_lp_leaves - _lp_wind) * pow(breeze_lfo, 1.4) * 0.055
			_lp_river += (white - _lp_river) * 0.18
			var river_hp := _lp_river - _lp_wind
			var river_lfo := 0.45 + 0.55 * sin(_sample_clock * 0.37 + sin(_sample_clock * 0.83) * 0.8)
			var river := river_hp * river_lfo * 0.052 * (1.0 - _w_rain * 0.4)

			# Varied 5-species birdsong (day & sunset, quiet when raining/storming)
			var bird_l := 0.0
			var bird_r := 0.0
			var bird_allowed := (1.0 - _w_night * 0.92) * (1.0 - _w_rain * 0.85)
			if bird_allowed > 0.05:
				var b_sample := _step_birdsong(dt_sample) * bird_allowed
				bird_l = b_sample * (0.5 - _bird_pan * 0.42)
				bird_r = b_sample * (0.5 + _bird_pan * 0.42)

			# Dual-voice warm cricket & cicada chirping (gentle summer meadows by day, rich chorus at sunset/night!)
			var crik_l := 0.0
			var crik_r := 0.0
			var crik_allowed := lerpf(0.52, 1.0, _w_night) * (1.0 - _w_rain * 0.80) * (1.0 - _w_storm * 0.95)
			if crik_allowed > 0.05:
				var c1 := _step_cricket(dt_sample) * crik_allowed
				var c2 := _step_cricket2(dt_sample) * crik_allowed
				crik_l = c1 * (0.5 - _cricket_pan * 0.42) + c2 * (0.5 - _cricket2_pan * 0.42)
				crik_r = c1 * (0.5 + _cricket_pan * 0.42) + c2 * (0.5 + _cricket2_pan * 0.42)

			# Distant nocturnal owl hoot (night only, calm weather)
			var owl_l := 0.0
			var owl_r := 0.0
			if _w_night > 0.25 and _w_storm < 0.35:
				var o_sig := _step_owl(dt_sample) * _w_night
				owl_l = o_sig * (0.5 - _owl_pan * 0.45)
				owl_r = o_sig * (0.5 + _owl_pan * 0.45)

			# Gentle rain pattering & subtle distant storm rumble
			var rain_sig := 0.0
			if _w_rain > 0.01:
				_lp_rain += (white - _lp_rain) * 0.32
				var rain_tex := (white - _lp_rain) * 0.12 + _lp_rain * 0.08
				rain_sig = rain_tex * _w_rain
				if _w_storm > 0.01:
					_lp_rumble += (white - _lp_rumble) * 0.014
					var storm_swell := 0.45 + 0.55 * sin(_sample_clock * 0.42)
					rain_sig += _lp_rumble * storm_swell * 0.32 * _w_storm

			# Synchronized coastal thunderclap + rolling decay
			var th_l := 0.0
			var th_r := 0.0
			if _thunder_delay > 0.0:
				_thunder_delay -= dt_sample
				if _thunder_delay <= 0.0:
					_thunder_env = _thunder_intensity
					_thunder_age = 0.0
			if _thunder_env > 0.002:
				_thunder_age += dt_sample
				_thunder_env *= exp(-dt_sample * 1.15)
				_lp_thunder1 += (white - _lp_thunder1) * 0.028
				_lp_thunder2 += (_lp_thunder1 - _lp_thunder2) * 0.045
				var crack := _lp_thunder1 * exp(-_thunder_age * 7.5) * 0.55
				var roll := _lp_thunder2 * (0.72 + 0.28 * sin(_thunder_age * 11.5)) * 0.75
				var th_sig := (crack + roll) * _thunder_env
				th_l = th_sig * (0.55 - _thunder_pan * 0.35)
				th_r = th_sig * (0.55 + _thunder_pan * 0.35)

			out_l += (wind * 0.90 + wave_l + leaves_bp * 1.10 + river * 1.05 + bird_l + crik_l + owl_l + rain_sig * 0.96 + th_l) * _w_earth
			out_r += (wind * 1.10 + wave_r + leaves_bp * 0.90 + river * 0.95 + bird_r + crik_r + owl_r + rain_sig * 1.04 + th_r) * _w_earth

		# 2. Surface (Mars): deep, subtle low Martian desert wind whisper with quiet lulls
		if _w_mars > 0.005:
			_lp_mars += (white - _lp_mars) * 0.022
			var gust := 0.25 + 0.75 * pow(0.5 + 0.5 * sin(_sample_clock * 0.21 + sin(_sample_clock * 0.07) * 1.8), 2.2)
			var whisper := _lp_mars * gust * 0.34
			var sub_tone := sin(_sample_clock * TAU * 64.0) * gust * 0.022
			out_l += (whisper * 0.95 + sub_tone) * _w_mars
			out_r += (whisper * 1.05 - sub_tone * 0.5) * _w_mars

		# 3. System & Galaxy: calm, airy, warm deep-space pad harmonic shimmer
		if _w_space > 0.005:
			var breathe := 0.55 + 0.45 * sin(_sample_clock * 0.17)
			var pad_l := 0.0
			var pad_r := 0.0
			for h in range(4):
				var detune := 1.0 + (float(h) - 1.5) * 0.0014
				_pad_phases[h] = fmod(_pad_phases[h] + _pad_freqs[h] * detune * dt_sample, 1.0)
				var ph := _pad_phases[h] * TAU
				var w := sin(ph) * 0.78 + sin(ph * 2.0) * 0.14
				var gain := 0.10 if h < 2 else 0.065
				var pan := -0.25 + float(h) * 0.16
				pad_l += w * gain * (0.5 - pan * 0.4)
				pad_r += w * gain * (0.5 + pan * 0.4)
			out_l += pad_l * breathe * _w_space
			out_r += pad_r * breathe * _w_space

		frames[i] = Vector2(clampf(out_l, -0.45, 0.45), clampf(out_r, -0.45, 0.45))

	_playback.push_buffer(frames)


func _step_birdsong(dt: float) -> float:
	if not _bird_active:
		if _bird_notes_left > 0:
			_bird_note_gap -= dt
			if _bird_note_gap <= 0.0:
				_start_bird_note()
			return 0.0
		_bird_cooldown -= dt
		if _bird_cooldown <= 0.0:
			# Pick one of 5 distinct natural bird species!
			# 0=Blackbird melody, 1=Cuckoo 2-tone, 2=Finch trill, 3=Distant Seagull, 4=Warm Wood Dove coo
			_bird_species = _rng.randi_range(0, 4)
			_bird_pan = _rng.randf_range(-0.90, 0.90)
			match _bird_species:
				0: _bird_notes_left = _rng.randi_range(3, 5); _bird_base_freq = _rng.randf_range(2050.0, 2750.0)
				1: _bird_notes_left = 2; _bird_base_freq = 760.0 # Classic soft Cuckoo ("ku-kuck")
				2: _bird_notes_left = _rng.randi_range(3, 6); _bird_base_freq = _rng.randf_range(3100.0, 3850.0)
				3: _bird_notes_left = _rng.randi_range(1, 2); _bird_base_freq = _rng.randf_range(1550.0, 1950.0)
				4: _bird_notes_left = 3; _bird_base_freq = 440.0 # Soft forest dove coo
			_start_bird_note()
		return 0.0

	_bird_time += dt
	var u := _bird_time / maxf(_bird_duration, 0.02)
	if u >= 1.0:
		_bird_active = false
		_bird_notes_left -= 1
		if _bird_notes_left > 0:
			_bird_note_gap = 0.22 if _bird_species == 1 else (_rng.randf_range(0.05, 0.14) if _bird_species != 4 else 0.18)
		else:
			_bird_cooldown = _rng.randf_range(1.8, 5.4)
		return 0.0

	var env := sin(u * PI) * (1.0 - 0.20 * u)
	var freq := _bird_base_freq + _bird_sweep * sin(u * PI * 1.15)
	if _bird_species == 2:
		freq += sin(_bird_time * TAU * 28.0) * 180.0 # Finch trill vibrato
	elif _bird_species == 3:
		freq = _bird_base_freq * (1.0 - 0.28 * u) # Distant falling seagull call
	_bird_phase = fmod(_bird_phase + freq * dt, 1.0)
	var gain := 0.048 if _bird_species == 1 or _bird_species == 4 else 0.056
	return (sin(_bird_phase * TAU) * 0.82 + sin(_bird_phase * TAU * 2.0) * 0.14) * env * gain


func _start_bird_note() -> void:
	_bird_active = true
	_bird_time = 0.0
	match _bird_species:
		1: # Cuckoo: high note then minor third lower!
			_bird_duration = 0.16 if _bird_notes_left == 2 else 0.22
			_bird_base_freq = 760.0 if _bird_notes_left == 2 else 620.0
			_bird_sweep = -25.0
		2: # Finch trill
			_bird_duration = _rng.randf_range(0.07, 0.12)
			_bird_base_freq = clampf(_bird_base_freq + _rng.randf_range(-220.0, 220.0), 2900.0, 4100.0)
			_bird_sweep = _rng.randf_range(-260.0, 320.0)
		3: # Distant seagull
			_bird_duration = _rng.randf_range(0.32, 0.48)
			_bird_sweep = -320.0
		4: # Wood dove
			_bird_duration = 0.20 if _bird_notes_left != 2 else 0.32
			_bird_base_freq = 440.0 if _bird_notes_left != 1 else 390.0
			_bird_sweep = 35.0
		_: # Blackbird melodious phrase
			_bird_duration = _rng.randf_range(0.13, 0.26)
			_bird_base_freq = clampf(_bird_base_freq + _rng.randf_range(-320.0, 360.0), 1750.0, 3300.0)
			_bird_sweep = _rng.randf_range(-420.0, 560.0)


func _step_cricket(dt: float) -> float:
	if not _cricket_active:
		_cricket_cooldown -= dt
		if _cricket_cooldown <= 0.0:
			_cricket_active = true
			_cricket_time = 0.0
			_cricket_duration = _rng.randf_range(0.55, 1.15)
			_cricket_freq = _rng.randf_range(3750.0, 4350.0)
			_cricket_pulse_hz = _rng.randf_range(19.0, 27.0)
			_cricket_pan = _rng.randf_range(-0.88, 0.88)
		return 0.0

	_cricket_time += dt
	var u := _cricket_time / maxf(_cricket_duration, 0.05)
	if u >= 1.0:
		_cricket_active = false
		_cricket_cooldown = _rng.randf_range(1.2, 3.8)
		return 0.0

	var env := sin(u * PI)
	var pulse := pow(maxf(0.0, sin(_cricket_time * TAU * _cricket_pulse_hz)), 1.6)
	_cricket_phase = fmod(_cricket_phase + _cricket_freq * dt, 1.0)
	return sin(_cricket_phase * TAU) * env * pulse * 0.036


func _step_cricket2(dt: float) -> float:
	if not _cricket2_active:
		_cricket2_cooldown -= dt
		if _cricket2_cooldown <= 0.0:
			_cricket2_active = true
			_cricket2_time = 0.0
			_cricket2_duration = _rng.randf_range(0.38, 0.82)
			_cricket2_freq = _rng.randf_range(4250.0, 4850.0)
			_cricket2_pan = _rng.randf_range(-0.88, 0.88)
		return 0.0

	_cricket2_time += dt
	var u := _cricket2_time / maxf(_cricket2_duration, 0.05)
	if u >= 1.0:
		_cricket2_active = false
		_cricket2_cooldown = _rng.randf_range(1.8, 5.2)
		return 0.0

	var env := sin(u * PI)
	var pulse := pow(maxf(0.0, sin(_cricket2_time * TAU * 31.0)), 1.8)
	_cricket2_phase = fmod(_cricket2_phase + _cricket2_freq * dt, 1.0)
	return sin(_cricket2_phase * TAU) * env * pulse * 0.024


func _step_owl(dt: float) -> float:
	if not _owl_active:
		_owl_cooldown -= dt
		if _owl_cooldown <= 0.0:
			_owl_active = true
			_owl_time = 0.0
			_owl_pan = _rng.randf_range(-0.85, 0.85)
		return 0.0
	_owl_time += dt
	if _owl_time > 1.25:
		_owl_active = false
		_owl_cooldown = _rng.randf_range(8.0, 18.0)
		return 0.0
	var env := 0.0
	var freq := 340.0
	if _owl_time < 0.28:
		env = sin((_owl_time / 0.28) * PI)
		freq = 365.0
	elif _owl_time > 0.48 and _owl_time < 1.18:
		var u2 := (_owl_time - 0.48) / 0.70
		env = sin(u2 * PI)
		freq = 345.0 - u2 * 38.0
	_owl_phase = fmod(_owl_phase + freq * dt, 1.0)
	return sin(_owl_phase * TAU) * env * 0.042


func cleanup() -> void:
	_is_built = false
	_playback = null
	if is_instance_valid(_player):
		if _player.playing:
			_player.stop()
		if _player.get_parent() != null:
			_player.get_parent().remove_child(_player)
		_player.free()
	_player = null
