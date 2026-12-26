using System.Numerics;
using ImGuiNET;
using NightBus.Core;

namespace NightBus.Game;

/// <summary>In the tuning panel: which street the free ride goes through, for as long as its bus has not left.</summary>
public sealed partial class NightBusGame
{
    private int _pick;                      // the seed in the box
    private ulong? _pickFor;                // the street that was there when the box was filled
    private (int Seed, string Facts) _picked = (-1, "");

    private bool CanPickSeed => _story == null && _ride.Waiting != null && _ride.NextStop == 0 && _loader == null;

    private void SeedPicker()
    {
        ImGui.SeparatorText("Street");
        if (!CanPickSeed)
        {
            ImGui.TextDisabled(_story != null ? "A story has its own street" : "Another seed: before the bus leaves the terminus");
            return;
        }
        if (_pickFor != _seed) { _pickFor = _seed; _pick = (int)Math.Min(_seed, int.MaxValue); }
        ImGui.InputInt("seed", ref _pick, 1, 100);
        _pick = Math.Max(_pick, 0);
        bool enter = ImGui.IsItemDeactivated() && ImGui.IsKeyPressed(ImGuiKey.Enter);
        if (_picked.Seed != _pick) _picked = (_pick, Facts(Way((ulong)_pick)));
        ImGui.TextWrapped(_picked.Facts);
        bool here = (ulong)_pick == _seed;
        if (ImGui.Button("Random")) _pick = Random.Shared.Next(1, 100000);
        ImGui.SameLine();
        ImGui.BeginDisabled(here);
        if (ImGui.Button(here ? "This is the street" : "Build this street") || enter && !here) _build = (ulong)_pick;
        ImGui.EndDisabled();
    }

    private ulong? _build;                  // asked for in the panel, while a frame was being drawn

    /// <summary>Build the street chosen in the panel. The player is back on the platform afterwards.</summary>
    private bool BuildPicked()
    {
        if (_build is not { } seed) return false;
        _build = null;
        if (!CanPickSeed) return false;
        _sound.Hush();
        _trail.Clear();
        _page = Page.None;
        _o.Seed = seed;         // also the street behind the main menu after a story
        Open(Free(seed, _weather.Mode, _weather.Fixed, _scene.Seat));
        return true;
    }

    /// <summary>What a route passes, in the Latin letters the panel has.</summary>
    private static string Facts(Route r)
    {
        int turns = r.Junctions.Count(j => j.Turn != Turn.None);
        string road = r.Highway is not { } h ? "streets only" : (h.Level ? "trunk road" : "expressway") + (h.HasInterchange ? ", interchange" : "") + (h.HasTunnel ? ", tunnel" : "");
        if (r.Footbridges.Count > 0) road += r.Footbridges.Count == 1 ? ", footbridge" : $", {r.Footbridges.Count} footbridges";
        if (r.Junctions.Any(j => j.Flyover)) road += ", flyover";
        return $"{r.Number} to {r.Stops[^1].English}: {r.Length / 1000f:F1} km, {r.Stops.Count} stops, {turns} {(turns == 1 ? "turn" : "turns")}, {road}";
    }
}
