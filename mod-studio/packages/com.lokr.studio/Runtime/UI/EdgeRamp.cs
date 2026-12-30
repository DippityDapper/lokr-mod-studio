using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Makes a picture see-through from one edge to the other: whole at its top (or its bottom), gone at the other, through its vertices' alpha.</summary>
	public sealed class EdgeRamp : BaseMeshEffect
	{
		/// <summary>Whether the picture is whole at its top (else at its bottom).</summary>
		public bool opaqueAtTop;

		private readonly List<UIVertex> vertices = new List<UIVertex>();

		/// <summary>Sets each vertex's alpha by its height in the picture.</summary>
		public override void ModifyMesh(VertexHelper mesh)
		{
			if (!IsActive() || mesh.currentVertCount == 0)
			{
				return;
			}
			vertices.Clear();
			mesh.GetUIVertexStream(vertices);
			float low = float.MaxValue;
			float high = float.MinValue;
			foreach (UIVertex vertex in vertices)
			{
				low = Mathf.Min(low, vertex.position.y);
				high = Mathf.Max(high, vertex.position.y);
			}
			float span = Mathf.Max(0.001f, high - low);
			for (int i = 0; i < vertices.Count; i++)
			{
				UIVertex vertex = vertices[i];
				float up = (vertex.position.y - low) / span;
				Color32 colour = vertex.color;
				colour.a = (byte)Mathf.RoundToInt(colour.a * (opaqueAtTop ? up : 1f - up));
				vertex.color = colour;
				vertices[i] = vertex;
			}
			mesh.Clear();
			mesh.AddUIVertexTriangleStream(vertices);
		}
	}
}
