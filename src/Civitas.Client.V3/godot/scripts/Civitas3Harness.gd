extends Node3D

# Civitas 3 — 12x12 (144 unique tiles) Forward+ Vulkan Scene & Deterministic Capture Harness

const WATER_LEVEL := 0.0
const FIXED_WATER_TIME := 2.4

const CAMERA_PRESETS := {
	"hero_close": {
		"pos": Vector3(-5.8, 5.8, 10.6),
		"target": Vector3(2.2, 1.8, 1.2),
		"fov": 40.0,
		"filename": "civitas3-hero-close.png",
	},
	"mid_tactical": {
		"pos": Vector3(-9.5, 15.8, 17.5),
		"target": Vector3(1.5, 1.2, 1.2),
		"fov": 42.0,
		"filename": "civitas3-mid-tactical.png",
	},
	"wide_12x12": {
		"pos": Vector3(-27.0, 29.5, 31.5),
		"target": Vector3(0.5, 1.2, -0.5),
		"fov": 45.0,
		"filename": "civitas3-wide-12x12.png",
	},
	"horizon_vista": {
		"pos": Vector3(-19.5, 4.6, 20.5),
		"target": Vector3(4.5, 2.8, -4.5),
		"fov": 42.0,
		"filename": "civitas3-horizon-vista.png",
	},
}

var _camera: Camera3D
var _water_mat: ShaderMaterial
var _shot_mode: String = "interactive"
var _out_dir: String = ""
var _run_tag: String = "run1"
var _bench_frames: int = 45
var _clip_frame: int = 0
var _clip_total_frames: int = 600


func _ready() -> void:
	_parse_args()
	_setup_environment_and_lighting()
	_load_terrain()
	_create_water_plane()
	_load_and_instance_144_tiles()
	_setup_camera()

	if _shot_mode == "all_stills" or CAMERA_PRESETS.has(_shot_mode):
		call_deferred("_run_stills_capture")
	elif _shot_mode == "clip":
		_update_clip_camera(0)
	else:
		_apply_preset("wide_12x12")


func _parse_args() -> void:
	var args := OS.get_cmdline_user_args()
	for arg in args:
		if arg.begins_with("--shot="):
			_shot_mode = arg.substr(7)
		elif arg.begins_with("--out-dir="):
			_out_dir = arg.substr(10)
		elif arg.begins_with("--run-tag="):
			_run_tag = arg.substr(10)
		elif arg.begins_with("--bench-frames="):
			_bench_frames = max(10, int(arg.substr(15)))


func _setup_environment_and_lighting() -> void:
	# Warm golden morning directional sun (Art Bible: energy = 1.85, soft PCF shadows)
	var sun := DirectionalLight3D.new()
	sun.name = "MorningSun"
	sun.light_color = Color("#fff1d6")
	sun.light_energy = 1.85
	sun.shadow_enabled = true
	sun.shadow_blur = 1.8
	sun.shadow_bias = 0.03
	sun.shadow_normal_bias = 1.2
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_4_SPLITS
	sun.directional_shadow_max_distance = 120.0
	sun.directional_shadow_blend_splits = true
	sun.rotation_degrees = Vector3(-35.0, 44.0, 0.0)
	add_child(sun)

	# WorldEnvironment: sunlit Nordic sky, AgX tonemap, subtle SSAO & Glow, NO VolumetricFog/SSIL/SDFGI
	var sky_shader := load("res://shaders/sunlit_sky.gdshader") as Shader
	var sky_mat := ShaderMaterial.new()
	sky_mat.shader = sky_shader

	var sky := Sky.new()
	sky.sky_material = sky_mat

	var env := Environment.new()
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_sky_contribution = 0.72
	env.ambient_light_energy = 0.85
	env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY

	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 1.04

	env.ssao_enabled = true
	env.ssao_radius = 1.25
	env.ssao_intensity = 1.10
	env.ssao_power = 1.35

	env.glow_enabled = true
	env.glow_intensity = 0.22
	env.glow_bloom = 0.06
	env.glow_hdr_threshold = 1.18

	# Gentle atmospheric perspective haze (NOT VolumetricFog)
	env.fog_enabled = true
	env.fog_mode = Environment.FOG_MODE_EXPONENTIAL
	env.fog_light_color = Color("#d8eaf5")
	env.fog_light_energy = 1.0
	env.fog_density = 0.0016
	env.fog_aerial_perspective = 0.55

	# Explicitly disabled per Art Bible & Radeon 860M perf budget
	env.volumetric_fog_enabled = false
	env.ssil_enabled = false
	env.sdfgi_enabled = false

	var world_env := WorldEnvironment.new()
	world_env.name = "WorldEnvironment"
	world_env.environment = env
	add_child(world_env)


