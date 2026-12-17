extends Node2D
class_name BookFlipStage
## A top-down, hand-painted 2D book with genuinely bending sheets of paper.
##
## Page content comes from PageContainer: one SubViewport per 1920×1080 spread.
## Each spread automatically supplies two pages (left half / right half) through
## page_surface.gdshader.  With N spreads there are N-1 double-sided turning
## leaves between the fixed bottom-left page (spread 0 left) and bottom-right
## page (spread N-1 right); adding a SpreadPage child to PageContainer adds a
## page pair plus one turning leaf automatically.
##
## Each sheet is a small CPU-deformed 3D strip projected through a top-down
## perspective camera and drawn as an ArrayMesh.  The fragment shader samples
## the live ViewportTexture(s) and handles front/back half selection, rounded
## corners, and gutter shading. Only 40 × 16 cells per sheet are involved.
##
## Input model: every press goes into a FIFO queue.  A press during a turn also
## shortens the remaining time of that turn.  A turn always finishes before the
## next queued action starts; a queued action that is no longer possible when
## its turn comes is skipped.

signal turn_started(direction: int)
signal turn_finished(direction: int)
signal queue_changed(pending_count: int)
signal page_state_changed(spread_index: int)

const DESIGN_SIZE := Vector2(1920.0, 1080.0)
const BOOK_CENTER := Vector2(960.0, 490.5)
const DISPLAY_W := 840.0
const DISPLAY_H := 945.0
const CAMERA_DISTANCE := 10000.0
const PAGE_SURFACE_SHADER: Shader = preload("res://场景(C#)/地图/book_flip/scripts/page_surface.gdshader")

# Mesh resolution.  More slices make the curl smoother; 40 × 16 is very light
# for desktop GPUs while keeping the silhouette and shading interpolation soft.
const SLICES := 40
const ROWS := 16

# Soft key light, slightly from the upper-left.  It is also used to project the
# moving page's shadow onto the spread below.
const LIGHT_DIRECTION := Vector3(-0.20, -0.25, 0.947)
const AMBIENT := 0.5
const DIFFUSE := 0.5
const REST_SHADE := 0.96

@export_group("翻页节奏")
## Duration of one full turn at normal speed, in seconds.
@export_range(0.35, 3.0, 0.01) var turn_duration: float = 1.18
## Extra clicks keep speeding the sheet up, but never reduce the remaining
## animation below this many seconds (so the motion never becomes a jump cut).
@export_range(0.04, 0.5, 0.01) var min_remaining_time: float = 0.11

@export_group("纸张形态")
## How far the free edge lags behind the spine at the middle of a turn (radians).
## This is the original, continuous flip animation.  The mid-turn display fix
## lives only in the printed-side choice below; it does not change the motion.
@export_range(0.2, 1.9, 0.01) var bend_amount: float = 1.20
## Shape of the bend envelope (`sin(θ)^bend_power`).
@export_range(0.5, 2.5, 0.01) var bend_power: float = 1.40
## The bottom of the paper lags slightly more than the top: a gentle twist.
@export_range(0.0, 0.6, 0.01) var twist_amount: float = 0.24
## Tiny extra asymmetry between the middle rows and the top/bottom rows.
@export_range(0.0, 0.25, 0.001) var skew_amount: float = 0.05

@export_group("光影")
@export_range(0.0, 1.0, 0.01) var cast_shadow_strength: float = 0.42

@export_group("画面适配")
## 把 1920×1080 设计画面等比缩放并居中到当前游戏逻辑视口。
## 宿主项目是 1280×720、1920×1200、超宽屏等都能直接完整显示，不会被裁切。
## 不改变操作系统窗口模式。
@export var fit_to_viewport: bool = true
## 1.0 = 在限制边方向上铺满；例如 0.85 会让整本书和按钮一起四周留出更多边距。
@export_range(0.5, 1.0, 0.01) var viewport_fill: float = 1.0

@export_group("页面交互")
## 把主画面上落在当前对开页范围内的鼠标事件转发到对应页面的 SubViewport。
## 这样页面里的 Area2D（例如 LevelPoint 的 HitBox）和 Control 按钮才能收到点击。
## 翻页动画进行中暂不转发，停稳后生效。
@export var forward_page_input: bool = true

