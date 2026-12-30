using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace MedievalRts;

/// <summary>
/// Measures frame times. It does nothing in a normal game. Start it with arguments after "--":
/// --benchmark formations=12 villagers=400 [spread] [fullscreen] [zoom=200]
/// With "spread" everyone is scattered over the map and the camera travels across it.
/// </summary>
public partial class Benchmark : Node
{
	private const double WarmUpSeconds = 2.0;
	private const double RecordSeconds = 8.0;
	private const double SecondsBetweenOrders = 3.0;
	private const double SlowFrameMs = 5.0;

	private record Frame(double Ms, int Collections, double SearchMs, int Searches, bool Order);

	private readonly List<Frame> _frames = new();
	private readonly RandomNumberGenerator _random = new() { Seed = 42 };
	private string[] _arguments = Array.Empty<string>();
	private bool _spread;
	private double _time;
	private double _nextOrder = 1.0;
	private bool _orderGiven;
	private ulong _lastFrame;
	private int _collections;
	private double _searchMs;
	private int _searches;

	// Runs before _Ready of the other nodes, so the numbers can still be changed.
	public override void _EnterTree()
	{
		_arguments = OS.GetCmdlineUserArgs();
		if (!_arguments.Contains("--benchmark"))
		{
			SetProcess(false);
			return;
		}

		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; // 1.5 instead of 1,5.
		_spread = _arguments.Contains("spread");
		var armies = GetNode<Armies>("../Armies");
		var villagers = GetNode<Villagers>("../Villagers");
		var map = GetNode<Map>("../Map");
		armies.FormationsPerArmy = Number("formations", 12);
		villagers.Count = Number("villagers", 400);
		villagers.Position = Vector3.Zero;
		if (_spread)
		{
			armies.ScatterRadius = map.Size * 0.45f;
			villagers.HomeRadius = map.Size * 0.4f;
		}
		GetNode<Camera3D>("../CameraRig/Camera3D").Size = Number("zoom", 200);

		Window window = GetWindow();
		window.MousePassthrough = true; // The real mouse must not disturb the test.
		if (_arguments.Contains("fullscreen")) window.Mode = Window.ModeEnum.ExclusiveFullscreen;
	}

	public override void _Process(double delta)
	{
		ulong now = Time.GetTicksUsec();
		double ms = (now - _lastFrame) / 1000.0;
		_lastFrame = now;
		if (_time == 0.0) ms = 0.0; // The first frame would count the loading time.
		_time += ms / 1000.0 + 1e-9;
		if (_spread) MoveCamera();

		Pathfinder pathfinder = GetNode<Map>("../Map").Pathfinder;
		int collections = GC.CollectionCount(0);
		if (_time > WarmUpSeconds)
			_frames.Add(new Frame(ms, collections - _collections, pathfinder.SearchMs - _searchMs,
				pathfinder.Searches - _searches, _orderGiven));
		_collections = collections;
		_searchMs = pathfinder.SearchMs;
		_searches = pathfinder.Searches;

		_orderGiven = _time > _nextOrder;
		if (_orderGiven)
		{
			_nextOrder += SecondsBetweenOrders;
			GiveOrders();
		}

		if (_time < WarmUpSeconds + RecordSeconds) return;
		Report();
		GetTree().Quit();
	}

	private void MoveCamera()
	{
		const float radius = 900f;
		const float speed = 240f; // Metres per second, as fast as a player scrolls when zoomed out.
		Vector2 place = Vector2.FromAngle((float)_time * speed / radius) * radius;
		GetNode<Node3D>("../CameraRig").Position = new Vector3(place.X, 0f, place.Y);
	}

	private void GiveOrders()
	{
		var orders = GetNode<PlayerOrders>("../PlayerOrders");
		List<Formation> all = GetNode("../Armies").GetChildren().OfType<Formation>().ToList();
		if (!_spread)
		{
			orders.Send(all, new Vector2(_random.RandfRange(-30f, 30f), _random.RandfRange(-30f, 30f)));
			return;
		}
		float limit = GetNode<Map>("../Map").Size * 0.45f;
		orders.Send(all, new Vector2(_random.RandfRange(-limit, limit), _random.RandfRange(-limit, limit)));
	}

	private void Report()
	{
		double[] sorted = _frames.Select(frame => frame.Ms).Order().ToArray();
		int people = Number("formations", 12) * 100 + Number("villagers", 400);
		Print($"RESULT people={people} {(_spread ? "spread" : "on-screen")} size={GetWindow().Size} " +
			$"debug={OS.IsDebugBuild()} avg={sorted.Average():F2} p99={sorted[(int)(sorted.Length * 0.99)]:F2} " +
			$"worst={sorted[^1]:F2} frames={sorted.Length} slow={sorted.Count(ms => ms > SlowFrameMs)}");
		foreach (Frame slow in _frames.Where(frame => frame.Ms > SlowFrameMs).OrderByDescending(f => f.Ms).Take(12))
			Print($"  slow {slow.Ms:F1} ms: collections={slow.Collections} searches={slow.Searches} " +
				$"search={slow.SearchMs:F1} ms order={slow.Order}");
	}

	private static void Print(string text) => GD.Print(text);

	private int Number(string name, int fallback)
	{
		string? argument = _arguments.FirstOrDefault(text => text.StartsWith(name + "="));
		return argument == null ? fallback : int.Parse(argument[(name.Length + 1)..]);
	}
}
