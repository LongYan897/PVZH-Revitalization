using Godot;
using System;
using System.Text;

namespace Pack;

[GlobalClass, Tool]
public partial class TimeLabel : Label
{
    private DateTime _endTime;
    private bool _running;

    public bool IsRunning => _running;

    [Export]
    public int RemainSeconds
    {
        get
        {
            if (!_running) return 0;
            var remain = _endTime - DateTime.Now;
            return remain.TotalSeconds > 0 ? (int)remain.TotalSeconds : 0;
        }
        set => SetRemaining(value);
    }

    public void SetRemaining(int seconds)
    {
        if (seconds <= 0)
        {
            _running = false;
            Text = "0s";
            return;
        }
        _running = true;
        _endTime = DateTime.Now.AddSeconds(seconds);
        Text = Format(TimeSpan.FromSeconds(seconds));
    }

    public void SetEndTime(DateTime endTime) => SetRemaining((int)Math.Max(0, (endTime - DateTime.Now).TotalSeconds));

    public void Stop()
    {
        _running = false;
        Text = "";
    }

    public override void _Process(double delta)
    {
        if (!_running) return;
        var remain = _endTime - DateTime.Now;
        if (remain.TotalSeconds <= 0)
        {
            _running = false;
            Text = "0s";
            return;
        }
        Text = Format(remain);
    }

    public static string Format(TimeSpan t)
    {
        long total = (long)t.TotalSeconds;
        if (total <= 0) return "0s";

        long d = total / 86400;
        long h = (total % 86400) / 3600;
        long m = (total % 3600) / 60;
        long s = total % 60;

        var sb = new StringBuilder();
        if (d > 0) sb.Append(d).Append('d');
        if (h > 0) sb.Append(h).Append('h');
        if (m > 0) sb.Append(m).Append('m');
        if (s > 0) sb.Append(s).Append('s');

        return sb.Length == 0 ? "0s" : sb.ToString();
    }
}