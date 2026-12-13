extends RefCounted
## Shared visual language for the live-scene main menu and its dialogs.

const CYAN := Color(0.28, 0.88, 1.0)
const TEXT := Color(0.90, 0.97, 1.0)
const MUTED := Color(0.48, 0.65, 0.74)
const DANGER := Color(1.0, 0.34, 0.27)


static func style_box(
	background: Color, border: Color, border_width: int = 1, radius: int = 6
) -> StyleBoxFlat:
	var box := StyleBoxFlat.new()
	box.bg_color = background
	box.border_color = border
	box.set_border_width_all(border_width)
	box.set_corner_radius_all(radius)
	box.content_margin_left = 18.0
	box.content_margin_right = 18.0
	box.content_margin_top = 10.0
	box.content_margin_bottom = 10.0
	return box


static func make_button(
	text: String, accent: Color = CYAN, primary: bool = false, font_size: int = 20
) -> Button:
	var button := Button.new()
	button.text = text
	button.custom_minimum_size = Vector2(0.0, 52.0)
	button.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	button.add_theme_font_size_override("font_size", font_size)
	button.add_theme_color_override("font_color", TEXT)
	button.add_theme_color_override("font_hover_color", Color.WHITE)
	button.add_theme_color_override("font_pressed_color", Color.WHITE)
	button.add_theme_color_override("font_focus_color", Color.WHITE)

	var normal_background := Color(0.018, 0.038, 0.062, 0.92)
	var normal_border := Color(0.17, 0.32, 0.40, 0.85)
	if primary:
		normal_background = Color(accent.r * 0.18, accent.g * 0.18, accent.b * 0.18, 0.96)
		normal_border = accent
	button.add_theme_stylebox_override(
		"normal", style_box(normal_background, normal_border, 2 if primary else 1)
	)
	button.add_theme_stylebox_override(
		"hover",
		style_box(Color(accent.r * 0.26, accent.g * 0.26, accent.b * 0.26, 0.98), accent, 2)
	)
	button.add_theme_stylebox_override(
		"pressed",
		style_box(Color(accent.r * 0.38, accent.g * 0.38, accent.b * 0.38, 1.0), accent, 2)
	)
	button.add_theme_stylebox_override(
		"focus", style_box(Color(0, 0, 0, 0), Color(accent, 0.75), 2)
	)
	button.add_theme_stylebox_override(
		"disabled", style_box(Color(0.02, 0.025, 0.035, 0.8), Color(0.12, 0.15, 0.18))
	)
	return button