@onready var _page_container: PageContainer = $PageContainer
@onready var _leaves_root: Node2D = $Leaves
@onready var _base_left: MeshInstance2D = $BasePages/BaseLeft
@onready var _base_right: MeshInstance2D = $BasePages/BaseRight
@onready var _shadow_display: MeshInstance2D = $LeafShadow
@onready var _ui_layer: CanvasLayer = $UI
@onready var _previous_button: Button = $UI/Buttons/PreviousButton
@onready var _next_button: Button = $UI/Buttons/NextButton

# Logical state: which spread is open.
# 0 -> pages 1,2;  1 -> pages 3,4;  2 -> pages 5,6.
var leaf_state: int = 0
var active: bool = false
var active_direction: int = 0
var active_start_state: int = 0
var active_leaf: int = -1
## Linear clock progress of the active turn, 0..1.  Geometry eases this value.
var progress: float = 0.0
## Number of acceleration clicks applied to the current turn.
var acceleration_count: int = 0

var _speed: float = 0.0
var _pending: Array[int] = []
var _light: Vector3
var _flat_denominator: float = 1.0
var _spread_count: int = 0
var _leaf_count: int = 0
var _leaf_displays: Array[MeshInstance2D] = []
var _leaf_last_theta: Array[float] = []
var _leaf_last_shadow: Array[bool] = []


func _ready() -> void:
	if fit_to_viewport:
		get_viewport().size_changed.connect(_fit_to_current_viewport)
		_fit_to_current_viewport()
	_light = LIGHT_DIRECTION.normalized()
	_flat_denominator = AMBIENT + DIFFUSE * _light.z
	_shadow_display.mesh = ArrayMesh.new()
	_setup_runtime_pages()
	_setup_buttons()
	_previous_button.pressed.connect(_on_previous_pressed)
	_next_button.pressed.connect(_on_next_pressed)
	_refresh_visuals()
	_update_buttons()


func _fit_to_current_viewport() -> void:
	if fit_to_viewport:
		_apply_viewport_fit(get_viewport_rect().size)


func _apply_viewport_fit(viewport_size: Vector2) -> void:
	# 书页网格、桌面背景和 CanvasLayer 里的按钮一起按同一比例缩放。
	if viewport_size.x <= 0.0 or viewport_size.y <= 0.0:
		return
	var s := minf(viewport_size.x / DESIGN_SIZE.x, viewport_size.y / DESIGN_SIZE.y) * viewport_fill
	var offset := (viewport_size - DESIGN_SIZE * s) * 0.5
	scale = Vector2(s, s)
	position = offset
	# CanvasLayer 不继承父 Node2D 的缩放，需要单独套用同一变换。
	_ui_layer.transform = Transform2D(Vector2(s, 0.0), Vector2(0.0, s), offset)


func _unhandled_input(event: InputEvent) -> void:
	if not forward_page_input or active:
		return
	if not (event is InputEventMouseButton or event is InputEventMouseMotion):
		return
	var mouse_event := event as InputEventMouse
	var local_event := make_input_local(mouse_event) as InputEventMouse
	var page_position_or_null: Variant = _flat_spread_to_page_position(local_event.position)
	if page_position_or_null == null:
		return
	var page_position: Vector2 = page_position_or_null
	var target_page := _page_container.pages[leaf_state]
	var target_viewport := _page_container.get_spread_viewport(leaf_state)
	var forwarded := mouse_event.duplicate() as InputEventMouse
	forwarded.position = page_position
	forwarded.global_position = page_position
	target_viewport.push_input(forwarded, true)
	# Godot's SubViewport.push_input reliably delivers to GUI Controls, but
	# doesn't run the host's physics picking for a plain SubViewport here.
	# Explicitly deliver mouse-button events to input-pickable CollisionObject2D
	# nodes inside THIS page (for example LevelPoint/HitBox Area2D), so their
	# existing InputEvent handlers work unchanged.
	# (SubViewport marks mouse-button events handled itself, so test for an
	# actual hovered GUI Control instead of is_input_handled().)
	if event is InputEventMouseButton and target_viewport.gui_get_hovered_control() == null:
		_dispatch_page_physics_input(target_viewport, target_page, page_position, forwarded)
	get_viewport().set_input_as_handled()


