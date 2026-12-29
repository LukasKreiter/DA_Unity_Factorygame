using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// Regression guard for the "flat shaded" terrain artifact.
//
// The erosion compute shader treats height as material measured up from its
// bottom at 0, so it can only carve a cell down to 0. Its erosion clamp,
//     deltaSediment = min(map[erodeIndex], weightedErodeAmount)
// returns a negative cell's own height, so `map[erodeIndex] -= deltaSediment`
// snaps that cell to exactly 0 in one step. Feeding it a noise field that
// straddles 0 therefore welded the entire lowland to one exact height: a
// dead-flat plane that reads as flat shading.
//
// Erode.Run now remaps the field into the shader's domain and back, so the
// floor sits below the terrain and droplets can dig beneath it.
public class ErodeFloorTests
{
    const int Resolution = 128;

    static ComputeShader Shader
    {
        get
        {
            var guids = AssetDatabase.FindAssets("Erode", new[] { "Assets/Shaders" });
            foreach (var g in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                if (path.EndsWith(".compute"))
                    return AssetDatabase.LoadAssetAtPath<ComputeShader>(path);
            }
            return null;
        }
    }

    static ErosionSettings Settings()
    {
        return new ErosionSettings
        {
            iterations = 20000,
            brushRadius = 3,
            maxLifetime = 40,
            sedimentCapacityFactor = 3f,
            minSedimentCapacity = 0.001f,
            depositSpeed = 0.087f,
            erodeSpeed = 0.3f,
            evaporateSpeed = 0.01f,
            gravity = 4f,
            startSpeed = 1f,
            startWater = 1f,
            inertia = 0.3f,
            flowStrength = 1f,
            flowExponent = 1.5f
        };
    }

    // A cone that dips below zero, like the real noise graph output does.
    static float[] MakeFieldStraddlingZero()
    {
        var map = new float[Resolution * Resolution];
        float c = (Resolution - 1) * 0.5f;
        for (int y = 0; y < Resolution; y++)
            for (int x = 0; x < Resolution; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                map[y * Resolution + x] = 0.5f - r - 0.22f;
            }
        return map;
    }

    static float Min(float[] m)
    {
        float v = float.MaxValue;
        foreach (float f in m) if (f < v) v = f;
        return v;
    }

    static float Max(float[] m)
    {
        float v = float.MinValue;
        foreach (float f in m) if (f > v) v = f;
        return v;
    }

    // Fraction of texels welded onto the single lowest value: the size of the
    // flat plane the eye reads as flat shading.
    static float WeldedFraction(float[] m)
    {
        float lo = Min(m);
        int welded = 0;
        foreach (float f in m) if (Mathf.Abs(f - lo) < 1e-5f) welded++;
        return (float)welded / m.Length;
    }

    [SetUp]
    public void CheckComputeAvailable()
    {
        Assert.That(SystemInfo.supportsComputeShaders, Is.True,
            "no compute support, cannot exercise the erosion shader");
    }

    [Test]
    public void ErosionDoesNotWeldTheLowlandsToASinglePlane()
    {
        var shader = Shader;
        Assert.That(shader, Is.Not.Null, "Erode.compute not found under Assets/Shaders");

        var source = MakeFieldStraddlingZero();
        float sourceMin = Min(source);
        Assert.That(sourceMin, Is.LessThan(0f),
            "fixture must straddle zero or it cannot reproduce the bug");

        var result = Erode.Run(shader, source, Resolution, Settings());

        Assert.That(WeldedFraction(result.heightMap), Is.LessThan(0.02f),
            "erosion flattened a large region onto one exact height - the shader's " +
            "zero floor is clipping the field again");
    }

    [Test]
    public void ErosionCanDigBelowTheLowestOriginalPoint()
    {
        var shader = Shader;
        Assert.That(shader, Is.Not.Null, "Erode.compute not found under Assets/Shaders");

        var source = MakeFieldStraddlingZero();
        float sourceMin = Min(source);

        var result = Erode.Run(shader, source, Resolution, Settings());

        Assert.That(Min(result.heightMap), Is.LessThan(sourceMin),
            "droplets bottomed out on the shader's implicit 0 floor instead of carving");
    }

    [Test]
    public void ErosionPreservesTheFieldsOwnRangeRoughly()
    {
        var shader = Shader;
        Assert.That(shader, Is.Not.Null, "Erode.compute not found under Assets/Shaders");

        var source = MakeFieldStraddlingZero();
        float sourceRange = Max(source) - Min(source);

        var result = Erode.Run(shader, source, Resolution, Settings());
        float resultRange = Max(result.heightMap) - Min(result.heightMap);

        Assert.That(resultRange, Is.GreaterThan(sourceRange * 0.5f),
            "erosion crushed the relief instead of reshaping it");
    }

    [Test]
    public void ErosionOfAnAlreadyPositiveFieldIsUnaffectedByTheRemap()
    {
        var shader = Shader;
        Assert.That(shader, Is.Not.Null, "Erode.compute not found under Assets/Shaders");

        // A field that never touches the floor must behave the same way it
        // always has - the remap must not distort well-behaved input.
        var map = new float[Resolution * Resolution];
        float c = (Resolution - 1) * 0.5f;
        for (int y = 0; y < Resolution; y++)
            for (int x = 0; x < Resolution; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                map[y * Resolution + x] = 0.6f - r * (0.5f / Mathf.Sqrt(2f));
            }

        float minBefore = Min(map);
        Assert.That(minBefore, Is.GreaterThan(0f));

        var result = Erode.Run(shader, map, Resolution, Settings());

        Assert.That(WeldedFraction(result.heightMap), Is.LessThan(0.02f));
        Assert.That(Min(result.heightMap), Is.LessThan(minBefore));
    }

    [Test]
    public void FlatFieldIsReturnedUnchanged()
    {
        var shader = Shader;
        Assert.That(shader, Is.Not.Null, "Erode.compute not found under Assets/Shaders");

        var flat = new float[Resolution * Resolution];
        for (int i = 0; i < flat.Length; i++) flat[i] = 0.42f;

        var result = Erode.Run(shader, flat, Resolution, Settings());

        Assert.That(Min(result.heightMap), Is.EqualTo(0.42f).Within(1e-4f),
            "a flat field has no relief to erode and must pass through");
        Assert.That(Max(result.heightMap), Is.EqualTo(0.42f).Within(1e-4f));
    }
}
