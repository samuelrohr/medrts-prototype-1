using Godot;

namespace MedievalRts;

/// <summary>Shows how long frames take. The worst frame matters as much as the average.</summary>
public partial class FrameTimeLabel : Label
{
	private const double RefreshSeconds = 0.5;

	private double _time;
	private double _worst;
	private int _frames;

	public override void _Process(double delta)
	{
		_time += delta;
		_worst = Mathf.Max(_worst, delta);
		_frames++;
		if (_time < RefreshSeconds) return;

		double average = _time / _frames;
		Text = $"{1.0 / average:F0} frames per second\naverage {average * 1000.0:F1} ms, worst {_worst * 1000.0:F1} ms";
		_time = 0.0;
		_worst = 0.0;
		_frames = 0;
	}
}
