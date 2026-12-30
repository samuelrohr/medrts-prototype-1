using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MedievalRts;

/// <summary>
/// Turns the mouse into orders. Left click selects a formation, dragging a box selects
/// all formations in it, and right click sends the selected ones.
/// </summary>
public partial class PlayerOrders : CanvasLayer
{
	[Export] public Map Map { get; set; } = null!;
	[Export] public Camera3D Camera { get; set; } = null!;
	[Export] public Node Formations { get; set; } = null!;

	private const float DragPixels = 8f; // A smaller movement still counts as a click.

	private readonly List<Formation> _selected = new();
	private Panel _box = null!;
	private Vector2? _dragStart;

	public override void _Ready() => _box = GetNode<Panel>("SelectionBox");

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventMouseMotion motion && _dragStart != null)
			ShowBox(BoxTo(motion.Position));

		if (@event is not InputEventMouseButton click) return;

		if (click is { ButtonIndex: MouseButton.Left, Pressed: true })
			_dragStart = click.Position;
		else if (click is { ButtonIndex: MouseButton.Left, Pressed: false } && _dragStart != null)
			FinishSelection(click.Position);
		else if (click is { ButtonIndex: MouseButton.Right, Pressed: true })
			SendSelected(click.Position);
	}

	private void FinishSelection(Vector2 mouse)
	{
		Rect2 box = BoxTo(mouse);
		_dragStart = null;
		_box.Visible = false;

		IEnumerable<Formation> all = Formations.GetChildren().OfType<Formation>();
		if (IsDrag(box))
		{
			Select(all.Where(formation => box.HasPoint(OnScreen(formation.Center))));
			return;
		}

		// The mouse is a point on a flat screen. Behind it lies a whole line in the 3D world.
		Vector3 rayStart = Camera.ProjectRayOrigin(mouse);
		Vector3 rayDirection = Camera.ProjectRayNormal(mouse);
		Select(all.Where(formation => formation.IsHitBy(rayStart, rayDirection)).Take(1));
	}

	private void Select(IEnumerable<Formation> formations)
	{
		foreach (Formation formation in _selected) formation.SetSelected(false);
		_selected.Clear();
		_selected.AddRange(formations);
		foreach (Formation formation in _selected) formation.SetSelected(true);
	}

	private void SendSelected(Vector2 mouse)
	{
		if (_selected.Count == 0) return;
		if (Map.FindGround(Camera.ProjectRayOrigin(mouse), Camera.ProjectRayNormal(mouse)) is not Vector3 ground)
			return;

		Send(_selected, new Vector2(ground.X, ground.Z));
	}

	public void Send(List<Formation> group, Vector2 target)
	{
		// One route for the whole group, searched from its middle. Every formation walks
		// beside it and keeps its place, just like soldiers in a formation.
		Vector2 middle = Vector2.Zero;
		foreach (Formation formation in group) middle += formation.Center / group.Count;

		Pathfinder pathfinder = Map.Pathfinder;
		List<Vector2> route = pathfinder.FindPath(pathfinder.ClosestFree(middle), target);
		foreach (Formation formation in group)
			formation.Follow(pathfinder.FollowRoute(formation.Center, route, formation.Center - middle));
	}

	private Vector2 OnScreen(Vector2 point) =>
		Camera.UnprojectPosition(new Vector3(point.X, Map.HeightAt(point.X, point.Y), point.Y));

	private Rect2 BoxTo(Vector2 mouse)
	{
		Vector2 start = _dragStart ?? mouse;
		return new Rect2(start, mouse - start).Abs(); // Abs allows dragging in any direction.
	}

	private static bool IsDrag(Rect2 box) => box.Size.Length() > DragPixels;

	private void ShowBox(Rect2 box)
	{
		_box.Visible = IsDrag(box);
		_box.Position = box.Position;
		_box.Size = box.Size;
	}
}
