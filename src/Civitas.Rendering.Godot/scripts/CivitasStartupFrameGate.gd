extends RefCounted

const PIPELINE_MONITORS := [
	Performance.PIPELINE_COMPILATIONS_MESH,
	Performance.PIPELINE_COMPILATIONS_SURFACE,
	Performance.PIPELINE_COMPILATIONS_DRAW,
	Performance.PIPELINE_COMPILATIONS_SPECIALIZATION,
	Performance.PIPELINE_COMPILATIONS_CANVAS,
]


static func pipeline_counts() -> PackedInt64Array:
	var counts := PackedInt64Array()
	for monitor: Performance.Monitor in PIPELINE_MONITORS:
		counts.append(int(Performance.get_monitor(monitor)))
	return counts


static func wait_for_draw(tree: SceneTree, timeout_usec: int = 450_000) -> bool:
	var start_frame := Engine.get_frames_drawn()
	var deadline := Time.get_ticks_usec() + timeout_usec
	while Engine.get_frames_drawn() == start_frame:
		if Time.get_ticks_usec() >= deadline:
			return false
		await tree.process_frame
	return true


static func wait_for_pipeline_quiet(tree: SceneTree) -> bool:
	var deadline := Time.get_ticks_usec() + 2_500_000
	var frame := Engine.get_frames_drawn()
	var counts := pipeline_counts()
	var quiet_since := Time.get_ticks_usec()
	var quiet_frames := 0
	while Time.get_ticks_usec() < deadline:
		await tree.process_frame
		var next_frame := Engine.get_frames_drawn()
		if next_frame == frame:
			continue
		frame = next_frame
		var next_counts := pipeline_counts()
		if next_counts != counts:
			counts = next_counts
			quiet_since = Time.get_ticks_usec()
			quiet_frames = 0
		else:
			quiet_frames += 1
			if quiet_frames >= 3 and Time.get_ticks_usec() - quiet_since >= 300_000:
				return true
	return false
