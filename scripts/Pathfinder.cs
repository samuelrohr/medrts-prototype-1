using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;

namespace MedievalRts;

/// <summary>
/// Finds a way around obstacles on a grid laid over the map. This is a plain C# class,
/// not a node: it has no place on the map and nothing to draw.
/// </summary>
public class Pathfinder
{
	private const float CellSize = 4f;

	/// <summary>Totals since the start, for the benchmark.</summary>
	public double SearchMs => _watch.Elapsed.TotalMilliseconds;
	public int Searches { get; private set; }

	private readonly Stopwatch _watch = new();
	private readonly AStarGrid2D _grid = new();
	private readonly bool[,] _blocked;
	private readonly int _cellsPerSide;
	private readonly float _halfMap;

	/// <param name="clearance">Free space to keep around each obstacle centre, in metres.</param>
	public Pathfinder(float mapSize, IEnumerable<Vector3> obstacles, float clearance)
	{
		_halfMap = mapSize / 2f;
		_cellsPerSide = Mathf.FloorToInt(mapSize / CellSize);
		_blocked = new bool[_cellsPerSide, _cellsPerSide];

		_grid.Region = new Rect2I(0, 0, _cellsPerSide, _cellsPerSide);
		_grid.CellSize = new Vector2(CellSize, CellSize);
		_grid.Offset = new Vector2(CellSize / 2f - _halfMap, CellSize / 2f - _halfMap);
		_grid.DiagonalMode = AStarGrid2D.DiagonalModeEnum.OnlyIfNoObstacles;
		_grid.Update();

		foreach (Vector3 obstacle in obstacles)
			Block(new Vector2(obstacle.X, obstacle.Z), clearance);
	}

	/// <summary>
	/// Corners to walk through, without the starting point. If the target is blocked,
	/// the path ends at the closest free place.
	/// </summary>
	public List<Vector2> FindPath(Vector2 from, Vector2 to)
	{
		Searches++;
		_watch.Start();
		List<Vector2> path = Search(from, to);
		_watch.Stop();
		return path;
	}

	private List<Vector2> Search(Vector2 from, Vector2 to)
	{
		// Never search for a blocked target. The search cannot reach it, so it would try
		// every cell of the map before giving up.
		to = ClosestFree(to);
		Vector2[] points = _grid.GetPointPath(CellAt(from), CellAt(to), allowPartialPath: true);
		var corners = new List<Vector2>();
		if (points.Length == 0) return corners;

		// The last point is the middle of a cell. Use the exact target when it is free.
		if (CellAt(to) == CellAt(points[^1]) && !IsBlocked(to)) points[^1] = to;

		// Grid paths zigzag. Skip points for as long as we can walk in a straight line.
		Vector2 current = from;
		int next = 0;
		while (next < points.Length)
		{
			while (next + 1 < points.Length && IsLineFree(current, points[next + 1])) next++;
			current = points[next];
			corners.Add(current);
			next++;
		}
		return corners;
	}

	/// <summary>
	/// The way for one formation in a group. It walks beside the group's route, always at
	/// the same offset, and only searches for a way around the obstacles it meets itself.
	/// </summary>
	public List<Vector2> FollowRoute(Vector2 from, List<Vector2> route, Vector2 offset)
	{
		var corners = new List<Vector2>();
		Vector2 current = from;
		foreach (Vector2 corner in route)
		{
			Vector2 next = ClosestFree(KeepOnMap(corner + offset));
			AddLeg(corners, current, next);
			current = next;
		}
		return corners;
	}

	// Walks along a straight line and replaces every blocked part with a short detour.
	private void AddLeg(List<Vector2> corners, Vector2 from, Vector2 to)
	{
		int steps = StepsBetween(from, to);
		Vector2 lastFree = from;
		bool inObstacle = false;
		for (int i = 1; i <= steps; i++)
		{
			Vector2 point = from.Lerp(to, i / (float)steps);
			if (IsBlocked(point))
			{
				inObstacle = true;
				continue;
			}
			if (inObstacle)
			{
				corners.Add(lastFree);
				corners.AddRange(FindPath(lastFree, point));
				inObstacle = false;
			}
			lastFree = point;
		}
		corners.Add(to);
	}

	/// <summary>The point itself when it is free, or the middle of a free cell nearby.</summary>
	public Vector2 ClosestFree(Vector2 point)
	{
		if (!IsBlocked(point)) return point;

		// Look in growing circles until a free cell turns up.
		for (float distance = CellSize; distance < _halfMap; distance += CellSize)
		{
			for (int i = 0; i < 16; i++)
			{
				Vector2 candidate = point + Vector2.FromAngle(i * Mathf.Tau / 16f) * distance;
				if (!IsBlocked(candidate)) return _grid.GetPointPosition(CellAt(candidate));
			}
		}
		return point;
	}

	private void Block(Vector2 center, float radius)
	{
		// A formation can stand anywhere in a free cell, not only in its middle.
		radius += CellSize * 0.71f; // Half the diagonal of a cell.

		Vector2I first = CellAt(center - new Vector2(radius, radius));
		Vector2I last = CellAt(center + new Vector2(radius, radius));
		for (int x = first.X; x <= last.X; x++)
		{
			for (int y = first.Y; y <= last.Y; y++)
			{
				var cell = new Vector2I(x, y);
				if (_grid.GetPointPosition(cell).DistanceTo(center) > radius) continue;
				_blocked[x, y] = true;
				_grid.SetPointSolid(cell);
			}
		}
	}

	private bool IsLineFree(Vector2 from, Vector2 to)
	{
		int steps = StepsBetween(from, to);
		for (int i = 1; i <= steps; i++)
			if (IsBlocked(from.Lerp(to, i / (float)steps))) return false;
		return true;
	}

	private static int StepsBetween(Vector2 from, Vector2 to) =>
		Mathf.CeilToInt(from.DistanceTo(to) / (CellSize / 4f));

	private Vector2 KeepOnMap(Vector2 point) =>
		point.Clamp(new Vector2(-_halfMap, -_halfMap), new Vector2(_halfMap, _halfMap));

	private bool IsBlocked(Vector2 point)
	{
		Vector2I cell = CellAt(point);
		return _blocked[cell.X, cell.Y];
	}

	private Vector2I CellAt(Vector2 point) => new(CellIndex(point.X), CellIndex(point.Y));

	private int CellIndex(float value) =>
		Math.Clamp(Mathf.FloorToInt((value + _halfMap) / CellSize), 0, _cellsPerSide - 1);
}
