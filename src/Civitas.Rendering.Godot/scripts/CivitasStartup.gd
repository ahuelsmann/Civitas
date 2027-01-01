extends Node

const StartupFrameGate = preload("res://scripts/CivitasStartupFrameGate.gd")

const HOST_SCENE := "res://scenes/CivitasFrameworkHost.tscn"

@onready var _overlay: CanvasLayer = $Loading
@onready var _phase: Label = %Phase
@onready var _actions: HBoxContainer = %Actions
@onready var _retry: Button = %Retry
@onready var _quit: Button = %Quit

var _host: Node
var _loading := false
var _started_usec: int


func _ready() -> void:
	_retry.pressed.connect(_start)
	_quit.pressed.connect(get_tree().quit)
	_start.call_deferred()


func _start() -> void:
	if _loading:
		return
	_loading = true
	_started_usec = Time.get_ticks_usec()
	_actions.hide()
	_phase.text = "Civitas startet"
	if _use_headless_entry():
		_overlay.hide()
		var direct_scene := load(HOST_SCENE) as PackedScene
		if direct_scene == null or get_tree().change_scene_to_packed(direct_scene) != OK:
			push_error("[CivitasStartup] Renderer scene unavailable.")
			get_tree().quit(1)
		return

	# Draw the lightweight UI before starting scene I/O or instantiation.
	if await StartupFrameGate.wait_for_draw(get_tree()):
		print("[CivitasStartup] first loading frame: %.1f ms" % _elapsed_ms())
	else:
		print("[CivitasStartup] no visible loading frame before timeout")
	_phase.text = "Grafik wird vorbereitet"
	var load_error := ResourceLoader.load_threaded_request(HOST_SCENE, "PackedScene")
	if load_error != OK:
		_show_failure("Die Grafikszene konnte nicht geladen werden.")
		return

	var status := ResourceLoader.load_threaded_get_status(HOST_SCENE)
	while status == ResourceLoader.THREAD_LOAD_IN_PROGRESS:
		await get_tree().process_frame
		status = ResourceLoader.load_threaded_get_status(HOST_SCENE)

	if status != ResourceLoader.THREAD_LOAD_LOADED:
		_show_failure("Die Grafikszene konnte nicht geladen werden.")
		return

	var scene := ResourceLoader.load_threaded_get(HOST_SCENE) as PackedScene
	if scene == null:
		_show_failure("Die Grafikszene ist ungültig.")
		return

	_host = scene.instantiate()
	_host.set("use_startup_overlay", true)
	_host.connect("startup_phase_changed", _on_phase_changed)
	_host.connect("startup_finished", _on_host_finished)
	add_child(_host)


func _use_headless_entry() -> bool:
	if DisplayServer.get_name() == "headless":
		return true
	for arg in OS.get_cmdline_user_args():
		if arg == "--auto-quit" or arg.begins_with("--test-") or (arg == "--telemetry-out" or arg.begins_with("--telemetry-out=")):
			return true
	return false


func _on_phase_changed(message: String) -> void:
	_phase.text = message


func _on_host_finished(success: bool, message: String) -> void:
	if not _loading:
		return
	_loading = false
	if not success:
		_show_failure.call_deferred(message)
		return
	_overlay.queue_free()
	print("[CivitasStartup] ready for input: %.1f ms" % _elapsed_ms())


func _show_failure(message: String) -> void:
	if is_instance_valid(_host):
		# Free it now, so a retry never leaves two live worlds in the tree.
		_host.free()
	_host = null
	_loading = false
	_phase.text = message
	_actions.show()
	_retry.grab_focus()


func _elapsed_ms() -> float:
	return float(Time.get_ticks_usec() - _started_usec) / 1000.0