func _find_first_mesh(node: Node) -> Mesh:
	if node is MeshInstance3D and node.mesh != null:
		return node.mesh
	for child in node.get_children():
		var m := _find_first_mesh(child)
		if m != null:
			return m
	return null


func _load_glb_mesh(res_path: String) -> Mesh:
	var packed := load(res_path) as PackedScene
	if packed == null:
		push_error("Failed to load GLB PackedScene: " + res_path)
		return null
	var inst := packed.instantiate()
	var m := _find_first_mesh(inst)
	inst.free()
	return m


func _load_terrain() -> void:
	var terrain_mesh := _load_glb_mesh("res://assets/terrain_12x12_valley_lod0.glb")
	if terrain_mesh == null:
		push_error("Terrain GLB missing!")
		return
	var terrain_shader := load("res://shaders/stylized_terrain.gdshader") as Shader
	var terrain_mat := ShaderMaterial.new()
	terrain_mat.shader = terrain_shader

	var mi := MeshInstance3D.new()
	mi.name = "Terrain12x12Valley"
	mi.mesh = terrain_mesh
	mi.material_override = terrain_mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON
	add_child(mi)


func _create_water_plane() -> void:
	var water_shader := load("res://shaders/stylized_water.gdshader") as Shader
	_water_mat = ShaderMaterial.new()
	_water_mat.shader = water_shader
	_water_mat.set_shader_parameter("water_time", FIXED_WATER_TIME)

	# Continuous water surface inside the 48m x 48m valley (river channel + SW coastal bay)
	var plane := PlaneMesh.new()
	plane.size = Vector2(47.96, 47.96)
	plane.subdivide_width = 48
	plane.subdivide_depth = 48

	var water_mi := MeshInstance3D.new()
	water_mi.name = "StylizedWater"
	water_mi.mesh = plane
	water_mi.material_override = _water_mat
	water_mi.position = Vector3(0.0, WATER_LEVEL, 0.0)
	water_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(water_mi)


