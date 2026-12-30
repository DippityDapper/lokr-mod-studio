using TMPro;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Closes up TMP's own "…" where a text cut short ends on a space ("The Unbreakable …" drawn as "The Unbreakable…"): after each text's mesh is made, its ending "…" is moved back over the spaces before it (the line moved by half of that for a centred text, all of it for one aligned right), in every label of the program once hooked (TMP's text-changed event); the label's text is left whole, for the tooltip over a text cut short.</summary>
	public static class TidyEllipsis
	{
		private static bool hooked;

		/// <summary>Hooks it to every TMP text from now on (once; StudioApp does at its start).</summary>
		public static void Hook()
		{
			if (hooked)
			{
				return;
			}
			hooked = true;
			TMPro_EventManager.TEXT_CHANGED_EVENT.Add(Changed);
		}

		private static void Changed(Object changed)
		{
			if (changed is TMP_Text label && label.isTextTruncated && label.overflowMode == TextOverflowModes.Ellipsis && Tidy(label))
			{
				label.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
			}
		}

		/// <summary>The width of the spaces just before a text's ending "…" (TMP's, the last letter shown), in the label's units; 0 when none or the text isn't cut.</summary>
		public static float Gap(TMP_Text label)
		{
			return Ending(label, out int _, out float gap) ? gap : 0f;
		}

		/// <summary>Moves a text's ending "…" back over the spaces before it in the mesh made last (its character info with it), and its line by the part its alignment gives; whether it moved anything (the mesh still to be sent: UpdateVertexData).</summary>
		public static bool Tidy(TMP_Text label)
		{
			if (!Ending(label, out int at, out float gap))
			{
				return false;
			}
			TMP_TextInfo info = label.textInfo;
			int line = info.characterInfo[at].lineNumber;
			HorizontalAlignmentOptions align = line >= 0 && line < info.lineCount ? info.lineInfo[line].alignment : label.horizontalAlignment;
			float share = align == HorizontalAlignmentOptions.Center ? 0.5f : align == HorizontalAlignmentOptions.Right ? 1f : 0f;
			for (int i = 0; i < info.characterCount; i++)
			{
				if (info.characterInfo[i].lineNumber != line)
				{
					continue;
				}
				float by = gap * share - (i == at ? gap : 0f);
				if (Mathf.Abs(by) > 0.0001f)
				{
					Move(info, i, by);
				}
			}
			return true;
		}

		/// <summary>The ending "…" of a cut text (the last letter shown, on its line after spaces) and the width of those spaces.</summary>
		private static bool Ending(TMP_Text label, out int at, out float gap)
		{
			at = -1;
			gap = 0f;
			TMP_TextInfo info = label != null && label.isTextTruncated && label.overflowMode == TextOverflowModes.Ellipsis ? label.textInfo : null;
			if (info == null || info.characterCount < 2)
			{
				return false;
			}
			for (int i = Mathf.Min(info.characterCount, info.characterInfo.Length) - 1; i >= 0; i--)
			{
				if (info.characterInfo[i].isVisible)
				{
					at = i;
					break;
				}
			}
			if (at < 1 || info.characterInfo[at].character != '\u2026')
			{
				return false;
			}
			int first = at;
			while (first > 0 && info.characterInfo[first - 1].lineNumber == info.characterInfo[at].lineNumber && IsSpace(info.characterInfo[first - 1].character))
			{
				first--;
			}
			if (first == at)
			{
				return false;
			}
			gap = info.characterInfo[at].origin - info.characterInfo[first].origin;
			return gap > 0.01f;
		}

		private static bool IsSpace(char c)
		{
			return c == ' ' || c == '\u00a0' || c == '\t' || c == '\u2009' || c == '\u202f';
		}

		private static void Move(TMP_TextInfo info, int i, float by)
		{
			TMP_CharacterInfo character = info.characterInfo[i];
			Vector3 shift = new Vector3(by, 0f, 0f);
			if (character.isVisible)
			{
				int mesh = character.materialReferenceIndex;
				Vector3[] vertices = mesh >= 0 && mesh < info.meshInfo.Length ? info.meshInfo[mesh].vertices : null;
				if (vertices != null && character.vertexIndex >= 0 && character.vertexIndex + 3 < vertices.Length)
				{
					for (int v = 0; v < 4; v++)
					{
						vertices[character.vertexIndex + v] += shift;
					}
				}
			}
			character.origin += by;
			character.xAdvance += by;
			character.topLeft += shift;
			character.topRight += shift;
			character.bottomLeft += shift;
			character.bottomRight += shift;
			character.vertex_BL.position += shift;
			character.vertex_TL.position += shift;
			character.vertex_TR.position += shift;
			character.vertex_BR.position += shift;
			info.characterInfo[i] = character;
		}
	}
}
