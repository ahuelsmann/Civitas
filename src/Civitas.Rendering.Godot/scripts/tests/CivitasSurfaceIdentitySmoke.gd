extends SceneTree
## Run with --headless --script res://scripts/tests/CivitasSurfaceIdentitySmoke.gd -- --auto-quit

const HOST_SCENE := preload("res://scenes/CivitasFrameworkHost.tscn")


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	var host = HOST_SCENE.instantiate()
	root.add_child(host)
	host._captured_done = true
	if host._has_hard_asset_failure or host._loader == null or host._galaxy_layer == null:
		_fail("The real Earth scene did not start.")
		return
	var initial_loader: RefCounted = host._loader
	if host._active_planet != "earth" or host._active_planet_body_id != "":
		_fail("Expected the default Earth entry with an implicit body ID.")
		return

	_land_from_system(host, "sol", "sol-earth", "earth")
	if host._active_layer != "surface" or host._loader != initial_loader:
		_fail("System-to-Earth return replaced the loaded Earth.")
		return

	_land_from_system(host, "sol", "sol-mars", "mars")
	var mars_loader: RefCounted = host._loader
	if host._active_planet != "mars" or mars_loader == initial_loader:
		_fail("Mars did not load from Earth.")
		return

	_land_from_system(host, "sol", "sol-earth", "earth")
	if host._active_planet != "earth" or host._loader == mars_loader or host._loader == initial_loader:
		_fail("Returning from Mars did not load a new Earth surface.")
		return

	_land_from_system(host, "kepler", "kepler-442b", "kepler")
	var first_exo_loader: RefCounted = host._loader
	if host._active_exo_profile.get("body_id") != "kepler-442b":
		_fail("The first exoplanet did not load.")
		return

	_land_from_system(host, "kepler", "smaragd-delta", "kepler")
	if host._active_exo_profile.get("body_id") != "smaragd-delta" or host._loader == first_exo_loader:
		_fail("Distinct exoplanets reused the same surface.")
		return

	for planet: String in ["moon", "europa", "titan"]:
		var expected_sol_id := "sol-" + planet
		if host._surface_body_identity(planet, "") != expected_sol_id \
				or host._surface_body_identity(planet, expected_sol_id) != expected_sol_id \
				or host._surface_body_identity(planet, "other-body") != "other-body":
			_fail("Rocky surface seed identity is inconsistent for " + planet)
			return

	print("[CivitasSurfaceIdentitySmoke] Earth reuse, Mars reload, distinct exoplanets and Sol rocky seeds passed.")
	quit(0)


func _land_from_system(host, system_id: String, body_id: String, planet_key: String) -> void:
	host._active_system_id = system_id
	host._switch_layer("system")
	host._transition_target_layer = "surface"
	host._transition_target_planet = planet_key
	host._transition_target_planet_body = {"id": body_id}
	host._execute_transition_swap()


func _fail(reason: String) -> void:
	push_error(reason)
	quit(1)