func _dispatch_page_physics_input(target_viewport: SubViewport, target_page: SpreadPage, page_position: Vector2, event: InputEvent) -> void:
	if target_viewport.world_2d == null:
		return
	var query := PhysicsPointQueryParameters2D.new()
	query.position = page_position
	query.collision_mask = 0xFFFFFFFF
	query.collide_with_areas = true
	query.collide_with_bodies = true
	var hits := target_viewport.world_2d.direct_space_state.intersect_point(query, 32)
	for hit in hits:
		var collider := hit.get("collider") as CollisionObject2D
		if collider == null or not collider.input_pickable:
			continue
		# Only objects belonging to the currently displayed page may receive
		# the event; ignore unrelated gameplay colliders in the same world.
		if collider != target_page and not target_page.is_ancestor_of(collider):
			continue
		collider.emit_signal("input_event", target_viewport, event, int(hit.get("shape", 0)))


func _flat_spread_to_page_position(local_position: Vector2) -> Variant:
	# 停稳时对开页是设计空间里的一个 2×DISPLAY_W × DISPLAY_H 矩形。
	# 把它换算成 SubViewport/SpreadPage 里的 1920×1080 局部坐标。
	if active:
		return null
	var origin := Vector2(BOOK_CENTER.x - DISPLAY_W, BOOK_CENTER.y - DISPLAY_H * 0.5)
	var relative := local_position - origin
	if relative.x < 0.0 or relative.x > DISPLAY_W * 2.0 or relative.y < 0.0 or relative.y > DISPLAY_H:
		return null
	return Vector2(relative.x / (DISPLAY_W * 2.0) * 1920.0, relative.y / DISPLAY_H * 1080.0)


func _make_page_material(front: Texture2D, back: Texture2D) -> ShaderMaterial:
	var material := ShaderMaterial.new()
	material.shader = PAGE_SURFACE_SHADER
	material.set_shader_parameter("front_tex", front)
	material.set_shader_parameter("back_tex", back)
	return material


func _setup_runtime_pages() -> void:
	# PageContainer has already built its SubViewports (children become ready
	# before their parent). Every definition is a spread of two logical pages.
	_spread_count = _page_container.get_spread_count()
	for child in _leaves_root.get_children():
		_leaves_root.remove_child(child)
		child.queue_free()
	_leaf_displays.clear()
	_leaf_last_theta.clear()
	_leaf_last_shadow.clear()

	if _spread_count < 1:
		push_error("PageContainer has no spreads: nothing to render")
		_leaf_count = 0
		return

	var textures := _page_container.get_viewport_textures()
	_leaf_count = maxi(_spread_count - 1, 0)
	for k in range(_leaf_count):
		var leaf := MeshInstance2D.new()
		leaf.name = "Leaf%d" % (k + 1)
		leaf.texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR
		leaf.mesh = ArrayMesh.new()
		# A leaf between adjacent spreads: front = right half of spread k,
		# back = left half of spread k+1. Both are live SubViewport textures.
		leaf.material = _make_page_material(textures[k], textures[k + 1])
		_leaves_root.add_child(leaf)
		_leaf_displays.append(leaf)
		_leaf_last_theta.append(-100.0)
		_leaf_last_shadow.append(false)

	# Bottom pages are live surfaces as well, so they can also carry animated
	# SubViewport effects. Left pages read a spread's left half (back sampling);
	# right pages read its right half (front sampling).
	_base_left.mesh = ArrayMesh.new()
	_base_right.mesh = ArrayMesh.new()
	_base_left.material = _make_page_material(textures[0], textures[0])
	_base_right.material = _make_page_material(textures[_spread_count - 1], textures[_spread_count - 1])
	_base_left.z_index = 1
	_base_right.z_index = 1
	_build_sheet_mesh(_base_left, PI, false)
	_build_sheet_mesh(_base_right, 0.0, false)
	_shadow_display.z_index = 1000


func _process(delta: float) -> void:
	if active:
		_advance(delta)


# ---------------------------------------------------------------------------
# Public state / commands
# ---------------------------------------------------------------------------

func get_spread_pages() -> Array[int]:
	return [leaf_state * 2 + 1, leaf_state * 2 + 2]


func get_spread_count() -> int:
	return _spread_count


func get_leaf_count() -> int:
	return _leaf_count


func get_queue_size() -> int:
	return _pending.size()


func get_queue() -> Array[int]:
	return _pending.duplicate()