func _load_and_instance_144_tiles() -> void:
	var manifest_path := ProjectSettings.globalize_path("res://../tile-manifest-12x12.json")
	var txt := FileAccess.get_file_as_string(manifest_path)
	if txt.is_empty():
		push_error("Could not read tile-manifest-12x12.json at " + manifest_path)
		return
	var data = JSON.parse_string(txt)
	if typeof(data) != TYPE_DICTIONARY:
		push_error("Invalid JSON in tile-manifest-12x12.json")
		return

	var props: Array = data.get("props", [])
	var grouped: Dictionary = {}
	for p in props:
		var arch: String = p["archetype"]
		if not grouped.has(arch):
			grouped[arch] = []
		grouped[arch].append(p)

	var props_root := Node3D.new()
	props_root.name = "WorldProps144"
	add_child(props_root)

	for arch in grouped.keys():
		var instances: Array = grouped[arch]
		var mesh_lod0 := _load_glb_mesh("res://assets/%s_lod0.glb" % arch)
		if mesh_lod0 == null:
			continue

		if instances.size() >= 2:
			# Batch repeated archetypes into a single MultiMeshInstance3D (minimal draw calls!)
			var mm := MultiMesh.new()
			mm.transform_format = MultiMesh.TRANSFORM_3D
			mm.mesh = mesh_lod0
			mm.instance_count = instances.size()
			for i in range(instances.size()):
				var p: Dictionary = instances[i]
				var basis := Basis.from_euler(Vector3(0.0, deg_to_rad(float(p["yaw_deg"])), 0.0))
				var s := float(p["scale"])
				basis = basis.scaled(Vector3(s, s, s))
				var origin := Vector3(float(p["x"]), float(p["y"]), float(p["z"]))
				mm.set_instance_transform(i, Transform3D(basis, origin))

			var mmi := MultiMeshInstance3D.new()
			mmi.name = "MM_" + arch
			mmi.multimesh = mm
			mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON
			props_root.add_child(mmi)
		else:
			# Unique hero / landmark pieces: mount all 3 LOD tiers with clean distance visibility ranges
			var p: Dictionary = instances[0]
			var holder := Node3D.new()
			holder.name = "Hero_" + arch
			holder.position = Vector3(float(p["x"]), float(p["y"]), float(p["z"]))
			holder.rotation.y = deg_to_rad(float(p["yaw_deg"]))
			var s := float(p["scale"])
			holder.scale = Vector3(s, s, s)
			props_root.add_child(holder)

			var lod_specs := [
				["lod0", 0.0, 26.0],
				["lod1", 26.0, 52.0],
				["lod2", 52.0, 160.0],
			]
			for spec in lod_specs:
				var m := _load_glb_mesh("res://assets/%s_%s.glb" % [arch, spec[0]])
				if m == null:
					continue
				var mi := MeshInstance3D.new()
				mi.name = "%s_%s" % [arch, spec[0]]
				mi.mesh = m
				mi.visibility_range_begin = float(spec[1])
				mi.visibility_range_end = float(spec[2])
				mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON
				holder.add_child(mi)

			# Add warm hearth campfire point light on hero_campfire_ring
			if arch == "hero_campfire_ring":
				var fire_light := OmniLight3D.new()
				fire_light.name = "CampfireGlow"
				fire_light.light_color = Color("#ffaa44")
				fire_light.light_energy = 1.65
				fire_light.omni_range = 5.2
				fire_light.omni_attenuation = 1.4
				fire_light.shadow_enabled = false
				fire_light.position = Vector3(0.0, 0.55, 0.0)
				holder.add_child(fire_light)


func _setup_camera() -> void:
	_camera = Camera3D.new()
	_camera.name = "MainCamera"
	_camera.near = 0.2
	_camera.far = 250.0
	_camera.current = true
	add_child(_camera)


func _apply_preset(preset_name: String) -> void:
	var cfg: Dictionary = CAMERA_PRESETS[preset_name]
	_camera.fov = float(cfg["fov"])
	_camera.look_at_from_position(cfg["pos"], cfg["target"], Vector3.UP)


func _update_clip_camera(frame_idx: int) -> void:
	var t := clampf(float(frame_idx) / float(_clip_total_frames), 0.0, 1.0)
	if _water_mat != null:
		_water_mat.set_shader_parameter("water_time", FIXED_WATER_TIME + t * 20.0)

	# Smooth 4-segment cinematic 20s orbit & glide across the 12x12 valley
	# Segment 1 (0.00 -> 0.28): Coastal bay & jetty glide looking up the river toward settlement & peaks
	# Segment 2 (0.28 -> 0.58): Warm orbit around Hero Settlement Hearth, campfire, and timber bridge
	# Segment 3 (0.58 -> 0.80): Rise over pine/birch slopes toward NE snow-capped alpine ridge
	# Segment 4 (0.80 -> 1.00): Pull back to establishing wide 12x12 valley vista
	var pos: Vector3
	var target: Vector3
	var fov: float = 42.0

	if t < 0.28:
		var u := smoothstep(0.0, 0.28, t)
		pos = Vector3(-19.5, 4.6, 20.5).lerp(Vector3(-7.5, 6.2, 10.5), u)
		target = Vector3(4.5, 2.6, -4.5).lerp(Vector3(1.8, 1.7, 1.6), u)
		fov = lerpf(42.0, 40.0, u)
	elif t < 0.58:
		var u := smoothstep(0.28, 0.58, t)
		var ang := lerpf(2.32, 0.55, u)
		var rad := lerpf(11.6, 12.8, sin(u * PI))
		pos = Vector3(2.0 + cos(ang) * rad, lerpf(6.2, 9.8, u), 2.0 + sin(ang) * rad)
		target = Vector3(1.8, 1.7, 1.6).lerp(Vector3(2.5, 1.8, 0.5), u)
		fov = lerpf(40.0, 42.0, u)
	elif t < 0.80:
		var u := smoothstep(0.58, 0.80, t)
		pos = Vector3(12.8, 9.8, 8.6).lerp(Vector3(-6.0, 18.5, 19.5), u)
		target = Vector3(2.5, 1.8, 0.5).lerp(Vector3(2.0, 1.5, -1.5), u)
		fov = lerpf(42.0, 44.0, u)
	else:
		var u := smoothstep(0.80, 1.0, t)
		pos = Vector3(-6.0, 18.5, 19.5).lerp(Vector3(-27.0, 29.5, 31.5), u)
		target = Vector3(2.0, 1.5, -1.5).lerp(Vector3(0.5, 1.2, -0.5), u)
		fov = lerpf(44.0, 45.0, u)

	_camera.fov = fov
	_camera.look_at_from_position(pos, target, Vector3.UP)


