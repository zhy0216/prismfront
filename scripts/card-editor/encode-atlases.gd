extends SceneTree

# Preserve atlas dimensions and the same four-pixel inset used by the game.
func _init() -> void:
	var args := OS.get_cmdline_user_args()
	var output := args[0]
	for i in range(1, args.size()):
		var atlas := args[i]
		var image := Image.load_from_file(ProjectSettings.globalize_path("res://assets/cards/" + atlas + ".png"))
		if image == null or image.save_webp(output.path_join(atlas + ".webp"), true, 0.85) != OK:
			printerr("无法转换卡牌图集 ", atlas)
			quit(1)
			return
	quit()
