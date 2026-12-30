using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Art;

namespace Lokr.Studio
{
	/// <summary>The art module's words: each ArtNote and animation name in the language in use, through StudioText (keys art.*). A note is a piece of a sentence (lower case first, no full stop), so StudioText.Sentence shows it alone.</summary>
	public static class ArtWords
	{
		/// <summary>A note in the language in use, as a piece of a sentence.</summary>
		public static string Text(ArtNote n)
		{
			switch (n.Code)
			{
				case ArtCode.SourceMissing:
					return StudioText.Get("art.source_missing", ("file", n.File));
				case ArtCode.NoArt:
					return StudioText.Get("art.no_art", ("file", n.File));
				case ArtCode.SourceIsDestination:
					return StudioText.Get("art.source_is_destination", ("folder", n.Value("folder")));
				case ArtCode.FileUnreadable:
					return StudioText.Get("art.file_unreadable", ("file", n.File), ("why", n.Value("why")));
				case ArtCode.StandMissing:
					return StudioText.Get("art.stand_missing");
				case ArtCode.FramesTooBig:
					return StudioText.Get("art.frames_too_big", ("width", n.Value("width")), ("height", n.Value("height")), ("most", n.Value("most")));
				case ArtCode.AtlasMayOverflow:
					return StudioText.Get("art.atlas_may_overflow", ("count", n.Value("count")), ("most", n.Value("most")));
				case ArtCode.ScaledToFit:
					return StudioText.Get("art.scaled_to_fit", ("percent", n.Value("percent")), ("most", n.Value("most")), ("height", n.Value("height")));
				case ArtCode.ScaledForDetail:
					return StudioText.Get("art.scaled_for_detail", ("percent", n.Value("percent")), ("height", n.Value("height")));
				case ArtCode.AliasUsed:
					return StudioText.Get("art.alias_used", ("file", n.File), ("artist", n.Value("artist")), ("animation", Animation(n.Value("animation"))));
				case ArtCode.NotPlayed:
					return StudioText.Get("art.not_played", ("file", n.File), ("artist", n.Value("artist")), ("animation", Animation(n.Value("animation"))));
				case ArtCode.RoleGone:
					return StudioText.Get("art.role_gone", ("artist", n.Value("artist")), ("animations", StudioText.List(n.Value("animations").Split(',').Where(a => a.Length > 0).Select(Animation))));
				case ArtCode.DuplicateAnimation:
					return StudioText.Get("art.duplicate_animation", ("animation", Animation(n.Value("animation"))), ("first_artist", n.Value("first_artist")), ("first_file", n.Value("first_file")), ("artist", n.Value("artist")), ("file", n.File));
				case ArtCode.SceneUsed:
					return StudioText.Get("art.scene_used", ("file", n.File), ("scene", n.Value("scene")), ("first", n.Value("first")), ("last", n.Value("last")), ("animation", Animation(n.Value("animation"))));
				case ArtCode.SceneLayer:
					return StudioText.Get("art.scene_layer", ("file", n.File), ("layer", n.Layer), ("scene", n.Value("scene")));
				case ArtCode.CanvasSizeDiffers:
					return StudioText.Get("art.canvas_size_differs", ("file", n.File), ("width", n.Value("width")), ("height", n.Value("height")), ("first_file", n.Value("first_file")), ("first_width", n.Value("first_width")), ("first_height", n.Value("first_height")));
				case ArtCode.FrameSizeDiffers:
					return StudioText.Get("art.frame_size_differs", ("file", n.File), ("frame", n.Value("frame")), ("animation", Animation(n.Value("animation"))), ("width", n.Value("width")), ("height", n.Value("height")), ("first_width", n.Value("first_width")), ("first_height", n.Value("first_height")));
				case ArtCode.FrameGap:
					return StudioText.Get("art.frame_gap", ("file", n.File), ("frame", n.Value("frame")), ("animation", Animation(n.Value("animation"))));
				case ArtCode.FrameTwice:
					return StudioText.Get("art.frame_twice", ("file", n.File), ("frame", n.Value("frame")), ("animation", Animation(n.Value("animation"))));
				case ArtCode.AllEmpty:
					return StudioText.Get("art.all_empty");
				case ArtCode.OwnFps:
					return StudioText.Get("art.own_fps", ("animation", Animation(n.Value("animation"))), ("fps", n.Value("fps")), ("unit_fps", n.Value("unit_fps")));
				case ArtCode.PivotFromStand:
					return StudioText.Get("art.pivot_from_stand", ("x", n.Value("x")), ("y", n.Value("y")));
				case ArtCode.PivotFromSlice:
					return StudioText.Get("art.pivot_from_slice", ("file", n.File), ("slice", n.Value("slice")), ("x", n.Value("x")), ("y", n.Value("y")));
				case ArtCode.PixelArtFilter:
					return StudioText.Get("art.pixel_art_filter");
				case ArtCode.AnimationRemoved:
					return StudioText.Get("art.animation_removed", ("animation", Animation(n.Value("animation"))));
				case ArtCode.EventsDropped:
					return StudioText.Get("art.events_dropped", ("animation", Animation(n.Value("animation"))), ("event", n.Value("event")), ("frames", n.Value("frames")), ("file", n.File));
				case ArtCode.EventsMoved:
					return StudioText.Get("art.events_moved", ("animation", Animation(n.Value("animation"))), ("event", FlipbookWords.Event(n.Value("event"))), ("frames", n.Value("frames")), ("frame", n.Value("frame")));
				case ArtCode.PointFromSlice:
					return StudioText.Get("art.point_from_slice", ("file", n.File), ("slice", n.Value("slice")), ("point", FlipbookWords.Point(n.Value("point"))));
				case ArtCode.ShadowDrawn:
					return StudioText.Get("art.shadow_drawn");
				case ArtCode.FeetLinedUp:
					return StudioText.Plural("art.feet_lined_up", int.TryParse(n.Value("count"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int lined) ? lined : 0);
				case ArtCode.SettingsUnreadable:
					return StudioText.Get("art.settings_unreadable", ("file", n.File), ("at", n.Value("at")));
				case ArtCode.KritaIncomplete:
					return StudioText.Get("art.krita.incomplete", ("file", n.File), ("why", n.Value("why")));
				case ArtCode.KritaNotKrita:
					return StudioText.Get("art.krita.not_krita", ("file", n.File));
				case ArtCode.KritaNoImage:
					return StudioText.Get("art.krita.no_image", ("file", n.File));
				case ArtCode.KritaBackgroundLeftOut:
					return StudioText.Get("art.krita.background_left_out", ("file", n.File), ("layer", n.Layer));
				case ArtCode.KritaCanvasColorLeftOut:
					return StudioText.Get("art.krita.canvas_color_left_out", ("file", n.File));
				case ArtCode.KritaFilledLayer:
					return StudioText.Get("art.krita.filled_layer", ("file", n.File), ("layer", n.Layer));
				case ArtCode.KritaImageNotRgba8:
					return StudioText.Get("art.krita.image_not_rgba8", ("file", n.File), ("space", n.Value("space")));
				case ArtCode.KritaKeyframesFileMissing:
					return StudioText.Get("art.krita.keyframes_file_missing", ("file", n.File), ("layer", n.Layer), ("keyframes", n.Value("keyframes")));
				case ArtCode.KritaBlendMode:
					return StudioText.Get("art.krita.blend_mode", ("file", n.File), ("layer", n.Layer), ("mode", n.Value("mode")));
				case ArtCode.KritaGroupBlendMode:
					return StudioText.Get("art.krita.group_blend_mode", ("file", n.File), ("layer", n.Layer), ("mode", n.Value("mode")));
				case ArtCode.KritaKeyframeChannels:
					return StudioText.Get("art.krita.keyframe_channels", ("file", n.File), ("layer", n.Layer), ("channels", n.Value("channels")));
				case ArtCode.KritaMaskIgnored:
					return StudioText.Get("art.krita.mask_ignored", ("file", n.File), ("mask", n.Value("mask")), ("layer", n.Layer));
				case ArtCode.KritaMaskAnimated:
					return StudioText.Get("art.krita.mask_animated", ("file", n.File), ("mask", n.Value("mask")), ("layer", n.Layer));
				case ArtCode.KritaPassThroughOpacity:
					return StudioText.Get("art.krita.pass_through_opacity", ("file", n.File), ("layer", n.Layer), ("percent", n.Value("percent")));
				case ArtCode.KritaCloneUnreadable:
					return StudioText.Get("art.krita.clone_unreadable", ("file", n.File), ("layer", n.Layer), ("source", n.Value("source")));
				case ArtCode.KritaCloneDrawn:
					return StudioText.Get("art.krita.clone_drawn", ("file", n.File), ("layer", n.Layer), ("source", n.Value("source")));
				case ArtCode.KritaVectorLayer:
					return StudioText.Get("art.krita.vector_layer", ("file", n.File), ("layer", n.Layer));
				case ArtCode.KritaFilterLayer:
					return StudioText.Get("art.krita.filter_layer", ("file", n.File), ("layer", n.Layer));
				case ArtCode.KritaFillLayer:
					return StudioText.Get("art.krita.fill_layer", ("file", n.File), ("layer", n.Layer));
				case ArtCode.KritaFileLayer:
					return StudioText.Get("art.krita.file_layer", ("file", n.File), ("layer", n.Layer));
				case ArtCode.KritaUnknownLayer:
					return StudioText.Get("art.krita.unknown_layer", ("file", n.File), ("layer", n.Layer), ("type", n.Value("type")));
				case ArtCode.KritaPixelsMissing:
					return StudioText.Get("art.krita.pixels_missing", ("file", n.File), ("layer", n.Layer), ("pixels", n.Value("pixels")));
				case ArtCode.KritaColorSpaceUnreadable:
					return StudioText.Get("art.krita.color_space_unreadable", ("file", n.File), ("layer", n.Layer), ("space", n.Value("space")));
				case ArtCode.KritaColorConverted:
					return StudioText.Get("art.krita.color_converted", ("file", n.File), ("layer", n.Layer), ("space", n.Value("space")));
				case ArtCode.KritaLinearConverted:
					return StudioText.Get("art.krita.linear_converted", ("file", n.File), ("layer", n.Layer));
				case ArtCode.KritaTileVersion:
					return StudioText.Get("art.krita.tile_version", ("file", n.File), ("layer", n.Layer), ("version", n.Value("version")));
				case ArtCode.KritaPixelSize:
					return StudioText.Get("art.krita.pixel_size", ("file", n.File), ("layer", n.Layer), ("size", n.Value("size")), ("expected", n.Value("expected")), ("space", n.Value("space")));
				case ArtCode.KritaTilesMissing:
					return StudioText.Get("art.krita.tiles_missing", ("file", n.File), ("found", n.Value("found")), ("count", n.Value("count")), ("layer", n.Layer));
				case ArtCode.KritaTilesDamaged:
					return StudioText.Get("art.krita.tiles_damaged", ("file", n.File), ("count", n.Value("count")), ("layer", n.Layer));
				case ArtCode.AsepriteIncomplete:
					return StudioText.Get("art.aseprite.incomplete", ("file", n.File), ("why", n.Value("why")));
				case ArtCode.AsepriteNotAseprite:
					return StudioText.Get("art.aseprite.not_aseprite", ("file", n.File));
				case ArtCode.AsepriteColorDepth:
					return StudioText.Get("art.aseprite.color_depth", ("file", n.File), ("depth", n.Value("depth")));
				case ArtCode.AsepriteTagUsed:
					return StudioText.Get("art.aseprite.tag_used", ("file", n.File), ("tag", n.Value("tag")), ("animation", Animation(n.Value("animation"))), ("first", n.Value("first")), ("last", n.Value("last")), ("direction", Direction(n.Value("direction"))), ("frames", n.Value("frames")), ("fps", n.Value("fps")));
				case ArtCode.AsepriteRepeatIgnored:
					return StudioText.Get("art.aseprite.repeat_ignored", ("file", n.File), ("tag", n.Value("tag")), ("animation", Animation(n.Value("animation"))), ("repeat", n.Value("repeat")));
				case ArtCode.AsepriteUntaggedFrames:
					return StudioText.Get("art.aseprite.untagged_frames", ("file", n.File), ("frames", n.Value("frames")));
				case ArtCode.AsepriteTimingRounded:
					return StudioText.Get("art.aseprite.timing_rounded", ("file", n.File), ("animation", Animation(n.Value("animation"))), ("fps", n.Value("fps")), ("ms", n.Value("ms")));
				case ArtCode.AsepriteHiddenLeftOut:
					return StudioText.Get("art.aseprite.hidden_left_out", ("file", n.File), ("layer", n.Layer));
				case ArtCode.AsepriteGuideLeftOut:
					return StudioText.Get("art.aseprite.guide_left_out", ("file", n.File), ("layer", n.Layer));
				case ArtCode.AsepriteBackgroundLeftOut:
					return StudioText.Get("art.aseprite.background_left_out", ("file", n.File), ("layer", n.Layer));
				case ArtCode.AsepriteFilledBackground:
					return StudioText.Get("art.aseprite.filled_background", ("file", n.File), ("layer", n.Layer));
				case ArtCode.AsepriteBlendMode:
					return StudioText.Get("art.aseprite.blend_mode", ("file", n.File), ("layer", n.Layer), ("mode", n.Value("mode")));
				case ArtCode.AsepriteGroupBlendMode:
					return StudioText.Get("art.aseprite.group_blend_mode", ("file", n.File), ("layer", n.Layer), ("mode", n.Value("mode")));
				case ArtCode.AsepriteTilesetMissing:
					return StudioText.Get("art.aseprite.tileset_missing", ("file", n.File), ("layer", n.Layer));
				case ArtCode.AsepriteCelUnreadable:
					return StudioText.Get("art.aseprite.cel_unreadable", ("file", n.File), ("layer", n.Layer), ("frame", n.Value("frame")));
				case ArtCode.PsdIncomplete:
					return StudioText.Get("art.psd.incomplete", ("file", n.File), ("why", n.Value("why")));
				case ArtCode.PsdNotPhotoshop:
					return StudioText.Get("art.psd.not_photoshop", ("file", n.File));
				case ArtCode.PsdColorMode:
					return StudioText.Get("art.psd.color_mode", ("file", n.File), ("mode", n.Value("mode")));
				case ArtCode.PsdDepth:
					return StudioText.Get("art.psd.depth", ("file", n.File), ("depth", n.Value("depth")));
				case ArtCode.PsdGroupUsed:
					if (n.Value("fps") == "0")
						return StudioText.Get("art.psd.group_used", ("file", n.File), ("layer", n.Layer), ("animation", Animation(n.Value("animation"))), ("frames", n.Value("frames")), ("order", Order(n.Value("order"))));
					return StudioText.Get("art.psd.group_used_fps", ("file", n.File), ("layer", n.Layer), ("animation", Animation(n.Value("animation"))), ("frames", n.Value("frames")), ("order", Order(n.Value("order"))), ("fps", n.Value("fps")));
				case ArtCode.PsdMergedUsed:
					return StudioText.Get("art.psd.merged_used", ("file", n.File));
				case ArtCode.PsdHiddenLeftOut:
					return StudioText.Get("art.psd.hidden_left_out", ("file", n.File), ("layer", n.Layer));
				case ArtCode.PsdGuideLeftOut:
					return StudioText.Get("art.psd.guide_left_out", ("file", n.File), ("layer", n.Layer));
				case ArtCode.PsdBackgroundLeftOut:
					return StudioText.Get("art.psd.background_left_out", ("file", n.File), ("layer", n.Layer));
				case ArtCode.PsdOutsideAnimations:
					return StudioText.Get("art.psd.outside_animations", ("file", n.File), ("layer", n.Layer));
				case ArtCode.PsdFilledBackground:
					return StudioText.Get("art.psd.filled_background", ("file", n.File), ("layer", n.Layer));
				case ArtCode.PsdBlendMode:
					return StudioText.Get("art.psd.blend_mode", ("file", n.File), ("layer", n.Layer), ("mode", n.Value("mode")));
				case ArtCode.PsdGroupBlendMode:
					return StudioText.Get("art.psd.group_blend_mode", ("file", n.File), ("layer", n.Layer), ("mode", n.Value("mode")));
				case ArtCode.PsdAdjustmentLayer:
					return StudioText.Get("art.psd.adjustment_layer", ("file", n.File), ("layer", n.Layer));
				case ArtCode.PsdEffects:
					return StudioText.Get("art.psd.effects", ("file", n.File), ("layer", n.Layer));
				case ArtCode.PsdVectorMask:
					return StudioText.Get("art.psd.vector_mask", ("file", n.File), ("layer", n.Layer));
				case ArtCode.PsdChannelUnreadable:
					return StudioText.Get("art.psd.channel_unreadable", ("file", n.File), ("layer", n.Layer), ("compression", n.Value("compression")));
				case ArtCode.PsdEmptyGroup:
					return StudioText.Get("art.psd.empty_group", ("file", n.File), ("layer", n.Layer));
				case ArtCode.PsdTimingRounded:
					return StudioText.Get("art.psd.timing_rounded", ("file", n.File), ("animation", Animation(n.Value("animation"))), ("fps", n.Value("fps")), ("ms", n.Value("ms")));
				case ArtCode.PivotFromLayer:
					return StudioText.Get("art.pivot_from_layer", ("file", n.File), ("slice", n.Value("slice")), ("x", n.Value("x")), ("y", n.Value("y")));
				case ArtCode.PngNotPng:
					return StudioText.Get("art.png.not_png", ("file", n.File));
				case ArtCode.PngInterlaced:
					return StudioText.Get("art.png.interlaced", ("file", n.File));
				case ArtCode.PngCutShort:
					return StudioText.Get("art.png.cut_short", ("file", n.File));
				case ArtCode.RepaintLayoutMissing:
					return StudioText.Get("art.repaint.layout_missing", ("file", n.File), ("layout", n.Value("layout")), ("why", n.Value("why")));
				case ArtCode.RepaintCanvasResized:
					return StudioText.Get("art.repaint.canvas_resized", ("file", n.File), ("width", n.Value("width")), ("height", n.Value("height")), ("first_width", n.Value("first_width")), ("first_height", n.Value("first_height")));
				case ArtCode.RepaintLayerMissing:
					return StudioText.Get("art.repaint.layer_missing", ("file", n.File), ("part", n.Layer));
				case ArtCode.RepaintPartGrown:
					return StudioText.Get("art.repaint.part_grown", ("part", n.Layer), ("width", n.Value("width")), ("height", n.Value("height")), ("game_width", n.Value("game_width")), ("game_height", n.Value("game_height")));
				case ArtCode.SheetCut:
					return StudioText.Get("art.sheet.cut", ("file", n.File), ("frames", n.Value("frames")), ("columns", n.Value("columns")), ("rows", n.Value("rows")), ("width", n.Value("width")), ("height", n.Value("height")));
				case ArtCode.SheetData:
					return n.Value("kind") == Art.Sheets.SheetData.Aseprite ? StudioText.Get("art.sheet.aseprite", ("file", n.File), ("frames", n.Value("frames")), ("tags", n.Value("tags"))) : StudioText.Get("art.sheet.texturepacker", ("file", n.File), ("frames", n.Value("frames")));
				case ArtCode.SheetUnreadable:
					return StudioText.Get("art.sheet.unreadable", ("file", n.File), ("why", n.Value("why")));
				case ArtCode.SheetImageMissing:
					return StudioText.Get("art.sheet.image_missing", ("file", n.File), ("image", n.Value("image")));
				case ArtCode.FramesTypedWrong:
					return FramesTyped(n.Value("problem"), n.Value("animation"), n.Value("word"));
				case ArtCode.PosesRead:
					return n.Value("shared").Length > 0 ? StudioText.Get("art.poses.read_shared", ("file", n.File), ("count", n.Value("count")), ("shared", n.Value("shared"))) : StudioText.Get("art.poses.read", ("file", n.File), ("count", n.Value("count")));
				default:
					return n.ToString();
			}
		}

		/// <summary>What is wrong with an animation's frames as typed (problem: ArtFrameTextProblem's name), as a piece of a sentence.</summary>
		public static string FramesTyped(string problem, string animation, string word)
		{
			switch (problem)
			{
				case nameof(ArtFrameTextProblem.Empty):
					return StudioText.Get("art.frames_typed.empty", ("animation", animation));
				case nameof(ArtFrameTextProblem.BadHold):
					return StudioText.Get("art.frames_typed.bad_hold", ("animation", animation), ("word", word));
				default:
					return StudioText.Get("art.frames_typed.unknown", ("animation", animation), ("word", word));
			}
		}

		/// <summary>An Aseprite tag's direction (its key: forward, reverse, ping_pong, ping_pong_reverse) in the language in use.</summary>
		public static string Direction(string key)
		{
			switch (key)
			{
				case "reverse":
					return StudioText.Get("art.aseprite.direction.reverse");
				case "ping_pong":
					return StudioText.Get("art.aseprite.direction.ping_pong");
				case "ping_pong_reverse":
					return StudioText.Get("art.aseprite.direction.ping_pong_reverse");
				default:
					return StudioText.Get("art.aseprite.direction.forward");
			}
		}

		/// <summary>How a Photoshop group's frames were put in order (its key: numbers, stack) in the language in use.</summary>
		public static string Order(string key)
		{
			if (key == "numbers")
				return StudioText.Get("art.psd.order.numbers");
			return StudioText.Get("art.psd.order.stack");
		}

		/// <summary>A game animation's everyday name in the language in use (Stand is Idle, SpellCastA Cast, TakeDamage Hurt), or the game's own name for one without.</summary>
		public static string Animation(string gameName)
		{
			switch (gameName)
			{
				case "Stand":
					return StudioText.Get("art.animation.stand");
				case "Idle":
					return StudioText.Get("art.animation.idle");
				case "Walk":
					return StudioText.Get("art.animation.walk");
				case "Run":
					return StudioText.Get("art.animation.run");
				case "Attack":
					return StudioText.Get("art.animation.attack");
				case "SpecialAttack":
					return StudioText.Get("art.animation.special_attack");
				case "SpellCastA":
					return StudioText.Get("art.animation.cast_a");
				case "SpellCastB":
					return StudioText.Get("art.animation.cast_b");
				case "SpellCastC":
					return StudioText.Get("art.animation.cast_c");
				case "SpellCastD":
					return StudioText.Get("art.animation.cast_d");
				case "TakeDamage":
					return StudioText.Get("art.animation.take_damage");
				case "Death":
					return StudioText.Get("art.animation.death");
				case "Dodge":
					return StudioText.Get("art.animation.dodge");
				case "Victory":
					return StudioText.Get("art.animation.victory");
				case "Spawn":
					return StudioText.Get("art.animation.spawn");
				case "Speak":
					return StudioText.Get("art.animation.speak");
				case "Portrait":
					return StudioText.Get("art.animation.portrait");
				case "PortraitMap":
					return StudioText.Get("art.animation.portrait_map");
				case "PortraitInitiative":
					return StudioText.Get("art.animation.portrait_initiative");
				case "PortraitTurn":
					return StudioText.Get("art.animation.portrait_turn");
				case "StandStatic":
					return StudioText.Get("art.animation.stand_static");
				case "Vanilla":
					return StudioText.Get("art.animation.vanilla");
				case "Attack0":
				case "Attack45":
				case "Attack90":
				case "Attack270":
				case "Attack315":
					return StudioText.Get("art.animation.attack_facing", ("degrees", gameName.Substring("Attack".Length)));
				case "SpecialAttack0":
				case "SpecialAttack45":
				case "SpecialAttack90":
				case "SpecialAttack270":
				case "SpecialAttack315":
					return StudioText.Get("art.animation.special_attack_facing", ("degrees", gameName.Substring("SpecialAttack".Length)));
				case "Death02":
					return StudioText.Get("art.animation.death_2");
				case "Angry":
					return StudioText.Get("art.animation.angry");
				case "Crippled":
					return StudioText.Get("art.animation.crippled");
				case "Frozen":
					return StudioText.Get("art.animation.frozen");
				case "Fear":
					return StudioText.Get("art.animation.fear");
				case "TeleportIn":
					return StudioText.Get("art.animation.teleport_in");
				case "TeleportOut":
					return StudioText.Get("art.animation.teleport_out");
				case "Enraged":
					return StudioText.Get("art.animation.enraged");
				case "Activate":
					return StudioText.Get("art.animation.activate");
				default:
					return Readable(gameName);
			}
		}

		/// <summary>One of the game's animations as a chip or a picker names it for a character of own art: its everyday words, with the artist's name of the character's animation that plays as it when that reads otherwise ("Cast 2 (zap_v2)"); artists is the character's FlipbookChoices.ArtistNamesOf (null or empty: the words alone).</summary>
		public static string AnimationOf(string gameName, IReadOnlyDictionary<string, string> artists)
		{
			string words = Animation(gameName);
			if (artists == null || gameName == null || !artists.TryGetValue(gameName, out string artist) || string.IsNullOrEmpty(artist) || ArtAnimationNames.Key(artist) == ArtAnimationNames.Key(gameName) || ArtAnimationNames.Key(artist) == ArtAnimationNames.Key(words))
			{
				return words;
			}
			return StudioText.Get("art.animation_from", ("animation", words), ("artist", artist));
		}

		/// <summary>An animation's name the program has no words for, made readable: its words split at capitals, digits and _, the first capitalised and the rest small but a capital standing alone ("SpecialAttackC" is "Special attack C", "IdleActivated" "Idle activated").</summary>
		public static string Readable(string gameName)
		{
			List<string> words = EncounterWords.Words(gameName ?? "");
			if (words.Count == 0)
			{
				return gameName ?? "";
			}
			for (int i = 0; i < words.Count; i++)
			{
				string word = words[i];
				bool capitals = word.All(char.IsUpper);
				words[i] = i == 0 ? char.ToUpperInvariant(word[0]) + (capitals ? word.Substring(1) : word.Substring(1).ToLowerInvariant()) : capitals || char.IsDigit(word[0]) ? word : word.ToLowerInvariant();
			}
			return string.Join(" ", words);
		}
	}
}
