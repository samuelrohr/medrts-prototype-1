using Godot;

namespace MedievalRts;

/// <summary>Places two armies that face each other across the middle of the map.</summary>
public partial class Armies : Node3D
{
	[Export] public Map Map { get; set; } = null!;
	[Export] public int FormationsPerArmy { get; set; } = 24;
	[Export] public int FormationsPerLine { get; set; } = 6;
	[Export] public float DistanceBetweenArmies { get; set; } = 60f;

	/// <summary>Above 0, formations start at random places this far from the middle.</summary>
	[Export] public float ScatterRadius { get; set; }

	private readonly RandomNumberGenerator _random = new() { Seed = 11 };

	private const float SideGap = 16f;  // Metres between formation centres, side by side.
	private const float DepthGap = 12f; // Metres between one line and the next.

	public override void _Ready()
	{
		Spawn("Blue", new Color("3b62b5"), side: 1f);
		Spawn("Red", new Color("b03a34"), side: -1f);
	}

	/// <param name="side">1 is the south side, looking north. -1 is the north side, looking south.</param>
	private void Spawn(string team, Color color, float side)
	{
		for (int i = 0; i < FormationsPerArmy; i++)
		{
			float x = (i % FormationsPerLine - (FormationsPerLine - 1) / 2f) * SideGap;
			float z = side * (DistanceBetweenArmies / 2f + i / FormationsPerLine * DepthGap);
			if (ScatterRadius > 0f)
			{
				Vector2 place = Map.Pathfinder.ClosestFree(new Vector2(
					_random.RandfRange(-ScatterRadius, ScatterRadius), _random.RandfRange(-ScatterRadius, ScatterRadius)));
				(x, z) = (place.X, place.Y);
			}
			AddChild(new Formation
			{
				Name = $"{team}{i + 1}",
				Map = Map,
				TeamColor = color,
				Position = new Vector3(x, 0f, z),
				Rotation = new Vector3(0f, side > 0f ? 0f : Mathf.Pi, 0f),
			});
		}
	}
}
