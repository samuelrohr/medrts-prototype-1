using System.Collections.Generic;
using Godot;

namespace MedievalRts;

/// <summary>
/// A block of soldiers that moves as one. Only the centre follows a path. Each soldier
/// just walks to their own place around the centre, so 50 soldiers need one path search.
/// </summary>
public partial class Formation : Node3D
{
	[Export] public Map Map { get; set; } = null!;
	[Export] public int Columns { get; set; } = 10;
	[Export] public int Rows { get; set; } = 5;
	[Export] public float Spacing { get; set; } = 1.2f;
	[Export] public float MarchSpeed { get; set; } = 5f;
	[Export] public Color TeamColor { get; set; } = new("3b62b5");

	private const float CatchUpFactor = 1.5f; // Soldiers walk faster than the centre to keep up.
	private const float TurnSpeed = 2.5f;     // Radians per second.
	private const float MaxLag = 3f;          // The centre waits when a soldier is this far behind.

	public Vector2 Center { get; private set; }

	private readonly Queue<Vector2> _path = new();
	private Vector2[] _places = null!; // Offset from the centre, when facing north.
	private float _facing;             // Angle 0 is north, and it grows clockwise.
	private Crowd _soldiers = null!;

	public override void _Ready()
	{
		Center = new Vector2(Position.X, Position.Z);
		_facing = -Rotation.Y;
		Transform = Transform3D.Identity; // Soldiers are drawn in map coordinates.

		CreatePlaces();
		var positions = new Vector2[_places.Length];
		for (int i = 0; i < positions.Length; i++) positions[i] = PlaceOnMap(i);

		_soldiers = Crowd.Create(Map, positions, TeamColor);
		AddChild(_soldiers);
	}

	public void SetSelected(bool selected) => _soldiers.SetHighlighted(selected);

	public void Follow(IEnumerable<Vector2> path)
	{
		_path.Clear();
		foreach (Vector2 corner in path) _path.Enqueue(corner);
	}

	/// <summary>True when a line from the camera passes through one of the soldiers.</summary>
	public bool IsHitBy(Vector3 rayStart, Vector3 rayDirection)
	{
		foreach (Vector2 position in _soldiers.Positions)
		{
			Vector3 middle = _soldiers.MiddleOf(position);
			Vector3 closest = rayStart + rayDirection * (middle - rayStart).Dot(rayDirection);
			if (closest.DistanceTo(middle) < 1f) return true;
		}
		return false;
	}

	// The simulation runs at a fixed 60 ticks per second, whatever the frame rate is.
	public override void _PhysicsProcess(double delta)
	{
		float seconds = (float)delta;
		float lag = MoveSoldiers(seconds);
		if (lag < MaxLag) MoveCenter(seconds);
	}

	private void MoveCenter(float seconds)
	{
		if (_path.Count == 0) return;

		Vector2 corner = _path.Peek();
		Vector2 toCorner = corner - Center;
		if (toCorner.Length() > 0.01f)
		{
			float wanted = Mathf.Atan2(toCorner.X, -toCorner.Y); // North is -Y.
			if (Mathf.Abs(Mathf.AngleDifference(_facing, wanted)) > Mathf.Pi / 2f) TurnAround();
			_facing = Mathf.RotateToward(_facing, wanted, TurnSpeed * seconds);
		}

		Center = Center.MoveToward(corner, MarchSpeed * seconds);
		if (Center.IsEqualApprox(corner)) _path.Dequeue();
	}

	// Everyone turns on the spot and the last row becomes the first. Facing the other way
	// and mirroring the places cancel each other out, so nobody has to change position.
	private void TurnAround()
	{
		_facing += Mathf.Pi;
		for (int i = 0; i < _places.Length; i++) _places[i] = -_places[i];
	}

	/// <summary>Moves every soldier towards their place. Returns the largest distance left.</summary>
	private float MoveSoldiers(float seconds)
	{
		_soldiers.RememberPositions();
		Vector2[] positions = _soldiers.Positions;

		float step = MarchSpeed * CatchUpFactor * seconds;
		float largest = 0f;
		for (int i = 0; i < positions.Length; i++)
		{
			Vector2 place = PlaceOnMap(i);
			positions[i] = positions[i].MoveToward(place, step);
			largest = Mathf.Max(largest, positions[i].DistanceTo(place));
		}
		return largest;
	}

	private Vector2 PlaceOnMap(int soldier) => Center + _places[soldier].Rotated(_facing);

	private void CreatePlaces()
	{
		_places = new Vector2[Columns * Rows];
		var middle = new Vector2(Columns - 1, Rows - 1) / 2f;
		for (int i = 0; i < _places.Length; i++)
			_places[i] = (new Vector2(i % Columns, i / Columns) - middle) * Spacing;
	}
}
