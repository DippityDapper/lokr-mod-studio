using Ironhide.Legends.Scripting;

/// <summary>The vault mod's door (FixtureDoor, another mod's class this mod depends on) that also signals "loud" as it opens.</summary>
public class FixtureLoudDoor : FixtureDoor
{
	public override void OnSignal(Thing thing, string signal)
	{
		bool shut = Thing.State != "open";
		base.OnSignal(thing, signal);
		if (shut && Thing.State == "open")
		{
			Thing.Signal("loud");
		}
	}
}
