using System.Numerics;

namespace Norixium.Voxel;

public readonly record struct AtmosphereState(
    float TimeOfDayHours,
    Vector3 SunDirection,
    Vector3 SkyColor,
    Vector3 FogColor,
    Vector3 SunColor,
    float AmbientStrength,
    float SunIntensity,
    float DaylightFactor);

/// <summary>
/// OpenTK, WGL RHI, C++20 ve Godot 4 arasinda ortak kullanilan gun/gece atmosfer ve gunes isigi hesaplayicisi.
/// </summary>
public sealed class VoxelAtmosphere
{
    public float TimeOfDayHours { get; set; } = 10.5f;
    public float DayLengthSeconds { get; set; } = 360f;
    public bool AutoCycle { get; set; }

    public void Advance(double deltaSeconds)
    {
        if (!AutoCycle || DayLengthSeconds <= 1f) return;
        TimeOfDayHours = (TimeOfDayHours + (float)(deltaSeconds * (24.0 / DayLengthSeconds))) % 24f;
        if (TimeOfDayHours < 0f) TimeOfDayHours += 24f;
    }

    public void CyclePreset()
    {
        TimeOfDayHours = TimeOfDayHours switch
        {
            < 7.5f => 12.0f,   // Ogle
            < 15.0f => 17.8f,  // Gun Batimi
            < 20.0f => 23.0f,  // Gece
            _ => 6.3f          // Gun Dogumu
        };
    }

    public AtmosphereState Evaluate() => EvaluateAt(TimeOfDayHours);

    public static AtmosphereState EvaluateAt(float hours)
    {
        float h = ((hours % 24f) + 24f) % 24f;
        // 06:00 -> 0 rad (dogu ufku), 12:00 -> pi/2 (tepe), 18:00 -> pi (bati ufku)
        float angle = ((h - 6f) / 24f) * MathF.Tau;
        Vector3 sunDir = Vector3.Normalize(new Vector3(MathF.Cos(angle), MathF.Sin(angle), -0.32f));

        float elevation = sunDir.Y; // -1..+1
        float day = Math.Clamp((elevation + 0.12f) / 0.42f, 0f, 1f);
        float twilight = MathF.Exp(-MathF.Pow(elevation / 0.16f, 2f));

        Vector3 nightSky = new(0.05f, 0.08f, 0.16f);
        Vector3 daySky = new(0.52f, 0.77f, 0.97f);
        Vector3 sunsetSky = new(0.86f, 0.46f, 0.30f);

        Vector3 sky = Vector3.Lerp(nightSky, daySky, day);
        sky = Vector3.Lerp(sky, sunsetSky, twilight * 0.55f);

        Vector3 fog = Vector3.Lerp(sky, new Vector3(0.75f, 0.85f, 0.96f), day * 0.18f);
        Vector3 sunColor = Vector3.Lerp(new Vector3(0.95f, 0.52f, 0.28f), new Vector3(1.00f, 0.97f, 0.90f), Math.Clamp(elevation * 2.5f, 0f, 1f));

        float ambient = 0.26f + day * 0.74f;
        float sunIntensity = Math.Clamp(elevation * 1.35f, 0f, 1.15f);

        return new AtmosphereState(h, sunDir, sky, fog, sunColor, ambient, sunIntensity, day);
    }

    public string FormatClock()
    {
        float h = ((TimeOfDayHours % 24f) + 24f) % 24f;
        int hh = (int)h;
        int mm = (int)((h - hh) * 60f);
        return $"{hh:D2}:{mm:D2}";
    }
}
