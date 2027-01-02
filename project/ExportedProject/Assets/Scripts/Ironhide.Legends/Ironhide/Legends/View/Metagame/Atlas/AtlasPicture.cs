using UnityEngine;
using UnityEngine.UI;

namespace Ironhide.Legends.View.Metagame.Atlas
{
	/// <summary>Plays a mod's animated picture on an image of the atlas (a polaroid's picture, one of the atlas's parts) in a loop, from its first frame each time it is switched on (a polaroid's state shown again starts it over); a still picture needs none.</summary>
	public sealed class AtlasPicture : MonoBehaviour
	{
		/// <summary>The image it draws on.</summary>
		public Image image;

		/// <summary>Its frames in order.</summary>
		public Sprite[] frames = new Sprite[0];

		/// <summary>Frames a second.</summary>
		public float fps = 12f;

		private float started;

		/// <summary>The frame shown.</summary>
		public int Frame { get; private set; }

		/// <summary>Puts a picture on an image: its first frame, and when it has more, this played on the image's object.</summary>
		public static void Show(Image image, AtlasPictures.Frames picture)
		{
			image.sprite = picture.frames[0];
			AtlasPicture playing = image.GetComponent<AtlasPicture>();
			if (picture.frames.Length < 2)
			{
				if (playing != null)
				{
					Destroy(playing);
				}
				return;
			}
			if (playing == null)
			{
				playing = image.gameObject.AddComponent<AtlasPicture>();
			}
			playing.image = image;
			playing.frames = picture.frames;
			playing.fps = picture.fps;
			playing.started = Time.unscaledTime;
			playing.Frame = 0;
		}

		private void OnEnable()
		{
			started = Time.unscaledTime;
			Draw(0);
		}

		private void Update()
		{
			if (frames.Length > 1 && fps > 0f)
			{
				Draw((int)((Time.unscaledTime - started) * fps) % frames.Length);
			}
		}

		private void Draw(int frame)
		{
			Frame = frame;
			if (image != null && frames.Length > frame && frames[frame] != null)
			{
				image.sprite = frames[frame];
			}
		}
	}
}
