namespace Ironhide.Legends.Model.Content
{
	/// <summary>What a building-block shader is put on, which decides the blocks it takes (ShaderBlocks.GoesOn).</summary>
	public enum ShaderBlockTarget
	{
		/// <summary>A sprite effect or projectile (fx.json, projectile.json): every block.</summary>
		Effect,

		/// <summary>A unit's body (its definition's "shader"): no warp, frames or mask.</summary>
		Unit,

		/// <summary>A particle layer's renderer: no warp.</summary>
		ParticleLayer
	}
}
