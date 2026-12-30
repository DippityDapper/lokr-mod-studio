namespace Lokr.Studio.Effects
{
	/// <summary>The particle editor's words for names the screen and the presets come by in lists (parts, presets, pictures, modules and their settings and choices), each asked of en.json by its literal key.</summary>
	public static class ParticleWords
	{
		/// <summary>A part of a particle layer's settings' title (EffectsScreen.Particles' parts), or its id.</summary>
		public static string Part(string name)
		{
			switch (name)
			{
				case "picture":
					return StudioText.Get("effects.part.picture");
				case "colour":
					return StudioText.Get("effects.part.colour");
				case "amount":
					return StudioText.Get("effects.part.amount");
				case "life":
					return StudioText.Get("effects.part.life");
				case "turning":
					return StudioText.Get("effects.part.turning");
				case "slowing":
					return StudioText.Get("effects.part.slowing");
				case "shape":
					return StudioText.Get("effects.part.shape");
				case "time":
					return StudioText.Get("effects.part.time");
				case "noise":
					return StudioText.Get("effects.part.noise");
				case "trails":
					return StudioText.Get("effects.part.trails");
				case "sub":
					return StudioText.Get("effects.part.sub");
				case "drawing":
					return StudioText.Get("effects.part.drawing");
				case "by_speed":
					return StudioText.Get("effects.part.by_speed");
				default:
					return name;
			}
		}

		/// <summary>A layer + Add a layer offers, in words, or its id.</summary>
		public static string LayerPreset(string name)
		{
			switch (name)
			{
				case "sparks":
					return StudioText.Get("effects.layers.preset.sparks");
				case "smoke":
					return StudioText.Get("effects.layers.preset.smoke");
				case "burst":
					return StudioText.Get("effects.layers.preset.burst");
				case "glow":
					return StudioText.Get("effects.layers.preset.glow");
				case "trail":
					return StudioText.Get("effects.layers.preset.trail");
				case "ring":
					return StudioText.Get("effects.layers.preset.ring");
				default:
					return name;
			}
		}

		/// <summary>What a layer + Add a layer offers is, in words, or null.</summary>
		public static string LayerPresetAbout(string name)
		{
			switch (name)
			{
				case "sparks":
					return StudioText.Get("effects.layers.preset_about.sparks");
				case "smoke":
					return StudioText.Get("effects.layers.preset_about.smoke");
				case "burst":
					return StudioText.Get("effects.layers.preset_about.burst");
				case "glow":
					return StudioText.Get("effects.layers.preset_about.glow");
				case "trail":
					return StudioText.Get("effects.layers.preset_about.trail");
				case "ring":
					return StudioText.Get("effects.layers.preset_about.ring");
				default:
					return null;
			}
		}

		/// <summary>One of our bundle's particle pictures in words, or its name.</summary>
		public static string BundlePicture(string name)
		{
			switch (name)
			{
				case "fx-soft-light":
					return StudioText.Get("effects.picture.bundle.fx_soft_light");
				case "fx-star":
					return StudioText.Get("effects.picture.bundle.fx_star");
				case "fx-spark":
					return StudioText.Get("effects.picture.bundle.fx_spark");
				case "fx-ring":
					return StudioText.Get("effects.picture.bundle.fx_ring");
				default:
					return name;
			}
		}

		/// <summary>A colour over a particle's life ParticlePresets.Gradients offers (or "same": none), in words, or its id.</summary>
		public static string GradientPreset(string name)
		{
			switch (name)
			{
				case "same":
					return StudioText.Get("effects.gradient.preset.same");
				case "fades":
					return StudioText.Get("effects.gradient.preset.fades");
				case "fades_in_out":
					return StudioText.Get("effects.gradient.preset.fades_in_out");
				case "white_blue":
					return StudioText.Get("effects.gradient.preset.white_blue");
				case "fire":
					return StudioText.Get("effects.gradient.preset.fire");
				case "smoke":
					return StudioText.Get("effects.gradient.preset.smoke");
				case "flash":
					return StudioText.Get("effects.gradient.preset.flash");
				case "rainbow":
					return StudioText.Get("effects.gradient.preset.rainbow");
				default:
					return name;
			}
		}

		/// <summary>A size over a particle's life ParticlePresets.CurveShapes offers (or "same": none), in words, or its id.</summary>
		public static string SizeCurve(string name)
		{
			switch (name)
			{
				case "same":
					return StudioText.Get("effects.curve.size.same");
				case "up":
					return StudioText.Get("effects.curve.size.up");
				case "down":
					return StudioText.Get("effects.curve.size.down");
				case "up_down":
					return StudioText.Get("effects.curve.size.up_down");
				case "pop":
					return StudioText.Get("effects.curve.size.pop");
				case "pulse":
					return StudioText.Get("effects.curve.size.pulse");
				default:
					return name;
			}
		}

		/// <summary>How a particle's colour as it starts is picked (one, two, random), in words.</summary>
		public static string ColourKind(string name)
		{
			switch (name)
			{
				case "one":
					return StudioText.Get("effects.colour.kind.one");
				case "two":
					return StudioText.Get("effects.colour.kind.two");
				case "random":
					return StudioText.Get("effects.colour.kind.random");
				default:
					return name;
			}
		}

		/// <summary>How a sprite sheet's frames play (EffectsScreen.SheetHow's words), in words.</summary>
		public static string SheetHow(string name)
		{
			switch (name)
			{
				case "life":
					return StudioText.Get("effects.sheet.how.life");
				case "speed":
					return StudioText.Get("effects.sheet.how.speed");
				case "random":
					return StudioText.Get("effects.sheet.how.random");
				case "random_then_on":
					return StudioText.Get("effects.sheet.how.random_then_on");
				default:
					return name;
			}
		}

		/// <summary>When a sub-emitter's particles come (birth, death), in words.</summary>
		public static string SubType(string name)
		{
			switch (name)
			{
				case "death":
					return StudioText.Get("effects.sub.type.death");
				case "birth":
					return StudioText.Get("effects.sub.type.birth");
				default:
					return name;
			}
		}

		/// <summary>A turning speed the screen offers (slow, fast, one_way), in words.</summary>
		public static string Turning(string name)
		{
			switch (name)
			{
				case "slow":
					return StudioText.Get("effects.turning.slow");
				case "fast":
					return StudioText.Get("effects.turning.fast");
				case "one_way":
					return StudioText.Get("effects.turning.one_way");
				default:
					return name;
			}
		}

		/// <summary>A particle module's title, in words, or its name.</summary>
		public static string ModuleTitle(string module)
		{
			switch (module)
			{
				case "main":
					return StudioText.Get("effects.module.main.title");
				case "emission":
					return StudioText.Get("effects.module.emission.title");
				case "shape":
					return StudioText.Get("effects.module.shape.title");
				case "colorOverLifetime":
					return StudioText.Get("effects.module.color_over_lifetime.title");
				case "sizeOverLifetime":
					return StudioText.Get("effects.module.size_over_lifetime.title");
				case "rotationOverLifetime":
					return StudioText.Get("effects.module.rotation_over_lifetime.title");
				case "limitVelocityOverLifetime":
					return StudioText.Get("effects.module.limit_velocity_over_lifetime.title");
				case "velocityOverLifetime":
					return StudioText.Get("effects.module.velocity_over_lifetime.title");
				case "forceOverLifetime":
					return StudioText.Get("effects.module.force_over_lifetime.title");
				case "noise":
					return StudioText.Get("effects.module.noise.title");
				case "textureSheetAnimation":
					return StudioText.Get("effects.module.texture_sheet_animation.title");
				case "trails":
					return StudioText.Get("effects.module.trails.title");
				case "subEmitters":
					return StudioText.Get("effects.module.sub_emitters.title");
				case "renderer":
					return StudioText.Get("effects.module.renderer.title");
				case "colorBySpeed":
					return StudioText.Get("effects.module.color_by_speed.title");
				case "sizeBySpeed":
					return StudioText.Get("effects.module.size_by_speed.title");
				case "rotationBySpeed":
					return StudioText.Get("effects.module.rotation_by_speed.title");
				case "inheritVelocity":
					return StudioText.Get("effects.module.inherit_velocity.title");
				default:
					return module;
			}
		}

		/// <summary>What a particle module does, in words, or null.</summary>
		public static string ModuleAbout(string module)
		{
			switch (module)
			{
				case "main":
					return StudioText.Get("effects.module.main.about");
				case "emission":
					return StudioText.Get("effects.module.emission.about");
				case "shape":
					return StudioText.Get("effects.module.shape.about");
				case "colorOverLifetime":
					return StudioText.Get("effects.module.color_over_lifetime.about");
				case "sizeOverLifetime":
					return StudioText.Get("effects.module.size_over_lifetime.about");
				case "rotationOverLifetime":
					return StudioText.Get("effects.module.rotation_over_lifetime.about");
				case "limitVelocityOverLifetime":
					return StudioText.Get("effects.module.limit_velocity_over_lifetime.about");
				case "velocityOverLifetime":
					return StudioText.Get("effects.module.velocity_over_lifetime.about");
				case "forceOverLifetime":
					return StudioText.Get("effects.module.force_over_lifetime.about");
				case "noise":
					return StudioText.Get("effects.module.noise.about");
				case "textureSheetAnimation":
					return StudioText.Get("effects.module.texture_sheet_animation.about");
				case "trails":
					return StudioText.Get("effects.module.trails.about");
				case "subEmitters":
					return StudioText.Get("effects.module.sub_emitters.about");
				case "renderer":
					return StudioText.Get("effects.module.renderer.about");
				case "colorBySpeed":
					return StudioText.Get("effects.module.color_by_speed.about");
				case "sizeBySpeed":
					return StudioText.Get("effects.module.size_by_speed.about");
				case "rotationBySpeed":
					return StudioText.Get("effects.module.rotation_by_speed.about");
				case "inheritVelocity":
					return StudioText.Get("effects.module.inherit_velocity.about");
				default:
					return null;
			}
		}

		/// <summary>A particle setting's label (by its path, ParticleModules), in words, or its path.</summary>
		public static string Setting(string path)
		{
			switch (path)
			{
				case "position":
					return StudioText.Get("effects.module.layer.position");
				case "rotation":
					return StudioText.Get("effects.module.layer.rotation");
				case "scale":
					return StudioText.Get("effects.module.layer.scale");
				case "main.startSizeX":
					return StudioText.Get("effects.module.main.start_size_x");
				case "main.startSizeY":
					return StudioText.Get("effects.module.main.start_size_y");
				case "main.startSizeZ":
					return StudioText.Get("effects.module.main.start_size_z");
				case "sizeOverLifetime.x":
					return StudioText.Get("effects.module.size_over_lifetime.x");
				case "sizeOverLifetime.y":
					return StudioText.Get("effects.module.size_over_lifetime.y");
				case "sizeOverLifetime.z":
					return StudioText.Get("effects.module.size_over_lifetime.z");
				case "limitVelocityOverLifetime.x":
					return StudioText.Get("effects.module.limit_velocity_over_lifetime.x");
				case "limitVelocityOverLifetime.y":
					return StudioText.Get("effects.module.limit_velocity_over_lifetime.y");
				case "limitVelocityOverLifetime.z":
					return StudioText.Get("effects.module.limit_velocity_over_lifetime.z");
				case "sizeBySpeed.x":
					return StudioText.Get("effects.module.size_by_speed.x");
				case "sizeBySpeed.y":
					return StudioText.Get("effects.module.size_by_speed.y");
				case "sizeBySpeed.z":
					return StudioText.Get("effects.module.size_by_speed.z");
				case "main.duration":
					return StudioText.Get("effects.module.main.duration");
				case "main.looping":
					return StudioText.Get("effects.module.main.looping");
				case "main.prewarm":
					return StudioText.Get("effects.module.main.prewarm");
				case "main.startDelay":
					return StudioText.Get("effects.module.main.start_delay");
				case "main.startLifetime":
					return StudioText.Get("effects.module.main.start_lifetime");
				case "main.startSpeed":
					return StudioText.Get("effects.module.main.start_speed");
				case "main.startSize":
					return StudioText.Get("effects.module.main.start_size");
				case "main.startRotation":
					return StudioText.Get("effects.module.main.start_rotation");
				case "main.flipRotation":
					return StudioText.Get("effects.module.main.flip_rotation");
				case "main.startColor":
					return StudioText.Get("effects.module.main.start_color");
				case "main.gravityModifier":
					return StudioText.Get("effects.module.main.gravity_modifier");
				case "main.simulationSpace":
					return StudioText.Get("effects.module.main.simulation_space");
				case "main.simulationSpeed":
					return StudioText.Get("effects.module.main.simulation_speed");
				case "main.scalingMode":
					return StudioText.Get("effects.module.main.scaling_mode");
				case "main.maxParticles":
					return StudioText.Get("effects.module.main.max_particles");
				case "emission.enabled":
					return StudioText.Get("effects.module.emission.enabled");
				case "emission.rateOverTime":
					return StudioText.Get("effects.module.emission.rate_over_time");
				case "emission.rateOverDistance":
					return StudioText.Get("effects.module.emission.rate_over_distance");
				case "shape.enabled":
					return StudioText.Get("effects.module.shape.enabled");
				case "shape.type":
					return StudioText.Get("effects.module.shape.type");
				case "shape.radius":
					return StudioText.Get("effects.module.shape.radius");
				case "shape.radiusThickness":
					return StudioText.Get("effects.module.shape.radius_thickness");
				case "shape.angle":
					return StudioText.Get("effects.module.shape.angle");
				case "shape.arc":
					return StudioText.Get("effects.module.shape.arc");
				case "shape.arcMode":
					return StudioText.Get("effects.module.shape.arc_mode");
				case "shape.arcSpread":
					return StudioText.Get("effects.module.shape.arc_spread");
				case "shape.arcSpeed":
					return StudioText.Get("effects.module.shape.arc_speed");
				case "shape.length":
					return StudioText.Get("effects.module.shape.length");
				case "shape.boxThickness":
					return StudioText.Get("effects.module.shape.box_thickness");
				case "shape.donutRadius":
					return StudioText.Get("effects.module.shape.donut_radius");
				case "shape.position":
					return StudioText.Get("effects.module.shape.position");
				case "shape.rotation":
					return StudioText.Get("effects.module.shape.rotation");
				case "shape.scale":
					return StudioText.Get("effects.module.shape.scale");
				case "shape.alignToDirection":
					return StudioText.Get("effects.module.shape.align_to_direction");
				case "shape.randomDirection":
					return StudioText.Get("effects.module.shape.random_direction");
				case "shape.sphericalDirection":
					return StudioText.Get("effects.module.shape.spherical_direction");
				case "shape.randomPosition":
					return StudioText.Get("effects.module.shape.random_position");
				case "colorOverLifetime.enabled":
					return StudioText.Get("effects.module.color_over_lifetime.enabled");
				case "colorOverLifetime.color":
					return StudioText.Get("effects.module.color_over_lifetime.color");
				case "sizeOverLifetime.enabled":
					return StudioText.Get("effects.module.size_over_lifetime.enabled");
				case "sizeOverLifetime.size":
					return StudioText.Get("effects.module.size_over_lifetime.size");
				case "rotationOverLifetime.enabled":
					return StudioText.Get("effects.module.rotation_over_lifetime.enabled");
				case "rotationOverLifetime.angularVelocity":
					return StudioText.Get("effects.module.rotation_over_lifetime.angular_velocity");
				case "limitVelocityOverLifetime.enabled":
					return StudioText.Get("effects.module.limit_velocity_over_lifetime.enabled");
				case "limitVelocityOverLifetime.limit":
					return StudioText.Get("effects.module.limit_velocity_over_lifetime.limit");
				case "limitVelocityOverLifetime.dampen":
					return StudioText.Get("effects.module.limit_velocity_over_lifetime.dampen");
				case "limitVelocityOverLifetime.drag":
					return StudioText.Get("effects.module.limit_velocity_over_lifetime.drag");
				case "limitVelocityOverLifetime.multiplyDragByParticleSize":
					return StudioText.Get("effects.module.limit_velocity_over_lifetime.multiply_drag_by_particle_size");
				case "limitVelocityOverLifetime.multiplyDragByParticleVelocity":
					return StudioText.Get("effects.module.limit_velocity_over_lifetime.multiply_drag_by_particle_velocity");
				case "limitVelocityOverLifetime.space":
					return StudioText.Get("effects.module.limit_velocity_over_lifetime.space");
				case "velocityOverLifetime.enabled":
					return StudioText.Get("effects.module.velocity_over_lifetime.enabled");
				case "velocityOverLifetime.x":
					return StudioText.Get("effects.module.velocity_over_lifetime.x");
				case "velocityOverLifetime.y":
					return StudioText.Get("effects.module.velocity_over_lifetime.y");
				case "velocityOverLifetime.z":
					return StudioText.Get("effects.module.velocity_over_lifetime.z");
				case "velocityOverLifetime.space":
					return StudioText.Get("effects.module.velocity_over_lifetime.space");
				case "velocityOverLifetime.orbitalX":
					return StudioText.Get("effects.module.velocity_over_lifetime.orbital_x");
				case "velocityOverLifetime.orbitalY":
					return StudioText.Get("effects.module.velocity_over_lifetime.orbital_y");
				case "velocityOverLifetime.orbitalZ":
					return StudioText.Get("effects.module.velocity_over_lifetime.orbital_z");
				case "velocityOverLifetime.orbitalOffset":
					return StudioText.Get("effects.module.velocity_over_lifetime.orbital_offset");
				case "velocityOverLifetime.radial":
					return StudioText.Get("effects.module.velocity_over_lifetime.radial");
				case "velocityOverLifetime.speedModifier":
					return StudioText.Get("effects.module.velocity_over_lifetime.speed_modifier");
				case "forceOverLifetime.enabled":
					return StudioText.Get("effects.module.force_over_lifetime.enabled");
				case "forceOverLifetime.x":
					return StudioText.Get("effects.module.force_over_lifetime.x");
				case "forceOverLifetime.y":
					return StudioText.Get("effects.module.force_over_lifetime.y");
				case "forceOverLifetime.z":
					return StudioText.Get("effects.module.force_over_lifetime.z");
				case "forceOverLifetime.space":
					return StudioText.Get("effects.module.force_over_lifetime.space");
				case "forceOverLifetime.randomized":
					return StudioText.Get("effects.module.force_over_lifetime.randomized");
				case "noise.enabled":
					return StudioText.Get("effects.module.noise.enabled");
				case "noise.strength":
					return StudioText.Get("effects.module.noise.strength");
				case "noise.frequency":
					return StudioText.Get("effects.module.noise.frequency");
				case "noise.scrollSpeed":
					return StudioText.Get("effects.module.noise.scroll_speed");
				case "noise.damping":
					return StudioText.Get("effects.module.noise.damping");
				case "noise.octaves":
					return StudioText.Get("effects.module.noise.octaves");
				case "noise.octaveMultiplier":
					return StudioText.Get("effects.module.noise.octave_multiplier");
				case "noise.octaveScale":
					return StudioText.Get("effects.module.noise.octave_scale");
				case "noise.quality":
					return StudioText.Get("effects.module.noise.quality");
				case "noise.positionAmount":
					return StudioText.Get("effects.module.noise.position_amount");
				case "noise.rotationAmount":
					return StudioText.Get("effects.module.noise.rotation_amount");
				case "noise.sizeAmount":
					return StudioText.Get("effects.module.noise.size_amount");
				case "textureSheetAnimation.enabled":
					return StudioText.Get("effects.module.texture_sheet_animation.enabled");
				case "textureSheetAnimation.tiles":
					return StudioText.Get("effects.module.texture_sheet_animation.tiles");
				case "textureSheetAnimation.animation":
					return StudioText.Get("effects.module.texture_sheet_animation.animation");
				case "textureSheetAnimation.row":
					return StudioText.Get("effects.module.texture_sheet_animation.row");
				case "textureSheetAnimation.randomRow":
					return StudioText.Get("effects.module.texture_sheet_animation.random_row");
				case "textureSheetAnimation.frameOverTime":
					return StudioText.Get("effects.module.texture_sheet_animation.frame_over_time");
				case "textureSheetAnimation.startFrame":
					return StudioText.Get("effects.module.texture_sheet_animation.start_frame");
				case "textureSheetAnimation.cycles":
					return StudioText.Get("effects.module.texture_sheet_animation.cycles");
				case "textureSheetAnimation.fps":
					return StudioText.Get("effects.module.texture_sheet_animation.fps");
				case "trails.enabled":
					return StudioText.Get("effects.module.trails.enabled");
				case "trails.mode":
					return StudioText.Get("effects.module.trails.mode");
				case "trails.ratio":
					return StudioText.Get("effects.module.trails.ratio");
				case "trails.lifetime":
					return StudioText.Get("effects.module.trails.lifetime");
				case "trails.minVertexDistance":
					return StudioText.Get("effects.module.trails.min_vertex_distance");
				case "trails.worldSpace":
					return StudioText.Get("effects.module.trails.world_space");
				case "trails.dieWithParticles":
					return StudioText.Get("effects.module.trails.die_with_particles");
				case "trails.textureMode":
					return StudioText.Get("effects.module.trails.texture_mode");
				case "trails.sizeAffectsWidth":
					return StudioText.Get("effects.module.trails.size_affects_width");
				case "trails.sizeAffectsLifetime":
					return StudioText.Get("effects.module.trails.size_affects_lifetime");
				case "trails.inheritParticleColor":
					return StudioText.Get("effects.module.trails.inherit_particle_color");
				case "trails.colorOverLifetime":
					return StudioText.Get("effects.module.trails.color_over_lifetime");
				case "trails.widthOverTrail":
					return StudioText.Get("effects.module.trails.width_over_trail");
				case "trails.colorOverTrail":
					return StudioText.Get("effects.module.trails.color_over_trail");
				case "trails.ribbonCount":
					return StudioText.Get("effects.module.trails.ribbon_count");
				case "trails.texture":
					return StudioText.Get("effects.module.trails.texture");
				case "trails.blend":
					return StudioText.Get("effects.module.trails.blend");
				case "renderer.texture":
					return StudioText.Get("effects.module.renderer.texture");
				case "renderer.blend":
					return StudioText.Get("effects.module.renderer.blend");
				case "renderer.shader":
					return StudioText.Get("effects.module.renderer.shader");
				case "renderer.mode":
					return StudioText.Get("effects.module.renderer.mode");
				case "renderer.lengthScale":
					return StudioText.Get("effects.module.renderer.length_scale");
				case "renderer.velocityScale":
					return StudioText.Get("effects.module.renderer.velocity_scale");
				case "renderer.cameraVelocityScale":
					return StudioText.Get("effects.module.renderer.camera_velocity_scale");
				case "renderer.sortingOrder":
					return StudioText.Get("effects.module.renderer.sorting_order");
				case "renderer.sortingLayer":
					return StudioText.Get("effects.module.renderer.sorting_layer");
				case "renderer.sortMode":
					return StudioText.Get("effects.module.renderer.sort_mode");
				case "renderer.minParticleSize":
					return StudioText.Get("effects.module.renderer.min_particle_size");
				case "renderer.maxParticleSize":
					return StudioText.Get("effects.module.renderer.max_particle_size");
				case "renderer.pivot":
					return StudioText.Get("effects.module.renderer.pivot");
				case "renderer.flip":
					return StudioText.Get("effects.module.renderer.flip");
				case "renderer.alignment":
					return StudioText.Get("effects.module.renderer.alignment");
				case "colorBySpeed.enabled":
					return StudioText.Get("effects.module.color_by_speed.enabled");
				case "colorBySpeed.color":
					return StudioText.Get("effects.module.color_by_speed.color");
				case "colorBySpeed.range":
					return StudioText.Get("effects.module.color_by_speed.range");
				case "sizeBySpeed.enabled":
					return StudioText.Get("effects.module.size_by_speed.enabled");
				case "sizeBySpeed.size":
					return StudioText.Get("effects.module.size_by_speed.size");
				case "sizeBySpeed.range":
					return StudioText.Get("effects.module.size_by_speed.range");
				case "rotationBySpeed.enabled":
					return StudioText.Get("effects.module.rotation_by_speed.enabled");
				case "rotationBySpeed.angularVelocity":
					return StudioText.Get("effects.module.rotation_by_speed.angular_velocity");
				case "rotationBySpeed.range":
					return StudioText.Get("effects.module.rotation_by_speed.range");
				case "inheritVelocity.enabled":
					return StudioText.Get("effects.module.inherit_velocity.enabled");
				case "inheritVelocity.mode":
					return StudioText.Get("effects.module.inherit_velocity.mode");
				case "inheritVelocity.curve":
					return StudioText.Get("effects.module.inherit_velocity.curve");
				default:
					return path;
			}
		}

		/// <summary>One of a particle setting's choices, in words, or the choice as written.</summary>
		public static string Choice(string name)
		{
			switch (name)
			{
				case "local":
					return StudioText.Get("effects.module.choice.local");
				case "world":
					return StudioText.Get("effects.module.choice.world");
				case "hierarchy":
					return StudioText.Get("effects.module.choice.hierarchy");
				case "shape":
					return StudioText.Get("effects.module.choice.shape");
				case "circle":
					return StudioText.Get("effects.module.choice.circle");
				case "cone":
					return StudioText.Get("effects.module.choice.cone");
				case "coneVolume":
					return StudioText.Get("effects.module.choice.cone_volume");
				case "sphere":
					return StudioText.Get("effects.module.choice.sphere");
				case "hemisphere":
					return StudioText.Get("effects.module.choice.hemisphere");
				case "box":
					return StudioText.Get("effects.module.choice.box");
				case "boxShell":
					return StudioText.Get("effects.module.choice.box_shell");
				case "boxEdge":
					return StudioText.Get("effects.module.choice.box_edge");
				case "edge":
					return StudioText.Get("effects.module.choice.edge");
				case "donut":
					return StudioText.Get("effects.module.choice.donut");
				case "rectangle":
					return StudioText.Get("effects.module.choice.rectangle");
				case "random":
					return StudioText.Get("effects.module.choice.random");
				case "loop":
					return StudioText.Get("effects.module.choice.loop");
				case "pingPong":
					return StudioText.Get("effects.module.choice.ping_pong");
				case "burstSpread":
					return StudioText.Get("effects.module.choice.burst_spread");
				case "high":
					return StudioText.Get("effects.module.choice.high");
				case "medium":
					return StudioText.Get("effects.module.choice.medium");
				case "low":
					return StudioText.Get("effects.module.choice.low");
				case "wholeSheet":
					return StudioText.Get("effects.module.choice.whole_sheet");
				case "singleRow":
					return StudioText.Get("effects.module.choice.single_row");
				case "particles":
					return StudioText.Get("effects.module.choice.particles");
				case "ribbon":
					return StudioText.Get("effects.module.choice.ribbon");
				case "stretch":
					return StudioText.Get("effects.module.choice.stretch");
				case "tile":
					return StudioText.Get("effects.module.choice.tile");
				case "distributePerSegment":
					return StudioText.Get("effects.module.choice.distribute_per_segment");
				case "repeatPerSegment":
					return StudioText.Get("effects.module.choice.repeat_per_segment");
				case "alpha":
					return StudioText.Get("effects.module.choice.alpha");
				case "additive":
					return StudioText.Get("effects.module.choice.additive");
				case "multiply":
					return StudioText.Get("effects.module.choice.multiply");
				case "premultiplied":
					return StudioText.Get("effects.module.choice.premultiplied");
				case "billboard":
					return StudioText.Get("effects.module.choice.billboard");
				case "stretched":
					return StudioText.Get("effects.module.choice.stretched");
				case "horizontal":
					return StudioText.Get("effects.module.choice.horizontal");
				case "vertical":
					return StudioText.Get("effects.module.choice.vertical");
				case "none":
					return StudioText.Get("effects.module.choice.none");
				case "distance":
					return StudioText.Get("effects.module.choice.distance");
				case "oldestFirst":
					return StudioText.Get("effects.module.choice.oldest_first");
				case "youngestFirst":
					return StudioText.Get("effects.module.choice.youngest_first");
				case "view":
					return StudioText.Get("effects.module.choice.view");
				case "facing":
					return StudioText.Get("effects.module.choice.facing");
				case "velocity":
					return StudioText.Get("effects.module.choice.velocity");
				case "initial":
					return StudioText.Get("effects.module.choice.initial");
				case "current":
					return StudioText.Get("effects.module.choice.current");
				default:
					return name;
			}
		}
	}
}