func get_speed() -> float:
	return _speed


## Press "next" (+1) or "previous" (-1).  This is the same entry point that the
## two buttons use.  Invalid rest-state commands are ignored.  During a turn
## every command is queued and accelerates the turn in progress.
func request_turn(direction: int) -> void:
	if direction != 1 and direction != -1:
		return

	if active:
		_pending.append(direction)
		_accelerate_active_turn()
		queue_changed.emit(_pending.size())
		_update_buttons()
		return

	if not _is_valid_turn(direction, leaf_state):
		return

	_pending.append(direction)
	queue_changed.emit(_pending.size())
	_start_next_queued_turn()
	_refresh_visuals()
	_update_buttons()


# ---------------------------------------------------------------------------
# Queue + clock.  Kept free of frame waiting so the whole flow can be driven
# deterministically by tests through _advance(seconds).
# ---------------------------------------------------------------------------

func _is_valid_turn(direction: int, state: int) -> bool:
	if direction == 1:
		return state < _spread_count - 1
	if direction == -1:
		return state > 0
	return false


func _start_next_queued_turn() -> void:
	while not _pending.is_empty():
		var direction: int = int(_pending.pop_front())
		queue_changed.emit(_pending.size())
		if not _is_valid_turn(direction, leaf_state):
			# An action may have become impossible because an earlier queued
			# turn moved the spread.  It is skipped, never replayed sideways.
			continue
		active = true
		active_direction = direction
		active_start_state = leaf_state
		# The moving leaf is the one between the two adjacent spreads.
		active_leaf = mini(active_start_state, active_start_state + direction)
		progress = 0.0
		_speed = 1.0 / turn_duration
		acceleration_count = 0
		turn_started.emit(direction)
		return
	active = false
	active_direction = 0
	active_leaf = -1
	progress = 0.0
	_speed = 0.0


func _accelerate_active_turn() -> void:
	var remaining_progress := 1.0 - progress
	if remaining_progress <= 0.0 or _speed <= 0.0:
		return
	acceleration_count += 1
	var remaining_time := remaining_progress / _speed
	if remaining_time <= min_remaining_time + 0.0001:
		return
	var new_remaining := maxf(remaining_time * 0.5, min_remaining_time)
	_speed = remaining_progress / new_remaining


func _advance(delta: float) -> void:
	if not active:
		return
	var remaining := maxf(delta, 0.0)
	while active:
		var time_to_finish := (1.0 - progress) / _speed
		if remaining < time_to_finish - 0.0000001:
			progress += _speed * remaining
			break
		remaining -= time_to_finish
		progress = 1.0
		_finish_active_turn()
		if remaining <= 0.0:
			break
	_refresh_visuals()
	_update_buttons()


func _finish_active_turn() -> void:
	var finished_direction := active_direction
	leaf_state = active_start_state + finished_direction
	active = false
	active_direction = 0
	active_leaf = -1
	progress = 0.0
	_speed = 0.0
	turn_finished.emit(finished_direction)
	page_state_changed.emit(leaf_state)
	# Immediately start the next queued action, if any.  The visual refresh
	# happens after _advance's loop so multiple actions can settle in one tick.
	_start_next_queued_turn()


func _on_previous_pressed() -> void:
	request_turn(-1)


func _on_next_pressed() -> void:
	request_turn(1)


func _update_buttons() -> void:
	# While a page is moving, both buttons stay clickable: either one queues a
	# command and speeds up the current turn.  At rest only the possible
	# direction is enabled.
	_previous_button.disabled = (not active) and leaf_state <= 0
	_next_button.disabled = (not active) and leaf_state >= _spread_count - 1


# ---------------------------------------------------------------------------
# Leaf geometry
# ---------------------------------------------------------------------------

func _bend_profile(s: float) -> float:
	# Smoothstep: flat at the spine, curling increasingly through the middle,
	# then nearly straight again at the trailing edge.
	return s * s * (3.0 - 2.0 * s)


func _eased_progress(value: float) -> float:
	return value * value * (3.0 - 2.0 * value)


func _project(p: Vector3) -> Vector2:
	var k := CAMERA_DISTANCE / (CAMERA_DISTANCE - p.z)
	return Vector2(BOOK_CENTER.x + p.x * k, BOOK_CENTER.y + p.y * k)


