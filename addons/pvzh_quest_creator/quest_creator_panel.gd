@tool
extends ScrollContainer

const QUESTS_JSON_PATH := "res://数据(C#)/quests.json"
const CS_SCRIPT_ROOT := "res://脚本(C#)/任务/实例任务/"

var editor_plugin: EditorPlugin
var root: VBoxContainer

var key_name_edit: LineEdit
var title_edit: LineEdit
var flavor_edit: TextEdit

var camp_option: OptionButton
var type_option: OptionButton
var rank_spin: SpinBox
var id_edit: LineEdit

var hero_col: VBoxContainer
var hero_edit: LineEdit

var reward_rows: VBoxContainer

var status_label: Label

const CAMPS := ["无", "植物", "僵尸"]
const TYPES := ["普通", "日常", "活动", "教程", "英雄", "特殊"]
const REWARD_TYPES := ["宝石", "火花", "票券", "卡牌", "英雄", "任务", "卡包"]
const REWARD_TYPE_KEYS := ["Gem", "Spark", "Ticket", "Card", "Hero", "Quest", "Pack"]
const MAX_REWARDS := 2

func _ready() -> void:
	horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	size_flags_horizontal = Control.SIZE_EXPAND_FILL
	size_flags_vertical = Control.SIZE_EXPAND_FILL

	root = VBoxContainer.new()
	root.custom_minimum_size = Vector2(300, 0)
	root.add_theme_constant_override("separation", 6)
	root.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	add_child(root)

	var title := Label.new()
	title.text = "PVZH 任务创建"
	title.add_theme_font_size_override("font_size", 18)
	root.add_child(title)

	_add_section("基本信息", false)

	_add_label("类名")
	key_name_edit = LineEdit.new()
	key_name_edit.placeholder_text = "例如 DamageAndKillQuest"
	root.add_child(key_name_edit)

	_add_label("名称")
	title_edit = LineEdit.new()
	title_edit.placeholder_text = "例如 造成伤害并击杀单位"
	root.add_child(title_edit)

	_add_label("特别描述")
	flavor_edit = TextEdit.new()
	flavor_edit.custom_minimum_size = Vector2(0, 40)
	root.add_child(flavor_edit)

	_add_section("分类")

	var row_cat := HBoxContainer.new()
	row_cat.add_theme_constant_override("separation", 6)
	root.add_child(row_cat)

	var col_camp := VBoxContainer.new()
	col_camp.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row_cat.add_child(col_camp)
	_add_label_to(col_camp, "阵营")
	camp_option = OptionButton.new()
	for c in CAMPS:
		camp_option.add_item(c)
	col_camp.add_child(camp_option)

	var col_type := VBoxContainer.new()
	col_type.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row_cat.add_child(col_type)
	_add_label_to(col_type, "类型")
	type_option = OptionButton.new()
	for t in TYPES:
		type_option.add_item(t)
	type_option.item_selected.connect(_on_type_changed)
	col_type.add_child(type_option)

	hero_col = VBoxContainer.new()
	hero_col.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row_cat.add_child(hero_col)
	_add_label_to(hero_col, "英雄名称")
	hero_edit = LineEdit.new()
	hero_edit.placeholder_text = "HeroQuest 的 Hero 键"
	hero_col.add_child(hero_edit)

	var row_id := HBoxContainer.new()
	row_id.add_theme_constant_override("separation", 6)
	root.add_child(row_id)

	var col_rank := VBoxContainer.new()
	col_rank.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row_id.add_child(col_rank)
	_add_label_to(col_rank, "等级")
	rank_spin = SpinBox.new()
	rank_spin.min_value = 1
	rank_spin.max_value = 50
	col_rank.add_child(rank_spin)

	var col_qid := VBoxContainer.new()
	col_qid.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row_id.add_child(col_qid)
	_add_label_to(col_qid, "任务Id")
	id_edit = LineEdit.new()
	id_edit.placeholder_text = "重复会自动改用靠后的空闲 Id"
	col_qid.add_child(id_edit)

	_add_section("奖励")

	_add_label("结构化奖励")
	reward_rows = VBoxContainer.new()
	reward_rows.add_theme_constant_override("separation", 4)
	root.add_child(reward_rows)

	var add_reward_btn := Button.new()
	add_reward_btn.text = "+ 添加奖励"
	add_reward_btn.pressed.connect(_add_reward_row)
	root.add_child(add_reward_btn)

	_add_section("创建")

	var button_row := HBoxContainer.new()
	button_row.add_theme_constant_override("separation", 8)
	root.add_child(button_row)

	var create_btn := Button.new()
	create_btn.text = "创建并写入 quests.json"
	create_btn.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	create_btn.pressed.connect(_create)
	button_row.add_child(create_btn)

	var clear_btn := Button.new()
	clear_btn.text = "清空"
	clear_btn.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	clear_btn.pressed.connect(_clear_all)
	button_row.add_child(clear_btn)

	status_label = Label.new()
	status_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	root.add_child(status_label)

	_on_type_changed(type_option.selected)

