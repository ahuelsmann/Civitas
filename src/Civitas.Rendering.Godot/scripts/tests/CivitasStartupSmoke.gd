extends SceneTree

const STARTUP_SCENE = preload("res://scenes/CivitasStartup.tscn")


class StartupHarness extends "res://scripts/CivitasStartup.gd":
	var attempts := 0

	func _start() -> void:
		if _loading:
			return
		attempts += 1
		_loading = true
		_host = Node.new()
		_host.name = "FixtureHost"
		add_child(_host)


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	var startup = STARTUP_SCENE.instantiate()
	startup.set_script(StartupHarness)
	root.add_child(startup)
	await process_frame
	if startup.attempts != 1 or startup.get_child_count() != 2:
		_fail("Expected one host on initial start.")
		return

	var failed_host: Node = startup.get_node("FixtureHost")
	startup._on_host_finished(false, "Fixture failure")
	await process_frame
	if is_instance_valid(failed_host) or startup.get_child_count() != 1:
		_fail("Failed host was not disposed before retry.")
		return

	startup.get_node("%Retry").emit_signal("pressed")
	startup.get_node("%Retry").emit_signal("pressed")
	if startup.attempts != 2 or startup.get_child_count() != 2:
		_fail("Retry must add exactly one new host.")
		return

	startup._on_host_finished(true, "")
	startup._on_host_finished(true, "")
	startup._on_host_finished(false, "Late duplicate")
	await process_frame
	if startup.get_child_count() != 1 or not startup.has_node("FixtureHost"):
		_fail("Duplicate completion must leave the successful host active.")
		return
	print("[CivitasStartupSmoke] failure, retry and duplicate completion passed.")
	quit(0)


func _fail(reason: String) -> void:
	push_error(reason)
	quit(1)