func _refresh_visuals() -> void:
	var shadow_mesh := _shadow_display.mesh as ArrayMesh
	shadow_mesh.clear_surfaces()

	for k in range(_leaf_count):
		var theta: float
		var with_shadow := false
		if active and k == active_leaf:
			var eased := _eased_progress(progress)
			if active_direction == 1:
				theta = PI * eased
			else:
				theta = PI * (1.0 - eased)
			with_shadow = true
		elif active:
			# The other leaf stays where it was before this turn started.
			theta = PI if active_start_state > k else 0.0
		else:
			theta = PI if leaf_state > k else 0.0

		# Stack order: sheets on the left rise with k; sheets on the right rise
		# with smaller k. While a sheet moves it is on top of every other page
		# and its shadow sits immediately below it. Base pages stay at z=1.
		var rests_left: bool = (active_start_state > k) if active else (leaf_state > k)
		var z: int
		if active and k == active_leaf:
			z = 1001
		elif rests_left:
			z = 2 + k
		else:
			z = 2 * _spread_count - k
		_leaf_displays[k].z_index = z
		var changed := absf(theta - _leaf_last_theta[k]) > 0.00001 \
			or with_shadow != _leaf_last_shadow[k]
		if changed:
			_build_sheet_mesh(_leaf_displays[k], theta, with_shadow)
			_leaf_last_theta[k] = theta
			_leaf_last_shadow[k] = with_shadow


