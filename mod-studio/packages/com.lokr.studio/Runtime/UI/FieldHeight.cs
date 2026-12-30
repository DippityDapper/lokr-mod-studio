using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Keeps a text field of several lines between a least and a most height: it grows with its text up to the most, then scrolls inside itself (TMP keeps the caret in view and the wheel scrolls its lines), so a long text never pushes the field past the bottom of the column it is in. While it is typed into, the list it is in (a scrolling column, a dialog's list) follows it: the whole field kept in view when the list's view is tall enough for it, else the caret's line.</summary>
	public sealed class FieldHeight : UIBehaviour, ILayoutElement
	{
		/// <summary>The least height, in canvas units.</summary>
		public float least = 132f;

		/// <summary>The most height, in canvas units.</summary>
		public float most = 280f;

		/// <summary>The room kept between what is followed and the list's edge, in canvas units.</summary>
		public const float FollowMargin = 10f;

		/// <summary>Told the height the field wants each time it changes (a dialog sizing its list with it).</summary>
		public Action<float> Resized;

		private TMP_InputField field;

		private float toldHeight = -1f;

		private int followedCaret = -1;

		private int followedLength = -1;

		private float followedHeight = -1f;

		private int followFrames;

		private readonly Vector3[] corners = new Vector3[4];

		/// <summary>Keeps a field between these heights; returns its keeper.</summary>
		public static FieldHeight Keep(TMP_InputField field, float least, float most)
		{
			FieldHeight keeper = field.GetComponent<FieldHeight>();
			if (keeper == null)
			{
				keeper = field.gameObject.AddComponent<FieldHeight>();
			}
			keeper.field = field;
			keeper.least = least;
			keeper.most = Mathf.Max(least, most);
			LayoutRebuilder.MarkLayoutForRebuild((RectTransform)field.transform);
			return keeper;
		}

		private TMP_InputField Field => field != null ? field : field = GetComponent<TMP_InputField>();

		/// <summary>The smallest width: left to the field.</summary>
		public float minWidth => -1f;

		/// <summary>The preferred width: left to the field.</summary>
		public float preferredWidth => -1f;

		/// <summary>The flexible width: left to the field.</summary>
		public float flexibleWidth => -1f;

		/// <summary>The smallest height: the least.</summary>
		public float minHeight => least;

		/// <summary>The height its text wants, between the least and the most.</summary>
		public float preferredHeight => Mathf.Clamp(Field != null ? Field.preferredHeight : least, least, most);

		/// <summary>The flexible height: none.</summary>
		public float flexibleHeight => 0f;

		/// <summary>Above the field's own and its layout element's.</summary>
		public int layoutPriority => 2;

		/// <summary>Nothing to work out: the field works its sizes out itself.</summary>
		public void CalculateLayoutInputHorizontal()
		{
		}

		/// <summary>Nothing to work out: the field works its sizes out itself.</summary>
		public void CalculateLayoutInputVertical()
		{
		}

		private void Update()
		{
			Settle();
		}

		/// <summary>Has the column laid out again when the text wants another height (it was typed into), and tells Resized; each frame.</summary>
		public void Settle()
		{
			TMP_InputField shown = Field;
			if (shown == null || shown.textComponent == null)
			{
				return;
			}
			float wanted = preferredHeight;
			if (Mathf.Abs(wanted - ((RectTransform)transform).rect.height) > 0.5f)
			{
				LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
			}
			if (!Mathf.Approximately(wanted, toldHeight))
			{
				toldHeight = wanted;
				Resized?.Invoke(wanted);
			}
		}

		/// <summary>While the field is typed into, has the list it is in follow it for a few frames after its caret, text or height changed (its lines and height settle a frame or two after a key).</summary>
		private void LateUpdate()
		{
			TMP_InputField shown = Field;
			if (shown == null || !shown.isFocused)
			{
				followedCaret = -1;
				followFrames = 0;
				return;
			}
			float high = ((RectTransform)transform).rect.height;
			int caret = shown.caretPosition;
			int length = shown.text.Length;
			if (caret != followedCaret || length != followedLength || Mathf.Abs(high - followedHeight) > 0.5f)
			{
				followedCaret = caret;
				followedLength = length;
				followedHeight = high;
				followFrames = 3;
			}
			if (followFrames > 0)
			{
				followFrames--;
				Follow(shown);
			}
		}

		/// <summary>Scrolls the list the field is in so the field is in its view (the caret's line, when the field is taller than the view).</summary>
		public void Follow(TMP_InputField shown)
		{
			ScrollRect list = transform.parent != null ? transform.parent.GetComponentInParent<ScrollRect>() : null;
			if (list == null || !list.vertical || list.content == null)
			{
				return;
			}
			RectTransform view = list.viewport != null ? list.viewport : (RectTransform)list.transform;
			view.GetWorldCorners(corners);
			float margin = FollowMargin * view.lossyScale.y;
			float viewTop = corners[1].y - margin;
			float viewBottom = corners[0].y + margin;
			((RectTransform)transform).GetWorldCorners(corners);
			float top = corners[1].y;
			float bottom = corners[0].y;
			if (top - bottom > viewTop - viewBottom && !CaretLine(shown, ref top, ref bottom))
			{
				return;
			}
			float move = bottom < viewBottom ? viewBottom - bottom : top > viewTop ? viewTop - top : 0f;
			if (Mathf.Abs(move) < 0.01f * view.lossyScale.y)
			{
				return;
			}
			RectTransform content = list.content;
			Vector3 local = content.parent != null ? content.parent.InverseTransformVector(new Vector3(0f, move, 0f)) : new Vector3(0f, move, 0f);
			content.anchoredPosition += new Vector2(0f, local.y);
			list.velocity = Vector2.zero;
		}

		/// <summary>The top and bottom of the caret's line, in world space; false when the text has no lines laid out yet.</summary>
		private static bool CaretLine(TMP_InputField shown, ref float top, ref float bottom)
		{
			TMP_Text text = shown.textComponent;
			TMP_TextInfo info = text != null ? text.textInfo : null;
			if (info == null || info.characterCount == 0 || info.lineCount == 0)
			{
				return false;
			}
			int at = Mathf.Clamp(shown.caretPosition - 1, 0, info.characterCount - 1);
			int line = Mathf.Clamp(info.characterInfo[at].lineNumber, 0, info.lineCount - 1);
			if (info.characterInfo[at].character == '\n' && shown.caretPosition > 0 && line + 1 < info.lineCount)
			{
				line++;
			}
			TMP_LineInfo shownLine = info.lineInfo[line];
			top = text.rectTransform.TransformPoint(new Vector3(0f, shownLine.ascender, 0f)).y;
			bottom = text.rectTransform.TransformPoint(new Vector3(0f, shownLine.descender, 0f)).y;
			return true;
		}
	}
}