func _process(_delta: float) -> void:
	if _shot_mode == "clip":
		_clip_frame += 1
		_update_clip_camera(_clip_frame)


func _run_stills_capture() -> void:
	if _out_dir.is_empty():
		_out_dir = ProjectSettings.globalize_path("res://../evidence-out")
	DirAccess.make_dir_recursive_absolute(_out_dir)

	var shots: Array = []
	if _shot_mode == "all_stills":
		shots = ["hero_close", "mid_tactical", "wide_12x12", "horizon_vista"]
	else:
		shots = [_shot_mode]

	var telemetry := {
		"run_tag": _run_tag,
		"godot_version": Engine.get_version_info()["string"],
		"adapter": RenderingServer.get_video_adapter_name(),
		"resolution": [get_viewport().size.x, get_viewport().size.y],
		"shots": {},
	}

	# Initial warmup so pipelines & shadow maps settle cleanly
	for _w in range(8):
		await get_tree().process_frame

	for shot_name in shots:
		_apply_preset(shot_name)
		if _water_mat != null:
			_water_mat.set_shader_parameter("water_time", FIXED_WATER_TIME)

		# Settle 4 frames after camera jump
		for _s in range(4):
			await get_tree().process_frame

		# Measure real-time frame timings & GPU counters
		var frame_ms: Array = []
		var prev_us := Time.get_ticks_usec()
		for _b in range(_bench_frames):
			await get_tree().process_frame
			var now_us := Time.get_ticks_usec()
			frame_ms.append(float(now_us - prev_us) / 1000.0)
			prev_us = now_us

		frame_ms.sort()
		var med_ms: float = frame_ms[int(frame_ms.size() * 0.5)]
		var p95_ms: float = frame_ms[min(frame_ms.size() - 1, int(frame_ms.size() * 0.95))]
		var fps: float = 1000.0 / max(med_ms, 0.001)
		var draw_calls := int(Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME))
		var vram_mb := float(Performance.get_monitor(Performance.RENDER_VIDEO_MEM_USED)) / (1024.0 * 1024.0)

		# Save crisp 1920x1080 PNG
		var img := get_viewport().get_texture().get_image()
		var fname: String = CAMERA_PRESETS[shot_name]["filename"]
		if _run_tag != "run1":
			fname = fname.replace(".png", "_%s.png" % _run_tag)
		var out_path := _out_dir.path_join(fname)
		var err := img.save_png(out_path)
		if err != OK:
			push_error("Failed to save PNG: " + out_path)

		telemetry["shots"][shot_name] = {
			"file": out_path,
			"fps": snappedf(fps, 0.1),
			"median_ms": snappedf(med_ms, 0.01),
			"p95_ms": snappedf(p95_ms, 0.01),
			"draw_calls": draw_calls,
			"vram_mb": snappedf(vram_mb, 0.1),
		}
		print("[Civitas3Harness] %s (%s): %.1f FPS | med=%.2f ms | p95=%.2f ms | DC=%d | VRAM=%.1f MB" % [
			shot_name, _run_tag, fps, med_ms, p95_ms, draw_calls, vram_mb
		])

	var telem_path := _out_dir.path_join("telemetry_%s.json" % _run_tag)
	var f := FileAccess.open(telem_path, FileAccess.WRITE)
	if f != null:
		f.store_string(JSON.stringify(telemetry, "\t"))
		f.close()

	get_tree().quit(0)