func _add_section(text: String, with_sep: bool = true) -> void:
	if with_sep:
		var sep := HSeparator.new()
		root.add_child(sep)
	var l := Label.new()
	l.text = text
	l.add_theme_font_size_override("font_size", 15)
	l.add_theme_color_override("font_color", Color(0.75, 0.85, 1.0))
	root.add_child(l)

func _add_label(text: String) -> void:
	_add_label_to(root, text)

func _add_label_to(parent: Node, text: String) -> void:
	var label := Label.new()
	label.text = text
	parent.add_child(label)

func _on_type_changed(_index: int) -> void:
	var t: String = str(type_option.get_item_text(type_option.selected))
	if t == "英雄":
		rank_spin.value = 50
		rank_spin.editable = false
		hero_col.visible = true
	elif t == "活动":
		rank_spin.value = 25
		rank_spin.editable = false
		hero_col.visible = false
	else:
		rank_spin.editable = true
		hero_col.visible = false

func _add_reward_row() -> void:
	if reward_rows.get_child_count() >= MAX_REWARDS:
		_show_error("最多只能添加 %d 个奖励" % MAX_REWARDS)
		return

	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 4)

	var type_opt := OptionButton.new()
	type_opt.name = "TypeOpt"
	type_opt.custom_minimum_size = Vector2(72, 0)
	for t in REWARD_TYPES:
		type_opt.add_item(t)
	row.add_child(type_opt)

	var amount_spin := SpinBox.new()
	amount_spin.name = "AmountSpin"
	amount_spin.min_value = 1
	amount_spin.max_value = 9999
	amount_spin.custom_minimum_size = Vector2(72, 0)
	row.add_child(amount_spin)

	var title_edit := LineEdit.new()
	title_edit.name = "TitleEdit"
	title_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	title_edit.placeholder_text = "卡牌/英雄/任务/卡包名称"
	row.add_child(title_edit)

	var del_btn := Button.new()
	del_btn.text = "×"
	del_btn.pressed.connect(func():
		if is_instance_valid(row):
			reward_rows.remove_child(row)
			row.queue_free()
	)
	row.add_child(del_btn)

	type_opt.item_selected.connect(func(_i): _update_reward_row_state(row))

	reward_rows.add_child(row)
	_update_reward_row_state(row)

func _update_reward_row_state(row: Node) -> void:
	var type_opt = row.get_node_or_null("TypeOpt")
	var amount_spin = row.get_node_or_null("AmountSpin")
	var title_edit = row.get_node_or_null("TitleEdit")
	if type_opt == null:
		return
	var t: String = str(type_opt.get_item_text(type_opt.selected))
	var needs_title: bool = (t == "卡牌" or t == "英雄" or t == "任务" or t == "卡包")
	var needs_amount: bool = (t != "英雄" and t != "任务" and t != "卡包")
	if amount_spin != null:
		amount_spin.editable = needs_amount
		if not needs_amount:
			amount_spin.value = 1
	if title_edit != null:
		title_edit.editable = needs_title
		if not needs_title:
			title_edit.text = ""

