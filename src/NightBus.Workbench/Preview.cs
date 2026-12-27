using System.Diagnostics;
using System.Text.Json;
using NightBus.Core;

namespace NightBus.Workbench;

/// <summary>One window of the game, started when it is first asked for and then told what to show. Never more than one: each needs more than a gigabyte.</summary>
public sealed class Preview(Repo repo) : IDisposable
{
    private readonly Lock _lock = new();
    private readonly Queue<string> _said = new();
    private Process? _game;

    public object State { get { lock (_lock) return new { running = _game is { HasExited: false }, said = _said.ToArray() }; } }

    public object Show(PreviewOrder order)
    {
        if (order.Story != null) Repo.Id(order.Story);
        lock (_lock)
        {
            if (_game is not { HasExited: false })
            {
                _game?.Dispose(); _said.Clear();
                var start = new ProcessStartInfo("dotnet") { WorkingDirectory = repo.Root, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardInputEncoding = new System.Text.UTF8Encoding(false) };
                // Builds the game first if something has changed.
                foreach (string a in (string[])["run", "--project", Path.Combine("src", "NightBus.Game"), "-c", "Release", "--", "--remote", "--size", "1280x720"]) start.ArgumentList.Add(a);
                _game = Process.Start(start) ?? throw new IOException("the game does not start");
                void Hear(object _, DataReceivedEventArgs e) { if (e.Data is not { Length: > 0 } line) return; lock (_lock) { _said.Enqueue(line); if (_said.Count > 30) _said.Dequeue(); } }
                _game.OutputDataReceived += Hear; _game.ErrorDataReceived += Hear;
                _game.BeginOutputReadLine(); _game.BeginErrorReadLine();
            }
            _game.StandardInput.WriteLine(JsonSerializer.Serialize(order, OneLine)); _game.StandardInput.Flush();
        }
        return State;
    }

    private static readonly JsonSerializerOptions OneLine = new(RouteFile.Json) { WriteIndented = false };

    public void Stop()
    {
        lock (_lock)
        {
            if (_game is { HasExited: false }) { _game.Kill(entireProcessTree: true); _game.WaitForExit(5000); }
            _game?.Dispose(); _game = null;
        }
    }

    public void Dispose() => Stop();
}