func _build_sheet_mesh(display: MeshInstance2D, theta: float, with_shadow: bool) -> void:
	var ns1 := SLICES + 1
	var nv1 := ROWS + 1
	var points := PackedVector3Array()
	points.resize(ns1 * nv1)

	# Original bend envelope: rises smoothly, peaks at upright, falls to flat.
	# No lag limits and no camera offset: this is the same geometry/motion as the
	# earlier smooth version.
	var envelope := maxf(sin(theta), 0.0)
	var amplitude := bend_amount * pow(envelope, bend_power)
	var skew_term := skew_amount * sin(theta)
	var step := 1.0 / float(SLICES)

	# Integrate a strip of little rigid cross-sections.  Each row (v) has its
	# own slightly different bend and twist, so the four corners lift unevenly.
	for j in range(nv1):
		var v := float(j) / float(ROWS)
		var centred_v := v - 0.5
		var twist_factor := 1.0 + twist_amount * centred_v
		var skew_offset := skew_term * centred_v
		var row_start := j * ns1
		var x := 0.0
		var z := 0.0
		var y := centred_v * DISPLAY_H
		points[row_start] = Vector3(0.0, y, 0.0)
		var previous_phi := clampf(
			theta - amplitude * _bend_profile(0.0) * twist_factor + skew_offset,
			0.0, PI
		)
		for i in range(1, ns1):
			var s := float(i) / float(SLICES)
			var phi := clampf(
				theta - amplitude * _bend_profile(s) * twist_factor + skew_offset,
				0.0, PI
			)
			x += 0.5 * (cos(previous_phi) + cos(phi)) * step * DISPLAY_W
			z += 0.5 * (sin(previous_phi) + sin(phi)) * step * DISPLAY_W
			points[row_start + i] = Vector3(x, y, z)
			previous_phi = phi

	# Surface normals from the grid itself.  They drive the painted light on
	# the sheet and tell us which printed side faces the top-down camera.
	var normals := PackedVector3Array()
	normals.resize(ns1 * nv1)
	for j in range(nv1):
		var j0 := maxi(j - 1, 0)
		var j1 := mini(j + 1, ROWS)
		for i in range(ns1):
			var i0 := maxi(i - 1, 0)
			var i1 := mini(i + 1, SLICES)
			var along_s := points[j * ns1 + i1] - points[j * ns1 + i0]
			var along_v := points[j1 * ns1 + i] - points[j0 * ns1 + i]
			var normal := along_s.cross(along_v)
			if normal.length_squared() < 0.000000001:
				normal = Vector3(0.0, 0.0, 1.0)
			else:
				normal = normal.normalized()
			normals[j * ns1 + i] = normal

	# DISPLAY-ONLY FIX: choose ONE dominant printed side for the whole sheet.
	# The original geometry can curl across vertical: one narrow band would face
	# the front while the rest faces the back.  Painting the side per cell made
	# an ugly seam there.  Instead compare the net facing of the surface and
	# paint every cell from the same side, like letting the dominant layer
	# occlude the other.  Geometry, timing, camera and lighting are untouched.
	var net_facing := 0.0
	for normal in normals:
		net_facing += normal.z
	var front_side := net_facing >= 0.0

	# Vertex shading is computed once per grid vertex.
	var vertex_colors := PackedColorArray()
	vertex_colors.resize(ns1 * nv1)
	for index in range(points.size()):
		var normal := normals[index]
		if normal.z < 0.0:
			normal = -normal  # the side facing the camera is the lit side
		var lambert := maxf(normal.dot(_light), 0.0)
		var shade := REST_SHADE * (AMBIENT + DIFFUSE * lambert) / _flat_denominator
		shade = clampf(shade, 0.44, 0.995)
		vertex_colors[index] = Color(shade, shade, shade, 1.0)

	# Painter-order cells from low to high, so raised (nearer) parts cover the
	# lower parts if the curl ever folds back over itself.
	var cells: Array = []
	for j in range(ROWS):
		for i in range(SLICES):
			var a := j * ns1 + i
			var b := a + 1
			var c := a + ns1 + 1
			var d := a + ns1
			var depth := points[a].z + points[b].z + points[c].z + points[d].z
			cells.append([depth, i, j, a, b, c, d])
	cells.sort_custom(func(first: Array, second: Array) -> bool: return first[0] > second[0])

	var vertices := PackedVector2Array()
	var uvs := PackedVector2Array()
	var colors := PackedColorArray()
	var shadow_vertices := PackedVector2Array()
	var shadow_uvs := PackedVector2Array()
	var shadow_colors := PackedColorArray()
	# Directional shadow projection onto the table plane.
	var shadow_dx := _light.x / _light.z
	var shadow_dy := _light.y / _light.z
	var shadow_height := DISPLAY_H * 0.58
	var shadow_tint := Color(0.105, 0.068, 0.045, 1.0)

	for cell in cells:
		var a: int = cell[3]
		var b: int = cell[4]
		var c: int = cell[5]
		var d: int = cell[6]
		var ordered := [a, b, c, a, c, d]

		if with_shadow:
			# The whole sheet casts the shadow, including the layer currently
			# hidden from the camera, so the shadow stays smooth and continuous.
			for grid_index in ordered:
				var p := points[grid_index]
				var s := float(grid_index % ns1) / float(SLICES)
				var v := float(grid_index / ns1) / float(ROWS)
				shadow_vertices.append(Vector2(
					BOOK_CENTER.x + p.x - p.z * shadow_dx,
					BOOK_CENTER.y + p.y - p.z * shadow_dy
				))
				shadow_uvs.append(Vector2(s, v))
				var height_factor := smoothstep(0.0, shadow_height, p.z)
				var alpha := cast_shadow_strength * height_factor
				shadow_colors.append(Color(shadow_tint.r, shadow_tint.g, shadow_tint.b, alpha))

		# LAYER OCCLUSION, DISPLAY ONLY: paint just the dominant-facing layer.
		# The other-facing band is hidden behind it instead of showing a strip
		# of different artwork.  Points right on the upright crest (|facing|≈0)
		# are kept so the layer boundary stays closed and smooth.
		var facing := normals[a].z + normals[b].z + normals[c].z + normals[d].z
		if front_side:
			if facing < -0.002:
				continue
		else:
			if facing > 0.002:
				continue

		# One printed side for the entire visible sheet, decided by net facing.
		var is_front := front_side
		for grid_index in ordered:
			var s := float(grid_index % ns1) / float(SLICES)
			var v := float(grid_index / ns1) / float(ROWS)
			vertices.append(_project(points[grid_index]))
			# RGB is the per-vertex light. Alpha is a side switch consumed by
			# page_surface.gdshader: 1 = right/front page, 0 = left/back page.
			var shade := vertex_colors[grid_index]
			colors.append(Color(shade.r, shade.g, shade.b, 1.0 if is_front else 0.0))
			# (s, v) only. The shader maps it to the right or left half of the
			# live SubViewport texture(s), so no atlas or offline split is needed.
			uvs.append(Vector2(s, v))

	var leaf_arrays := []
	leaf_arrays.resize(Mesh.ARRAY_MAX)
	leaf_arrays[Mesh.ARRAY_VERTEX] = vertices
	leaf_arrays[Mesh.ARRAY_TEX_UV] = uvs
	leaf_arrays[Mesh.ARRAY_COLOR] = colors
	var leaf_mesh := display.mesh as ArrayMesh
	leaf_mesh.clear_surfaces()
	leaf_mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, leaf_arrays)

	if with_shadow and cast_shadow_strength > 0.0 and envelope > 0.0001:
		var shadow_arrays := []
		shadow_arrays.resize(Mesh.ARRAY_MAX)
		shadow_arrays[Mesh.ARRAY_VERTEX] = shadow_vertices
		shadow_arrays[Mesh.ARRAY_TEX_UV] = shadow_uvs
		shadow_arrays[Mesh.ARRAY_COLOR] = shadow_colors
		var shadow_mesh := _shadow_display.mesh as ArrayMesh
		shadow_mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, shadow_arrays)