func _collect_rewards() -> Array:
	var arr: Array = []
	for row in reward_rows.get_children():
		var type_opt = row.get_node_or_null("TypeOpt")
		var amount_spin = row.get_node_or_null("AmountSpin")
		var title_edit = row.get_node_or_null("TitleEdit")
		if type_opt == null:
			continue
		var idx: int = type_opt.selected
		if idx < 0 or idx >= REWARD_TYPE_KEYS.size():
			continue
		var key: String = REWARD_TYPE_KEYS[idx]
		var entry := {}
		entry["Type"] = key
		if key == "Hero" or key == "Quest" or key == "Pack":
			entry["Amount"] = 1
		else:
			entry["Amount"] = int(amount_spin.value) if amount_spin != null else 1
		if key == "Card" or key == "Hero" or key == "Quest" or key == "Pack":
			var title_text: String = str(title_edit.text).strip_edges() if title_edit != null else ""
			entry["Title"] = title_text
		arr.append(entry)
	return arr

func _create() -> void:
	if reward_rows.get_child_count() > MAX_REWARDS:
		_show_error("最多只能添加 %d 个奖励" % MAX_REWARDS)
		return

	var raw := key_name_edit.text.strip_edges()
	if raw.is_empty():
		_show_error("请输入类名")
		return
	var clean := _sanitize(raw)
	if clean.is_empty():
		_show_error("类名包含无效字符")
		return

	var entry := _build_entry(clean)
	var final_id := _save_to_quests(clean, entry)
	_print_entry(clean, entry)

	var cs_path := _create_csharp_script(clean)

	if editor_plugin:
		editor_plugin.get_editor_interface().get_resource_filesystem().scan()

	if cs_path.is_empty():
		_show_success("已写入 quests.json：%s Id=%d" % [clean, final_id])
	else:
		_show_success("已写入 quests.json：%s Id=%d\n已创建 C# 脚本：%s" % [clean, final_id, cs_path])

func _build_entry(clean: String) -> Dictionary:
	var entry := {}
	entry["%s.Title" % clean] = title_edit.text
	entry["%s.Flavor" % clean] = flavor_edit.text

	var camp_text: String = str(camp_option.get_item_text(camp_option.selected))
	if camp_text != "无":
		entry["%s.Camp" % clean] = camp_text

	var type_text: String = str(type_option.get_item_text(type_option.selected))
	entry["%s.Type" % clean] = type_text
	entry["%s.Rank" % clean] = int(rank_spin.value)

	if type_text == "英雄":
		var hn: String = str(hero_edit.text).strip_edges()
		if not hn.is_empty():
			entry["%s.Hero" % clean] = hn

	var rewards := _collect_rewards()
	if not rewards.is_empty():
		entry["%s.Rewards" % clean] = rewards

	entry["%s.Id" % clean] = id_edit.text.to_int()
	return entry

func _load_quests_json() -> Dictionary:
	if not FileAccess.file_exists(QUESTS_JSON_PATH):
		return {}
	var f := FileAccess.open(QUESTS_JSON_PATH, FileAccess.READ)
	if f == null:
		return {}
	var txt := f.get_as_text()
	f.close()
	var parsed = JSON.parse_string(txt)
	if parsed is Dictionary:
		return parsed
	return {}

func _collect_existing_ids(data: Dictionary) -> Dictionary:
	var ids := {}
	for k in data.keys():
		if str(k).ends_with(".Id"):
			var v = data[k]
			if v is float or v is int:
				ids[int(v)] = true
	return ids

func _resolve_unique_id(data: Dictionary, desired: int) -> int:
	var ids := _collect_existing_ids(data)
	if not ids.has(desired):
		return desired
	var max_id := 0
	for id in ids.keys():
		if id > max_id:
			max_id = id
	var candidate := max_id + 1
	while ids.has(candidate):
		candidate += 1
	return candidate

