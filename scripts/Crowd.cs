using Godot;

namespace MedievalRts;

/// <summary>
/// Many people drawn in one go with a MultiMesh. It only knows where they are.
/// Formation and Villagers decide where they walk.
/// </summary>
public partial class Crowd : MultiMeshInstance3D
{
	public const float PersonHeight = 1.8f;

	/// <summary>X is east, Y is south. Height comes from the map, so moving is a 2D problem.</summary>
	public Vector2[] Positions { get; private set; } = null!;

	private Vector2[] _previous = null!; // Where everyone was one physics tick ago.
	private Map _map = null!;
	private StandardMaterial3D _material = null!;

	public static Crowd Create(Map map, Vector2[] positions, Color color)
	{
		var crowd = new Crowd
		{
			Name = "Crowd",
			Positions = positions,
			_previous = (Vector2[])positions.Clone(),
			_map = map,
			_material = new StandardMaterial3D
			{
				AlbedoColor = color,
				Emission = color,
				EmissionEnergyMultiplier = 1.2f,
			},
		};
		crowd.Multimesh = new MultiMesh
		{
			TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
			Mesh = new CapsuleMesh
			{
				Height = PersonHeight,
				Radius = 0.35f,
				RadialSegments = 8,
				Rings = 2,
				Material = crowd._material,
			},
			InstanceCount = positions.Length, // Must come after TransformFormat.
		};
		return crowd;
	}

	public void SetHighlighted(bool highlighted) => _material.EmissionEnabled = highlighted;

	/// <summary>Call at the start of every physics tick, before changing Positions.</summary>
	public void RememberPositions() => Positions.CopyTo(_previous, 0);

	public Vector3 MiddleOf(Vector2 position) =>
		new(position.X, _map.HeightAt(position.X, position.Y) + PersonHeight / 2f, position.Y);

	// Drawing runs every frame. It blends between the last two ticks, so movement
	// stays smooth when there are more frames than ticks.
	public override void _Process(double delta)
	{
		float blend = (float)Engine.GetPhysicsInterpolationFraction();
		for (int i = 0; i < Positions.Length; i++)
		{
			Vector2 position = _previous[i].Lerp(Positions[i], blend);
			Multimesh.SetInstanceTransform(i, new Transform3D(Basis.Identity, MiddleOf(position)));
		}
	}
}
