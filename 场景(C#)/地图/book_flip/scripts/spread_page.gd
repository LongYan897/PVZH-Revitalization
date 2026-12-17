extends Control
class_name SpreadPage
## Root script of one editable 1920×1080 open-spread UI page.
##
## Open pages/spread_01.tscn (or another page scene) in the editor to edit:
##   PageArt      – the raw 1080p spread texture
##   PageFrame    – optional transparent frame overlay
##   EffectLayer  – add any nodes here (Controls, Particles, lights, shaders…)
## All three are ordinary scene nodes, not runtime-generated resources.
##
## PageContainer collects its SpreadPage children in scene-tree order, moves
## them into SubViewports when the game starts, and hides the editor container.

@export var display_name: String = ""

@onready var page_art: TextureRect = $PageArt
@onready var page_frame: TextureRect = $PageFrame
@onready var effect_layer: Control = $EffectLayer
