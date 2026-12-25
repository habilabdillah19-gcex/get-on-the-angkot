using System;
using System.Text.Json;
using Angkot3D;
using Godot;

public partial class Smoke : Node
{
    static readonly JsonSerializerOptions Options = new() { IncludeFields = true };
    static T Read<T>(string f) => JsonSerializer.Deserialize<T>(FileAccess.GetFileAsString("res://data/" + f + ".json"), Options);

    public override void _Ready()
    {
        var s = new Shift(Read<GameRules>("game_rules"), Read<RouteMap>("route_map"), Read<FuelStationTable>("fuel_stations"), Read<HolidayTable>("calendar"), new DateTime(2026, 12, 25), 7, Weather.Clear);
        for (int i = 0; i < 500; i++) HeadlessPhysics.Step(s, new DriverInput(0f, 0.5f, 0f));
        GD.Print("SMOKE ok z=" + s.Car.Z + " cars=" + s.Traffic.Cars.Count + " " + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription + " " + OS.GetName());
        var l = new Label { Text = "Angkot z=" + s.Car.Z };
        l.AddThemeFontSizeOverride("font_size", 60);
        AddChild(l);
    }
}
