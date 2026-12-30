using System.Collections.Generic;
using Godot;

namespace MedievalRts;

/// <summary>
/// Builds the ground and obstacles when the game starts. One unit is one metre.
/// The map is centred on the origin, so it runs from -Size/2 to +Size/2 on X and Z.
/// </summary>
public partial class Map : Node3D
{
	[Export] public float Size { get; set; } = 3000f;
	[Export] public float HillHeight { get; set; } = 14f;
	[Export] public int ObstacleCount { get; set; } = 720;
	/// <summary>No obstacles this close to the middle, so the armies have room to stand.</summary>
	[Export] public float ClearRadius { get; set; } = 90f;
	[Export] public int Seed { get; set; } = 1066;

	// The ground is split in chunks so Godot can skip the ones the camera does not see.
	// Their size is fixed, so a larger map gets more chunks and keeps the same detail.
	private const float ChunkSize = 100f;
	private const int CellsPerChunk = 25;

	// Half the diagonal of a box (6.4 m) plus half the diagonal of a formation (5.9 m).
	private const float ObstacleClearance = 12.5f;

	private readonly FastNoiseLite _noise = new();
	private readonly List<Vector3> _obstacles = new();

	public Pathfinder Pathfinder { get; private set; } = null!;

	public override void _Ready()
	{
		_noise.Seed = Seed;
		_noise.Frequency = 0.005f;
		_noise.FractalOctaves = 3;

		BuildGround();
		BuildObstacles();
		Pathfinder = new Pathfinder(Size, _obstacles, ObstacleClearance);
	}

	/// <summary>Height of the ground at a point. Units will use this to stand on hills.</summary>
	public float HeightAt(float x, float z) => _noise.GetNoise2D(x, z) * HillHeight;

	/// <summary>
	/// Where a line from the camera meets the ground, or null when it misses the map.
	/// It walks along the line until it is under the ground, then narrows it down.
	/// </summary>
	public Vector3? FindGround(Vector3 start, Vector3 direction)
	{
		const float step = 2f;
		const float maxDistance = 500f;

		for (float far = step; far <= maxDistance; far += step)
		{
			if (!IsUnderGround(start + direction * far)) continue;

			float near = far - step;
			for (int i = 0; i < 8; i++)
			{
				float middle = (near + far) / 2f;
				if (IsUnderGround(start + direction * middle)) far = middle;
				else near = middle;
			}

			Vector3 point = start + direction * far;
			bool onMap = Mathf.Abs(point.X) <= Size / 2f && Mathf.Abs(point.Z) <= Size / 2f;
			return onMap ? point : null;
		}
		return null;
	}

	private bool IsUnderGround(Vector3 point) => point.Y < HeightAt(point.X, point.Z);

	private void BuildGround()
	{
		var material = new StandardMaterial3D
		{
			VertexColorUseAsAlbedo = true,
			VertexColorIsSrgb = true,
			Roughness = 1f,
		};

		int chunksPerSide = Mathf.CeilToInt(Size / ChunkSize);
		for (int row = 0; row < chunksPerSide; row++)
		{
			for (int column = 0; column < chunksPerSide; column++)
			{
				var corner = new Vector2(column * ChunkSize - Size / 2f, row * ChunkSize - Size / 2f);
				AddChild(new MeshInstance3D
				{
					Name = $"Ground_{column}_{row}",
					Mesh = BuildChunkMesh(corner),
					MaterialOverride = material,
				});
			}
		}
	}

	private ArrayMesh BuildChunkMesh(Vector2 corner)
	{
		const int pointsPerSide = CellsPerChunk + 1;
		const float cellSize = ChunkSize / CellsPerChunk;

		var vertices = new Vector3[pointsPerSide * pointsPerSide];
		var normals = new Vector3[vertices.Length];
		var colors = new Color[vertices.Length];

		for (int row = 0; row < pointsPerSide; row++)
		{
			for (int column = 0; column < pointsPerSide; column++)
			{
				int i = row * pointsPerSide + column;
				float x = corner.X + column * cellSize;
				float z = corner.Y + row * cellSize;
				float height = HeightAt(x, z);

				vertices[i] = new Vector3(x, height, z);
				normals[i] = NormalAt(x, z);
				colors[i] = GroundColor(height);
			}
		}

		// Two triangles per cell. Godot draws the side where the corners go clockwise.
		var indices = new int[CellsPerChunk * CellsPerChunk * 6];
		int next = 0;
		for (int row = 0; row < CellsPerChunk; row++)
		{
			for (int column = 0; column < CellsPerChunk; column++)
			{
				int topLeft = row * pointsPerSide + column;
				int bottomLeft = topLeft + pointsPerSide;

				indices[next++] = topLeft;
				indices[next++] = topLeft + 1;
				indices[next++] = bottomLeft + 1;
				indices[next++] = topLeft;
				indices[next++] = bottomLeft + 1;
				indices[next++] = bottomLeft;
			}
		}

		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = vertices;
		arrays[(int)Mesh.ArrayType.Normal] = normals;
		arrays[(int)Mesh.ArrayType.Color] = colors;
		arrays[(int)Mesh.ArrayType.Index] = indices;

		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
		return mesh;
	}

	// The normal is the direction the ground faces. Light uses it to shade the hills.
	private Vector3 NormalAt(float x, float z)
	{
		const float step = 1f;
		float slopeX = HeightAt(x - step, z) - HeightAt(x + step, z);
		float slopeZ = HeightAt(x, z - step) - HeightAt(x, z + step);
		return new Vector3(slopeX, 2f * step, slopeZ).Normalized();
	}

	private Color GroundColor(float height)
	{
		var valley = new Color("4f6b35");
		var hilltop = new Color("a3a564");
		float amount = Mathf.Clamp(height / HillHeight + 0.5f, 0f, 1f);
		return valley.Lerp(hilltop, amount);
	}

	private void BuildObstacles()
	{
		var random = new RandomNumberGenerator { Seed = (ulong)Seed };
		var mesh = new BoxMesh
		{
			Size = new Vector3(10f, 6f, 8f),
			Material = new StandardMaterial3D { AlbedoColor = new Color("8a6a4a") },
		};

		float limit = Size / 2f - 20f;
		for (int i = 0; i < ObstacleCount; i++)
		{
			float x = random.RandfRange(-limit, limit);
			float z = random.RandfRange(-limit, limit);
			float turn = random.RandfRange(0f, Mathf.Tau);
			if (new Vector2(x, z).Length() < ClearRadius) continue;

			_obstacles.Add(new Vector3(x, 0f, z));
			AddChild(new MeshInstance3D
			{
				Name = $"Obstacle_{i}",
				Mesh = mesh,
				Position = new Vector3(x, HeightAt(x, z) + 2f, z),
				Rotation = new Vector3(0f, turn, 0f),
			});
		}
	}
}
