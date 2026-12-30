using System.Collections.Generic;
using Godot;

namespace MedievalRts;

/// <summary>
/// People who walk between random places in their village. Unlike soldiers, every villager
/// has their own path, because they all go somewhere else.
/// </summary>
public partial class Villagers : Node3D
{
	[Export] public Map Map { get; set; } = null!;
	[Export] public int Count { get; set; } = 800;
	/// <summary>How far people walk from home.</summary>
	[Export] public float VillageRadius { get; set; } = 80f;
	/// <summary>How far homes are from the middle. 0 means everyone lives in one village.</summary>
	[Export] public float HomeRadius { get; set; }
	[Export] public float WalkSpeed { get; set; } = 2.5f;

	private readonly RandomNumberGenerator _random = new() { Seed = 7 };
	private Queue<Vector2>[] _paths = null!;
	private Vector2[] _homes = null!;
	private Crowd _people = null!;

	public override void _Ready()
	{
		var center = new Vector2(Position.X, Position.Z);
		Position = Vector3.Zero; // People are drawn in map coordinates.

		var positions = new Vector2[Count];
		_homes = new Vector2[Count];
		_paths = new Queue<Vector2>[Count];
		for (int i = 0; i < Count; i++)
		{
			_homes[i] = RandomPlace(center, HomeRadius);
			positions[i] = Map.Pathfinder.ClosestFree(RandomPlace(_homes[i], VillageRadius));
			_paths[i] = new Queue<Vector2>();
		}

		_people = Crowd.Create(Map, positions, new Color("e0cf9c"));
		AddChild(_people);
	}

	public override void _PhysicsProcess(double delta)
	{
		_people.RememberPositions();
		Vector2[] positions = _people.Positions;
		float step = WalkSpeed * (float)delta;

		for (int i = 0; i < positions.Length; i++)
		{
			Queue<Vector2> path = _paths[i];
			if (path.Count == 0)
			{
				foreach (Vector2 corner in Map.Pathfinder.FindPath(positions[i], RandomPlace(_homes[i], VillageRadius)))
					path.Enqueue(corner);
				continue;
			}

			positions[i] = positions[i].MoveToward(path.Peek(), step);
			if (positions[i].IsEqualApprox(path.Peek())) path.Dequeue();
		}
	}

	private Vector2 RandomPlace(Vector2 middle, float radius)
	{
		// The square root spreads people evenly. Without it they crowd in the middle.
		float distance = radius * Mathf.Sqrt(_random.Randf());
		return middle + Vector2.FromAngle(_random.Randf() * Mathf.Tau) * distance;
	}
}