# ---------------------------------------------------------------------------
# Buttons: inline theme so the scene opens and runs with no extra setup.
# ---------------------------------------------------------------------------

func _button_font(weight: float) -> FontVariation:
	var font := FontVariation.new()
	font.base_font = load("res://场景(C#)/地图/book_flip/assets/fonts/NotoSerifSC-VF.ttf") as FontFile
	font.variation_opentype = {"wght": weight}
	return font


func _button_style(
	background: Color,
	border: Color,
	border_width: int,
	shadow_color: Color,
	shadow_size: int,
	shadow_offset: Vector2
) -> StyleBoxFlat:
	var style := StyleBoxFlat.new()
	style.bg_color = background
	style.border_color = border
	style.set_border_width_all(border_width)
	style.set_corner_radius_all(28)
	style.corner_detail = 10
	style.anti_aliasing = true
	style.shadow_color = shadow_color
	style.shadow_size = shadow_size
	style.shadow_offset = shadow_offset
	style.content_margin_left = 46.0
	style.content_margin_right = 46.0
	style.content_margin_top = 14.0
	style.content_margin_bottom = 16.0
	return style


func _setup_buttons() -> void:
	var font := _button_font(650.0)
	var normal := _button_style(
		Color("#214f52"), Color("#d3b070"), 2,
		Color(0.10, 0.07, 0.04, 0.32), 8, Vector2(0, 5)
	)
	var hover := _button_style(
		Color("#2d6566"), Color("#f1d18d"), 2,
		Color(0.10, 0.07, 0.04, 0.36), 10, Vector2(0, 6)
	)
	var pressed := _button_style(
		Color("#173b3e"), Color("#bf9a5b"), 2,
		Color(0.08, 0.055, 0.035, 0.25), 4, Vector2(0, 2)
	)
	var disabled := _button_style(
		Color(0.16, 0.23, 0.22, 0.43), Color(0.72, 0.65, 0.52, 0.40), 2,
		Color(0.08, 0.06, 0.04, 0.10), 4, Vector2(0, 2)
	)
	disabled.content_margin_top = 15.0  # keeps the label optically centred with no raised shadow
	var focus := StyleBoxFlat.new()
	focus.bg_color = Color(0, 0, 0, 0)
	focus.border_color = Color("#ffe2a2")
	focus.set_border_width_all(3)
	focus.set_corner_radius_all(30)
	focus.corner_detail = 10
	focus.anti_aliasing = true

	for button in [_previous_button, _next_button]:
		button.add_theme_stylebox_override("normal", normal)
		button.add_theme_stylebox_override("hover", hover)
		button.add_theme_stylebox_override("pressed", pressed)
		button.add_theme_stylebox_override("disabled", disabled)
		button.add_theme_stylebox_override("focus", focus)
		button.add_theme_font_override("font", font)
		button.add_theme_font_size_override("font_size", 34)
		button.add_theme_color_override("font_color", Color("#f7ebcf"))
		button.add_theme_color_override("font_hover_color", Color("#fff6df"))
		button.add_theme_color_override("font_pressed_color", Color("#ecd7ac"))
		button.add_theme_color_override("font_focus_color", Color("#f7ebcf"))
		button.add_theme_color_override("font_hover_pressed_color", Color("#ecd7ac"))
		button.add_theme_color_override("font_disabled_color", Color(0.80, 0.74, 0.64, 0.62))
		button.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
