extends Control
class_name PageContainer
## Editor-visible page workspace that becomes the runtime SubViewport rig.
##
## Put SpreadPage scenes as direct children in the editor (order = page order):
##
##   PageContainer (Control, placed to the right of the book in the editor)
##   ├─ Spread01_Camp     instance of pages/spread_01.tscn
##   ├─ Spread02_Islands  instance of pages/spread_02.tscn
##   └─ Spread03_Fortress instance of pages/spread_03.tscn
##
## Each child is a complete 1920×1080 interface you can edit in the editor.
## At runtime _ready():
##   1. every SpreadPage child is reparented, in order, into its own 1920×1080
##      SubViewport (so its rendered texture is available to the book meshes);
##   2. the PageContainer itself is hidden — the editor workspace never shows
##      over the game;
##   3. the book samples the left/right halves of those ViewportTextures.
##
## Add another page scene under PageContainer in the editor and the book grows
## one more pair of logical pages plus one turning leaf automatically.

@export var update_mode: SubViewport.UpdateMode = SubViewport.UPDATE_ALWAYS

const SPREAD_SIZE := Vector2i(1920, 1080)
const HALF_WIDTH := 960

var viewports: Array[SubViewport] = []
var pages: Array[SpreadPage] = []
var _viewports_root: Node
var _activated: bool = false


func _ready() -> void:
	_activate_pages()


func _activate_pages() -> void:
	if _activated:
		return
	_activated = true

	var source_pages: Array[SpreadPage] = []
	for child in get_children():
		if child is SpreadPage:
			source_pages.append(child as SpreadPage)
	if source_pages.is_empty():
		push_warning("PageContainer: add SpreadPage scene instances as children to define pages")

	_viewports_root = Node.new()
	_viewports_root.name = "Viewports"
	add_child(_viewports_root)

	# Editor-only workspace is never drawn in the running game.  Its children
	# are about to leave this canvas and live inside SubViewports instead.
	hide()

	for i in range(source_pages.size()):
		var page := source_pages[i]
		var viewport := SubViewport.new()
		viewport.name = "SpreadViewport%02d" % (i + 1)
		viewport.size = SPREAD_SIZE
		viewport.transparent_bg = false
		viewport.disable_3d = true
		# Forwarded page input should reach both Controls and physics picking
		# (Area2D HitBoxes such as LevelPoint inside a page scene).
		viewport.gui_disable_input = false
		viewport.handle_input_locally = true
		viewport.physics_object_picking = true
		viewport.render_target_clear_mode = SubViewport.CLEAR_MODE_ALWAYS
		_viewports_root.add_child(viewport)

		# Move the actual edited scene node (not a copy) into the SubViewport.
		# keep_global_transform = false: the page's local 0,0 becomes the
		# SubViewport's 0,0 regardless of where the editor workspace was placed.
		page.reparent(viewport, false)
		page.position = Vector2.ZERO
		page.size = Vector2(SPREAD_SIZE)
		viewport.render_target_update_mode = update_mode

		viewports.append(viewport)
		pages.append(page)


func get_spread_count() -> int:
	return viewports.size()


func get_page_count() -> int:
	return viewports.size() * 2


func get_spread_viewport(index: int) -> SubViewport:
	return viewports[index]


func get_viewport_texture(index: int) -> Texture2D:
	return viewports[index].get_texture()


func get_viewport_textures() -> Array[Texture2D]:
	var textures: Array[Texture2D] = []
	for viewport in viewports:
		textures.append(viewport.get_texture())
	return textures


func refresh_spread(index: int) -> void:
	"""Use after changing visible page nodes at runtime (only needed if static)."""
	if index >= 0 and index < viewports.size():
		viewports[index].render_target_update_mode = SubViewport.UPDATE_ALWAYS
