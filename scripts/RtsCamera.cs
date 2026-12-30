using Godot;

namespace MedievalRts;

/// <summary>
/// The point on the ground that the camera looks at. The Camera3D is a child, so moving
/// this node moves the view. This node only turns left and right (45 degrees), the child
/// only tilts down (30 degrees), and that gives the isometric angle.
/// </summary>
public partial class RtsCamera : Node3D
{
	[Export] public Map Map { get; set; } = null!;

	/// <summary>Screen heights per second, so the speed feels the same at every zoom.</summary>
	[Export] public float MoveSpeed { get; set; } = 1.2f;
	[Export] public float EdgePixels { get; set; } = 12f;
	[Export] public float MinZoom { get; set; } = 20f;
	[Export] public float MaxZoom { get; set; } = 200f;

	private const float ZoomStep = 0.88f;
	private const float ZoomSmoothing = 12f;

	private Camera3D _camera = null!;
	private float _targetZoom;
	private bool _mouseInWindow;

	public override void _Ready()
	{
		_camera = GetNode<Camera3D>("Camera3D");
		_targetZoom = _camera.Size;
	}

	public override void _Notification(int what)
	{
		if (what == NotificationWMMouseEnter) _mouseInWindow = true;
		if (what == NotificationWMMouseExit) _mouseInWindow = false;
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { Pressed: true } click) return;

		if (click.ButtonIndex == MouseButton.WheelUp) _targetZoom *= ZoomStep;
		if (click.ButtonIndex == MouseButton.WheelDown) _targetZoom /= ZoomStep;
		_targetZoom = Mathf.Clamp(_targetZoom, MinZoom, MaxZoom);
	}

	public override void _Process(double delta)
	{
		float seconds = (float)delta;

		// Without perspective, zooming means showing more or fewer metres (Size),
		// not moving the camera closer.
		_camera.Size = Mathf.Lerp(_camera.Size, _targetZoom, 1f - Mathf.Exp(-ZoomSmoothing * seconds));

		Vector2 input = Input.GetVector("camera_left", "camera_right", "camera_forward", "camera_back");
		input = (input + EdgeDirection()).LimitLength();

		// Basis turns "right on the screen" into the matching direction on the map.
		Vector3 direction = Basis * new Vector3(input.X, 0f, input.Y);
		Vector3 position = Position + direction * (MoveSpeed * _camera.Size * seconds);

		float limit = Map.Size / 2f;
		position.X = Mathf.Clamp(position.X, -limit, limit);
		position.Z = Mathf.Clamp(position.Z, -limit, limit);
		Position = position;
	}

	private Vector2 EdgeDirection()
	{
		if (!_mouseInWindow || !GetWindow().HasFocus()) return Vector2.Zero;

		Vector2 mouse = GetViewport().GetMousePosition();
		Vector2 screen = GetViewport().GetVisibleRect().Size;
		var direction = Vector2.Zero;

		if (mouse.X < EdgePixels) direction.X -= 1f;
		if (mouse.X > screen.X - EdgePixels) direction.X += 1f;
		if (mouse.Y < EdgePixels) direction.Y -= 1f;
		if (mouse.Y > screen.Y - EdgePixels) direction.Y += 1f;
		return direction;
	}
}
