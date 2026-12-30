namespace Ironhide.Legends.Model.Game.Simulation
{
	/// <summary>The time source combat logic reads instead of UnityEngine.Time.</summary>
	public interface ISimClock
	{
		float Time { get; }

		float DeltaTime { get; }

		float TimeSinceLevelLoad { get; }

		int FrameCount { get; }
	}

	/// <summary>Reads Unity's own frame clock, so scene play behaves exactly as before.</summary>
	public sealed class UnityClock : ISimClock
	{
		public static readonly UnityClock Instance = new UnityClock();

		public float Time => UnityEngine.Time.time;

		public float DeltaTime => UnityEngine.Time.deltaTime;

		public float TimeSinceLevelLoad => UnityEngine.Time.timeSinceLevelLoad;

		public int FrameCount => UnityEngine.Time.frameCount;
	}

	/// <summary>A clock that only moves when stepped, for headless simulation.</summary>
	public sealed class SteppedClock : ISimClock
	{
		public float Time { get; private set; }

		public float DeltaTime { get; private set; }

		public float TimeSinceLevelLoad => Time;

		public int FrameCount { get; private set; }

		/// <summary>Advances one simulation frame by deltaTime seconds.</summary>
		public void Step(float deltaTime)
		{
			DeltaTime = deltaTime;
			Time += deltaTime;
			FrameCount++;
		}
	}
}