func _save_to_quests(clean: String, entry: Dictionary) -> int:
	var data := _load_quests_json()
	var desired := int(entry.get("%s.Id" % clean, 0))
	var final_id := _resolve_unique_id(data, desired)
	entry["%s.Id" % clean] = final_id

	for k in entry.keys():
		data[k] = entry[k]

	var dir := QUESTS_JSON_PATH.get_base_dir()
	if not DirAccess.dir_exists_absolute(dir):
		DirAccess.make_dir_recursive_absolute(dir)

	var f := FileAccess.open(QUESTS_JSON_PATH, FileAccess.WRITE)
	if f == null:
		_show_error("无法写入：%s" % QUESTS_JSON_PATH)
		return final_id
	f.store_string(JSON.stringify(data, "\t"))
	f.close()
	return final_id

func _print_entry(clean: String, entry: Dictionary) -> void:
	print("===== quests.json ：%s =====" % clean)
	for k in entry.keys():
		var v = entry[k]
		if v is Array:
			print("\"%s\": %s" % [k, JSON.stringify(v)])
		elif v is bool:
			print("\"%s\": %s" % [k, "true" if v else "false"])
		elif v is String:
			print("\"%s\": \"%s\"" % [k, v])
		else:
			print("\"%s\": %s" % [k, str(v)])
	print("=====================================")

func _clear_all() -> void:
	key_name_edit.text = ""
	title_edit.text = ""
	flavor_edit.text = ""
	camp_option.select(0)
	type_option.select(0)
	rank_spin.value = 1
	rank_spin.editable = true
	id_edit.text = ""
	hero_edit.text = ""
	for c in reward_rows.get_children():
		reward_rows.remove_child(c)
		c.queue_free()
	status_label.text = ""

func _create_csharp_script(clean: String) -> String:
	var _class_name := _to_cs__class_name(clean)
	var folder_name := _sanitize(title_edit.text.strip_edges())
	if folder_name.is_empty():
		folder_name = _class_name
	var dir := CS_SCRIPT_ROOT + folder_name + "/"
	var path := dir + _class_name + ".cs"
	if FileAccess.file_exists(path):
		return path
	if not DirAccess.dir_exists_absolute(dir):
		DirAccess.make_dir_recursive_absolute(dir)
	var is_hero := _is_hero_quest()
	var base_class := "HeroQuest" if is_hero else "Quest"
	var content := _build_cs_template(_class_name, base_class)
	var f := FileAccess.open(path, FileAccess.WRITE)
	if f == null:
		push_error("[PVZH-Quest] 无法创建 C# 脚本：" + path)
		return ""
	f.store_string(content)
	f.close()
	return path

func _is_hero_quest() -> bool:
	var t: String = str(type_option.get_item_text(type_option.selected))
	return t == "英雄"

func _build_cs_template(_class_name: String, base_class: String) -> String:
	return """using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Card;
using Variable;

namespace Quest;

public class %s : %s
{
    public %s() : base()
    {
    }
}
""" % [_class_name, base_class, _class_name]

func _to_cs__class_name(raw: String) -> String:
	var result := ""
	for ch in raw:
		var code := ch.unicode_at(0)
		if (code >= 65 and code <= 90) or (code >= 97 and code <= 122) or (code >= 48 and code <= 57) or ch == "_":
			result += ch
		else:
			result += "_"
	if result.replace("_", "").is_empty():
		return "NewQuest"
	if result[0] >= "0" and result[0] <= "9":
		result = "_" + result
	return result


func _sanitize(value: String) -> String:
	var result := ""
	for ch in value:
		if ch in "\\/:*?\"<>|\n\r\t":
			continue
		result += ch
	return result.strip_edges()

func _show_error(message: String) -> void:
	status_label.text = message
	status_label.modulate = Color(1.0, 0.45, 0.35)
	push_error("[PVZH-Quest] " + message)

func _show_success(message: String) -> void:
	status_label.text = message
	status_label.modulate = Color(0.45, 1.0, 0.55)
	print("[PVZH-Quest] " + message)
